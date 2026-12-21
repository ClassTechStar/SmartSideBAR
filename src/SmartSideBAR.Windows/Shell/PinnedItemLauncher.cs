// 固定项启动器（Windows 层，方案 §7 / §14）。
// 流程：.lnk 先解析真实目标 → 走 PinnedItemPolicy 白名单校验 → Process.Start（带工作目录）。
// 失败一律返回三段式提示，不把异常抛到 UI；路径不进日志。
using System.Diagnostics;
using System.Runtime.InteropServices;
using SmartSideBAR.Core.Actions;

namespace SmartSideBAR.Windows.Shell;

public readonly record struct PinnedLaunchResult(bool Ok, string Title, string Reason, string Hint)
{
    public static PinnedLaunchResult Success() => new(true, "", "", "");

    public static PinnedLaunchResult Fail(string title, string reason, string hint)
        => new(false, title, reason, hint);

    public string ToDisplayString() => Ok ? "" : $"{Title}：{Reason}。{Hint}";
}

public interface IPinnedItemLauncher
{
    PinnedLaunchResult Launch(PinnedItemDefinition item);
}

public sealed class PinnedItemLauncher : IPinnedItemLauncher
{
    public PinnedLaunchResult Launch(PinnedItemDefinition item)
    {
        if (item is null) return PinnedLaunchResult.Fail("无法打开", "固定项为空", "请重新添加该固定项");

        // .lnk 必须先解析出真实目标再校验（安全边界是真正被打开的东西）
        var resolved = ResolveShortcutTarget(item.Path);
        var validation = PinnedItemPolicy.Validate(item, resolved);
        if (!validation.Ok)
        {
            return PinnedLaunchResult.Fail(
                "无法打开固定项",
                validation.Reason ?? "未通过安全校验",
                "请把路径指向用户目录或 ProgramData 内的程序 / 文件夹 / 媒体文件");
        }

        var path = validation.NormalizedPath!;
        try
        {
            var info = new ProcessStartInfo(path)
            {
                UseShellExecute = true,
                WorkingDirectory = ResolveWorkingDirectory(path),
            };
            if (!string.IsNullOrWhiteSpace(item.Args)) info.Arguments = item.Args;
            Process.Start(info);
            return PinnedLaunchResult.Success();
        }
        catch (Exception ex)
        {
            return PinnedLaunchResult.Fail(
                "无法打开固定项",
                $"系统拒绝启动该程序（{ex.GetType().Name}）",
                "请检查文件是否仍然存在，或换一个程序路径");
        }
    }

    /// <summary>工作目录 = 目标所在目录（没有则用用户目录）。</summary>
    private static string ResolveWorkingDirectory(string path)
    {
        try
        {
            var dir = Directory.Exists(path)
                ? path
                : Path.GetDirectoryName(path);
            return string.IsNullOrWhiteSpace(dir)
                ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
                : dir;
        }
        catch (ArgumentException)
        {
            return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }
    }

    /// <summary>解析 .lnk 的真实目标；非快捷方式或解析失败返回 null。</summary>
    public static string? ResolveShortcutTarget(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (!string.Equals(Path.GetExtension(path), ".lnk", StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            if (type is null) return null;
            var shell = Activator.CreateInstance(type);
            if (shell is null) return null;
            try
            {
                dynamic dyn = shell;
                dynamic shortcut = dyn.CreateShortcut(path);
                var target = shortcut.TargetPath as string;
                return string.IsNullOrWhiteSpace(target) ? null : target;
            }
            finally
            {
                try { Marshal.ReleaseComObject(shell); }
                catch (ArgumentException) { }
                catch (InvalidComObjectException) { }
            }
        }
        catch (Exception)
        {
            return null;
        }
    }
}
