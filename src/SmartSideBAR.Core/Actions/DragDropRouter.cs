// 拖放启动路由（方案 §9.1 / §14）。
// 把「用户把文件拖到侧栏 rail 图标」映射成一个明确意图, 交给 UI 层执行。
// 纯逻辑: 只做映射与校验, 不碰文件系统、不启动任何程序。
// 安全: 路径绝不写进 Reason —— 拒绝原因只描述扩展名 / 大小这类属性, 避免敏感文件名进日志。
namespace SmartSideBAR.Core.Actions;

/// <summary>拖放落点对应的目标意图。</summary>
public enum DropIntent
{
    /// <summary>不触发文件动作（排序 / 长按手势）。</summary>
    None,
    /// <summary>用默认程序打印（/p 参数）。</summary>
    Print,
    /// <summary>导入为批注底图。</summary>
    Annotate,
    /// <summary>插入板中板。</summary>
    InsertToBoard,
    /// <summary>用固定程序打开。</summary>
    OpenWithPinned,
    /// <summary>复制到课件文件夹。</summary>
    CopyToCourseware,
    /// <summary>整体拒绝, 不产生任何动作。</summary>
    Rejected,
}

/// <summary>一次拖放请求。</summary>
/// <param name="TargetModule">被拖放的 rail 模块 id（capture / miniboard / courseware / pinned / print）。</param>
/// <param name="Paths">拖入的路径。</param>
/// <param name="FilesPayload">拖入的是否为真实文件；false 表示排序 / 长按手势。</param>
public sealed record DropRequest(string TargetModule, IReadOnlyList<string> Paths, bool FilesPayload);

/// <summary>拖放路由结论。</summary>
/// <param name="Intent">目标意图。</param>
/// <param name="AcceptedPaths">通过校验、可交给 UI 执行的路径。</param>
/// <param name="RejectedPaths">被拒的路径（供 UI 提示用, 不进日志）。</param>
/// <param name="Reason">可安全写日志的原因说明（不含任何路径）。</param>
public sealed record DropDecision(
    DropIntent Intent,
    IReadOnlyList<string> AcceptedPaths,
    IReadOnlyList<string> RejectedPaths,
    string Reason);

/// <summary>拖放路由: 目标模块 + 扩展名 + 大小 → 意图。</summary>
public static class DragDropRouter
{
    /// <summary>单文件大小上限 2GB（超多半是拷贝中的大素材, 不该拖进侧栏）。</summary>
    public const long MaxFileBytes = 2L * 1024 * 1024 * 1024;

