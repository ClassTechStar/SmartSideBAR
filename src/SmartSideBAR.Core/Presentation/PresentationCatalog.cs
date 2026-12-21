// 放映软件目录（方案 §5.1）：进程名 + 放映窗口类名。
// 纯逻辑，便于单测；真机差异（WPS / 永中的窗口类）通过配置补，不改代码。
namespace SmartSideBAR.Core.Presentation;

public static class PresentationCatalog
{
    /// <summary>
    /// 已知演示软件进程名（小写、不含 .exe）。
    /// PowerPoint = powerpnt；WPS 演示 = wpp / kwpp。
    /// 永中与其他变体的进程名需在真机确认后通过 display 配置补齐（见 README 兼容矩阵）。
    /// </summary>
    public static readonly IReadOnlyList<string> DefaultProcessNames =
        ["powerpnt", "wpp", "kwpp"];

    /// <summary>
    /// 已知放映窗口类名。PowerPoint 放映窗口类为 screenClass。
    /// WPS / 永中的放映窗口类通过配置追加（不同版本类名不一致）。
    /// </summary>
    public static readonly IReadOnlyList<string> DefaultWindowClasses =
        ["screenclass"];

    /// <summary>
    /// 已知「不是放映窗口」的窗口类名。
    /// PowerPoint 的编辑窗口类是 PPTFrameClass —— 它在放映期间也存在，
    /// 若只按进程名兜底，打开着的 PowerPoint 会被误判成「正在放映」。
    /// </summary>
    public static readonly IReadOnlyList<string> DefaultNonSlideshowWindowClasses =
        ["pptframeclass"];

    /// <summary>归一化进程名：小写、去 .exe 后缀、去空白。</summary>
    public static string NormalizeProcessName(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return string.Empty;
        var name = processName.Trim().ToLowerInvariant();
        return name.EndsWith(".exe", StringComparison.Ordinal) ? name[..^4] : name;
    }

    /// <summary>归一化窗口类名：小写、去空白。</summary>
    public static string NormalizeWindowClass(string? className)
        => string.IsNullOrWhiteSpace(className) ? string.Empty : className.Trim().ToLowerInvariant();

    public static bool IsPresentationProcess(string? processName, IEnumerable<string>? extra = null)
    {
        var normalized = NormalizeProcessName(processName);
        if (normalized.Length == 0) return false;
        foreach (var name in DefaultProcessNames)
            if (string.Equals(name, normalized, StringComparison.OrdinalIgnoreCase)) return true;
        if (extra is null) return false;
        foreach (var name in extra)
        {
            var candidate = NormalizeProcessName(name);
            if (candidate.Length > 0 && string.Equals(candidate, normalized, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static bool IsSlideshowWindowClass(string? className, IEnumerable<string>? extra = null)
    {
        var normalized = NormalizeWindowClass(className);
        if (normalized.Length == 0) return false;
        foreach (var name in DefaultWindowClasses)
            if (string.Equals(name, normalized, StringComparison.OrdinalIgnoreCase)) return true;
        if (extra is null) return false;
        foreach (var name in extra)
        {
            var candidate = NormalizeWindowClass(name);
            if (candidate.Length > 0 && string.Equals(candidate, normalized, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>窗口类是否属于「明确不是放映窗口」的名单。</summary>
    public static bool IsNonSlideshowWindowClass(string? className)
    {
        var normalized = NormalizeWindowClass(className);
        if (normalized.Length == 0) return false;
        return DefaultNonSlideshowWindowClasses
            .Any(name => string.Equals(name, normalized, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// 综合判定：
    ///   1. 窗口类命中放映类名单 → 认定是放映窗口；
    ///   2. 窗口类命中「明确不是放映」名单（PowerPoint 编辑窗口）→ 认定不是；
    ///   3. 其余情况用进程名兜底（WPS 放映窗口类名各版本不一致）。
    /// </summary>
    public static bool IsSlideshowWindow(
        string? windowClass, string? processName, IEnumerable<string>? extraClasses = null,
        IEnumerable<string>? extraProcesses = null)
    {
        if (IsSlideshowWindowClass(windowClass, extraClasses)) return true;
        if (IsNonSlideshowWindowClass(windowClass)) return false;
        return IsPresentationProcess(processName, extraProcesses);
    }
}
