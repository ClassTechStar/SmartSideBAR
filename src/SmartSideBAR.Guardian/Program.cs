// 外部看门狗（S5）—— 方案 §7.1。
// 轻量控制台进程：拉起主程序并等待退出；异常退出（exitCode != 0）按 GuardianPolicy
// 拉起（5s 延迟、1 小时最多 3 次、第 2 次设 SSB_SAFE_MODE=1 安全模式），正常退出或达到上限则结束。
// 不互相守护：本进程自己不重启；由安装器/更新器负责结束。
using System.Diagnostics;
using SmartSideBAR.Core.Diagnostics;

namespace SmartSideBAR.Guardian;

internal static class Program
{
    private static int Main(string[] args)
    {
        var target = ResolveTarget(args);
        if (target is null)
        {
            Console.Error.WriteLine("[Guardian] 找不到目标主程序；用法: SmartSideBAR.Guardian [--target <exe>] [-- <args>]");
            return 2;
        }

        var forward = ExtractForwardArgs(args);
        var policy = new GuardianPolicy();
        var restarts = new List<DateTimeOffset>();
        var safeMode = false;

        while (true)
        {
            var psi = new ProcessStartInfo(target)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(target) ?? Environment.CurrentDirectory,
            };
            foreach (var a in forward) psi.ArgumentList.Add(a);
            // 安全模式由主程序读环境变量 SSB_SAFE_MODE（见 CrashContext.SafeMode）
            if (safeMode) psi.Environment["SSB_SAFE_MODE"] = "1";

            int exitCode;
            try
            {
                using var proc = Process.Start(psi);
                if (proc is null)
                {
                    Console.Error.WriteLine($"[Guardian] 无法启动主程序: {target}");
                    return 3;
                }
                proc.WaitForExit();
                exitCode = proc.ExitCode;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Guardian] 启动主程序失败: {ex.Message}");
                return 3;
            }

            var now = DateTimeOffset.UtcNow;
            var decision = policy.Decide(exitCode, now, restarts);
            if (!decision.Restart)
            {
                Console.WriteLine($"[Guardian] {decision.Reason} (exit={exitCode})");
                return exitCode;
            }

            restarts.Add(now);
            safeMode = decision.SafeMode;
            Console.WriteLine($"[Guardian] {decision.Reason} (exit={exitCode})");
            Thread.Sleep(policy.RestartDelay);
        }
    }

    private static string? ResolveTarget(string[] args)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], "--target", StringComparison.OrdinalIgnoreCase))
            {
                return File.Exists(args[i + 1]) ? Path.GetFullPath(args[i + 1]) : null;
            }
        }

        // 默认：同目录的 SmartSideBAR.Avalonia.exe
        var dir = AppContext.BaseDirectory;
        foreach (var name in new[] { "SmartSideBAR.Avalonia.exe", "SmartSideBAR.exe" })
        {
            var candidate = Path.Combine(dir, name);
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    private static List<string> ExtractForwardArgs(string[] args)
    {
        var list = new List<string>();
        var passthrough = false;
        for (var i = 0; i < args.Length; i++)
        {
            if (passthrough) { list.Add(args[i]); continue; }
            if (args[i] == "--") { passthrough = true; continue; }
            if (string.Equals(args[i], "--target", StringComparison.OrdinalIgnoreCase)) { i++; continue; }
        }
        return list;
    }
}