    /// <summary>可执行类扩展名（不带点, 大小写不敏感）: 一律拒绝拖放启动。</summary>
    public static readonly IReadOnlySet<string> ExecutableExtensions =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "exe", "bat", "cmd", "com", "scr", "pif", "msi", "msp", "ps1", "psm1",
            "vbs", "vbe", "wsf", "wsh", "hta", "cpl", "dll", "jar", "msc", "reg", "lnk",
        };

    /// <summary>允许拖放的扩展名（不带点, 大小写不敏感）: 文档 / 媒体 / 图片。</summary>
    public static readonly IReadOnlySet<string> AllowedExtensions =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            // 文档
            "pdf", "doc", "docx", "ppt", "pptx", "xls", "xlsx",
            // 媒体
            "mp4", "mp3", "wav", "m4a", "aac", "flac", "mkv", "mov", "avi", "webm",
            // 图片
            "png", "jpg", "jpeg", "gif", "svg", "bmp", "webp", "tif", "tiff",
        };

    /// <summary>
    /// 路由一次拖放: 判定意图, 并把路径拆成接受 / 拒绝两堆。
    /// </summary>
    /// <param name="request">拖放请求。</param>
    /// <param name="sizeProbe">可选的文件大小探针（返回字节数, 负数视为未知）；不注入则跳过大小校验。</param>
    public static DropDecision Route(DropRequest request, Func<string, long>? sizeProbe = null)
    {
        ArgumentNullException.ThrowIfNull(request);

        // 1) 手势优先: 非文件载荷（排序 / 长按）不触发任何文件动作
        if (!request.FilesPayload)
            return new DropDecision(DropIntent.None, [], [], "非文件载荷（排序/长按手势），不触发文件动作");

        var intent = IntentFor(request.TargetModule);
        if (intent == DropIntent.Rejected)
            return new DropDecision(DropIntent.Rejected, [], [], "该模块不支持拖放");

        var paths = request.Paths ?? [];
        if (paths.Count == 0)
            return new DropDecision(DropIntent.None, [], [], "没有可处理的文件");

        var accepted = new List<string>();
        var rejected = new List<string>();
        var reasons = new List<string>();

        foreach (var path in paths)
        {
            var ext = ExtensionOf(path);

            // 2) 可执行类扩展名一律拒绝: "拖一下就跑起来" 等于免确认执行
            if (ExecutableExtensions.Contains(ext))
            {
                rejected.Add(path);
                reasons.Add("可执行类文件不允许拖放启动");
                continue;
            }

            // 3) 大小上限（探针未注入则跳过; 返回负数视为未知大小）
            if (sizeProbe is not null)
            {
                var size = sizeProbe(path);
                if (size >= 0 && size > MaxFileBytes)
                {
                    rejected.Add(path);
                    reasons.Add("文件超过 2GB 上限，不允许拖放");
                    continue;
                }
            }

            // 4) 扩展名白名单: 清单外一律拒绝
            if (!AllowedExtensions.Contains(ext))
            {
                rejected.Add(path);
                reasons.Add(ext.Length == 0 ? "不支持的文件类型（无扩展名）" : $"不支持的文件类型（扩展名 {ext}）");
                continue;
            }

            accepted.Add(path);
        }

        if (rejected.Count == 0)
            return new DropDecision(intent, accepted.ToArray(), rejected.ToArray(),
                $"{IntentReason(intent)}（{accepted.Count} 个文件）");

        var detail = string.Join("；", reasons.Distinct());
        if (accepted.Count == 0)
            return new DropDecision(DropIntent.Rejected, accepted.ToArray(), rejected.ToArray(),
                $"全部 {rejected.Count} 个文件被拒绝：{detail}");

        return new DropDecision(intent, accepted.ToArray(), rejected.ToArray(),
            $"接受 {accepted.Count} 个文件，拒绝 {rejected.Count} 个：{detail}");
    }

    /// <summary>模块 id → 意图；未知模块一律 Rejected。</summary>
    public static DropIntent IntentFor(string? targetModule) => (targetModule ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "print" => DropIntent.Print,
        "capture" => DropIntent.Annotate,
        "miniboard" => DropIntent.InsertToBoard,
        "pinned" => DropIntent.OpenWithPinned,
        "courseware" => DropIntent.CopyToCourseware,
        _ => DropIntent.Rejected,
    };

    /// <summary>该路径的扩展名是否在允许清单内。</summary>
    public static bool IsAllowedExtension(string? path) => AllowedExtensions.Contains(ExtensionOf(path));

    /// <summary>该路径是否为可执行类扩展名。</summary>
    public static bool IsExecutableExtension(string? path) => ExecutableExtensions.Contains(ExtensionOf(path));

    private static string IntentReason(DropIntent intent) => intent switch
    {
        DropIntent.Print => "用默认程序打印",
        DropIntent.Annotate => "导入为批注底图",
        DropIntent.InsertToBoard => "插入板中板",
        DropIntent.OpenWithPinned => "用固定程序打开",
        DropIntent.CopyToCourseware => "复制到课件文件夹",
        _ => "已受理",
    };

    /// <summary>取扩展名（小写, 不带点）；无扩展名或非法路径返回空串。</summary>
    private static string ExtensionOf(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return string.Empty;
        try { return Path.GetExtension(path.Trim()).TrimStart('.').ToLowerInvariant(); }
        catch (ArgumentException) { return string.Empty; }
    }
}
