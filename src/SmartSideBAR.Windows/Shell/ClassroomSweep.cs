// 课堂清场（方案 §11.3）：替 ICC 的 AutoKill（自动杀进程）。
// 纪律（方案 §5 原则 2：不自动杀进程）：
//   ① Plan() 只读 —— 只列清单，不动手，UI 据此弹确认框；
//   ② RequestClose() 走 CloseMainWindow() 正常关闭，关不掉的不强杀；
//   ③ ForceKill() 强制结束 —— 二次确认门在 UI 层，调用方确认后才可调。
// 任何路径都不碰当前进程自己（别把 SmartSideBAR 关了）。
using System.ComponentModel;
using System.Diagnostics;
using SmartSideBAR.Core.Presentation;

namespace SmartSideBAR.Windows.Shell;

/// <summary>一个待清场目标。</summary>
public sealed record SweepTarget(string ProcessName, int ProcessId, string Title);

/// <summary>清场计划：待处理目标、被跳过的目标、给 UI 看的一句话说明。</summary>
public sealed record SweepPlan(IReadOnlyList<SweepTarget> Targets, IReadOnlyList<SweepTarget> Skipped, string Reason);

/// <summary>
/// 课堂清场：枚举「白板程序 + 弹窗/广告类」进程，按确认门分三步走。
/// </summary>
public sealed class ClassroomSweep
{
    /// <summary>没有匹配到目标时的说明文案。</summary>
    public const string NoTargetReason = "没有匹配到需要清理的进程";

    /// <summary>
    /// 弹窗 / 广告 / 桌面批注类进程名（默认清场名单里除白板程序之外的部分）。
    /// </summary>
    public static readonly IReadOnlyList<string> PopupProcessNames =
    [
        "seewolauncher2desktopannotation", // 希沃桌面批注
        "seewolauncher",                    // 希沃启动器
        "vcomyoujiao",                      // 希沃优教
        "ica",                              // Citrix ICA 客户端
        "idt",                              // IDT 课堂程序
    ];

    /// <summary>
    /// 默认清场名单 = ICC 白板名单（<see cref="AutoCollapseCatalog.WhiteboardProcesses"/>）+ 弹窗类名单。
    /// </summary>
    public static IReadOnlyList<string> DefaultProcessNames { get; } = BuildDefaults();

    private readonly List<string> _names;
    private readonly HashSet<string> _lookup;

    /// <summary>
    /// 构造清场器。
    /// </summary>
    /// <param name="processNames">
    /// null = 用默认名单（白板 + 弹窗）；非 null = **替换**为指定名单（已归一化、去重）。
    /// 要在默认名单上追加，用 <see cref="CreateWithExtras"/>。
    /// </param>
    public ClassroomSweep(IEnumerable<string>? processNames = null)
    {
        _names = Normalize(processNames ?? DefaultProcessNames);
        _lookup = new HashSet<string>(_names, StringComparer.Ordinal);
    }

    /// <summary>在默认名单上追加配置指定的进程名。</summary>
    public static ClassroomSweep CreateWithExtras(IEnumerable<string>? extras)
    {
        var names = new List<string>(DefaultProcessNames);
        if (extras is not null) names.AddRange(extras);
        return new ClassroomSweep(names);
    }

    /// <summary>当前生效的清场名单（小写、不含 .exe、去重保序）。</summary>
    public IReadOnlyList<string> ProcessNames => _names;

    /// <summary>
    /// 只列出目标，不动手 —— UI 层据此弹确认框。
    /// 当前进程自己会被跳过并记入 <see cref="SweepPlan.Skipped"/>。
    /// </summary>
    public SweepPlan Plan()
    {
        var targets = new List<SweepTarget>();
        var skipped = new List<SweepTarget>();

        Process[] processes;
        try
        {
            processes = Process.GetProcesses();
        }
        catch (InvalidOperationException)
        {
            return new SweepPlan(targets, skipped, "枚举进程失败，未能生成清场计划");
        }
        catch (PlatformNotSupportedException)
        {
            return new SweepPlan(targets, skipped, "枚举进程失败，未能生成清场计划");
        }

        var selfPid = Environment.ProcessId;
        foreach (var process in processes)
        {
            try
            {
                string name;
                int pid;
                try
                {
                    name = process.ProcessName;
                    pid = process.Id;
                }
                catch (InvalidOperationException)
                {
                    continue; // 受保护进程读不到名字
                }

                if (!_lookup.Contains(AutoCollapseCatalog.NormalizeProcessName(name))) continue;

                var target = new SweepTarget(name, pid, ReadTitle(process));
                if (pid == selfPid)
                {
                    skipped.Add(target); // 不清自己
                    continue;
                }
                targets.Add(target);
            }
            finally
            {
                process.Dispose();
            }
        }

        var reason = targets.Count == 0
            ? NoTargetReason
            : $"找到 {targets.Count} 个待清理进程";
        return new SweepPlan(targets, skipped, reason);
    }

    /// <summary>
    /// 请求目标进程正常关闭（CloseMainWindow）。返回请求成功的进程名；关不掉的不强杀。
    /// </summary>
    public IReadOnlyList<string> RequestClose(IEnumerable<SweepTarget> targets)
    {
        var closed = new List<string>();
        foreach (var target in targets ?? [])
        {
            if (target.ProcessId == Environment.ProcessId) continue; // 绝不关自己
            try
            {
                using var process = Process.GetProcessById(target.ProcessId);
                if (process.HasExited) continue;
                if (!process.CloseMainWindow()) continue; // 关不掉 → 留给「强制结束」那一步
                closed.Add(target.ProcessName);
            }
            catch (ArgumentException) { /* 进程已退出 */ }
            catch (InvalidOperationException) { /* 进程已退出 / 无权限 */ }
        }
        return closed;
    }

    /// <summary>
    /// 强制结束目标进程（Kill）。
    /// ⚠ 二次确认门在 UI 层：调用方必须先向教师确认，才允许调到这里（本方法不做确认，也不该被自动流程调用）。
    /// </summary>
    public IReadOnlyList<string> ForceKill(IEnumerable<SweepTarget> targets)
    {
        var killed = new List<string>();
        foreach (var target in targets ?? [])
        {
            if (target.ProcessId == Environment.ProcessId) continue; // 绝不杀自己
            try
            {
                using var process = Process.GetProcessById(target.ProcessId);
                if (process.HasExited) continue;
                process.Kill();
                killed.Add(target.ProcessName);
            }
            catch (ArgumentException) { /* 进程已退出 */ }
            catch (InvalidOperationException) { /* 进程已退出 / 无权限 */ }
            catch (Win32Exception) { /* 无权限结束 */ }
            catch (NotSupportedException) { /* 该进程不支持 Kill */ }
        }
        return killed;
    }

    private static string ReadTitle(Process process)
    {
        try
        {
            return process.MainWindowTitle ?? string.Empty;
        }
        catch (InvalidOperationException)
        {
            return string.Empty;
        }
    }

    private static IReadOnlyList<string> BuildDefaults()
    {
        var list = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in AutoCollapseCatalog.WhiteboardProcesses)
            if (seen.Add(name)) list.Add(name);
        foreach (var name in PopupProcessNames)
            if (seen.Add(name)) list.Add(name);
        return list;
    }

    private static List<string> Normalize(IEnumerable<string> names)
    {
        var list = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in names)
        {
            var normalized = AutoCollapseCatalog.NormalizeProcessName(raw);
            if (normalized.Length > 0 && seen.Add(normalized)) list.Add(normalized);
        }
        return list;
    }
}
