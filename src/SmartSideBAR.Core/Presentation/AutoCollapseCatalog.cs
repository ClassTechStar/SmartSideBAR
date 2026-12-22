// 厂商白板环境适配 · 进程名目录（方案 §11.1）。
// 纯数据 + 纯判定：不读文件、不看窗口、不取时间 —— Core 层无 IO / 无 Win32。
// 名单来源：ICC `Resources/Settings.cs` 的 Automation 节（20 条厂商映射），
// 按 Windows 实际进程名（小写、不含 .exe）落地。
namespace SmartSideBAR.Core.Presentation;

/// <summary>
/// 白板 / 一体机进程名目录（方案 §11.1）。
/// 用途有二：① 把 ICC 维护的厂商白板名单搬进「自动折叠」；② 课堂清场复用同一份名单。
/// 匹配规则：忽略大小写、忽略 .exe 后缀（与 <c>AutoCollapsePolicy</c> 的比较口径一致）。
/// ⚠ 「SeewoPincoTeacher」在 ICC 映射表里的字面拼写（seewopincodeacher）与该名字的小写形式
/// （seewopincoteacher）不一致，尚未在真机确认哪个是真实进程名 —— 两种都收进名单；
/// 名单是白名单口径，多收一个别名不会误伤。
/// </summary>
public static class AutoCollapseCatalog
{
    /// <summary>
    /// ICC 维护的 20 家白板/一体机进程名（小写、不含 .exe）。
    /// 第 20 条是 ICC 的「EasiNote 桌面批注」，与第 1 条同进程名 —— EasiNote 是同一个二进制，
    /// 桌面批注只是它的另一种运行模式。这里保留重复项，是为了让本列表与 ICC 的 20 条映射一一对应、可逐条核对；
    /// 判定走集合，重复不影响结果。
    /// </summary>
    public static readonly IReadOnlyList<string> WhiteboardProcesses =
    [
        "easinote",             // easINote —— 希沃白板 3
        "easicamera",           // EasiCamera —— 希沃摄像头
        "easinote3",            // EasiNote3
        "easinote3c",           // EasiNote 3C
        "easinote5c",           // EasiNote 5C
        "seewopincodeacher",    // SeewoPincoTeacher —— 希沃教师端（按 ICC 映射表的字面拼写）
        "seewopincoteacher",   // SeewoPincoTeacher —— 同一进程名的另一种拼写（两种都收，见下）
        "hitetouchpro",         // HiteTouchPro —— 鸿合触摸大屏
        "hitelightboard",       // HiteLightBoard —— 鸿合白板
        "hitecamera",           // HiteCamera
        "wxboardmain",          // WxBoardMain
        "zysmartboard",         // ZySmartBoard
        "oldzyboard",           // OldZyBoard
        "mswhiteboard",         // MSWhiteboard
        "admoxwhiteboard",      // AdmoxWhiteboard
        "admoxbooth",           // AdmoxBooth
        "qpoint",               // QPoint
        "yiyunvisualpresenter", // YiYunVisualPresenter —— 易云
        "maxhubwhiteboard",     // MaxHubWhiteboard
        "pptslideshow",         // PPTSlideShow
        "easinote",             // EasiNote 桌面批注（同进程不同模式，对应 ICC 第 20 条）
    ];

    /// <summary>
    /// 「在白板里但不触发折叠」的桌面批注进程名（小写、不含 .exe）。
    /// 对应 ICC 的 <c>IsAutoFoldInEasiNoteIgnoreDesktopAnno</c> 细节开关：
    /// 桌面批注悬浮在桌面之上，不该把侧栏折叠走。
    /// </summary>
    public static readonly IReadOnlyList<string> IgnoreDesktopAnnotationProcesses =
    [
        "easinote",                     // EasiNote 桌面批注（ICC 明确列出）
        "seewolauncher2desktopannotation", // 希沃桌面批注（进程名待真机确认）
    ];

    private static readonly HashSet<string> WhiteboardSet =
        new(WhiteboardProcesses, StringComparer.Ordinal);

    private static readonly HashSet<string> DesktopAnnotationSet =
        new(IgnoreDesktopAnnotationProcesses, StringComparer.Ordinal);

    /// <summary>
    /// 白板名单 + 桌面批注名单的并集（去重、保序）。
    /// 供「课堂清场」等只需要一份总名单的场景直接使用。
    /// </summary>
    public static IReadOnlyList<string> Names { get; } = BuildNames();

    /// <summary>进程名是否属于白板 / 一体机名单。</summary>
    public static bool IsWhiteboardProcess(string? processName)
    {
        var key = NormalizeProcessName(processName);
        return key.Length > 0 && WhiteboardSet.Contains(key);
    }

    /// <summary>进程名是否属于「桌面批注」名单（该模式下不触发自动折叠）。</summary>
    public static bool IsDesktopAnnotationProcess(string? processName)
    {
        var key = NormalizeProcessName(processName);
        return key.Length > 0 && DesktopAnnotationSet.Contains(key);
    }

    /// <summary>进程名规范化：去空白、去 .exe 后缀、转小写。</summary>
    public static string NormalizeProcessName(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return string.Empty;
        var name = processName.Trim().ToLowerInvariant();
        return name.EndsWith(".exe", StringComparison.Ordinal) ? name[..^4] : name;
    }

    private static IReadOnlyList<string> BuildNames()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var list = new List<string>();
        foreach (var name in WhiteboardProcesses)
            if (seen.Add(name)) list.Add(name);
        foreach (var name in IgnoreDesktopAnnotationProcesses)
            if (seen.Add(name)) list.Add(name);
        return list;
    }
}
