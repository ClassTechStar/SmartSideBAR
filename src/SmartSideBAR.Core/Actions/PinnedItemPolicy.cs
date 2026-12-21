// 固定本地程序 / 文件夹 / 媒体的校验策略（方案 §7 / §14）。
// 纯逻辑：路径白名单复用 ActionValidation.IsAllowedPath, 不重复实现。
namespace SmartSideBAR.Core.Actions;

/// <summary>固定项类型。</summary>
public enum PinnedItemKind
{
    /// <summary>本地程序 (可执行文件)。</summary>
    Program,

    /// <summary>本地文件夹。</summary>
    Folder,

    /// <summary>媒体文件。</summary>
    Media,
}

/// <summary>固定项定义 (只描述, 不执行)。</summary>
public sealed record PinnedItemDefinition(
    string Id,
    string Name,
    string Path,
    PinnedItemKind Kind,
    string? Args = null,
    int Order = 0);

/// <summary>校验结果: 是否通过、归一化路径、失败原因 (通过时原因为 null)。</summary>
public readonly record struct PinnedValidation(bool Ok, string? NormalizedPath, string? Reason);

/// <summary>
/// 固定项校验规则。
/// <list type="bullet">
///   <item>禁止脚本类扩展名（.bat/.ps1/.vbs/.scr/.cmd 等, 含 .com）, 比较忽略大小写。</item>
///   <item>路径必须是绝对路径, 且必须落在用户目录或 ProgramData 内（复用 ActionValidation.IsAllowedPath）。</item>
///   <item>.lnk 快捷方式必须由 Windows 层解析出真实目标, 再按同一套规则校验目标。</item>
/// </list>
/// </summary>
public static class PinnedItemPolicy
{
    /// <summary>禁止的脚本类扩展名（忽略大小写）。</summary>
    public static readonly IReadOnlySet<string> DeniedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".bat", ".ps1", ".psm1", ".vbs", ".vbe", ".scr", ".cmd", ".js", ".jse", ".wsf", ".hta", ".com",
    };

    private const string ShortcutExtension = ".lnk";

    /// <summary>路径扩展名是否在禁止名单里（拖放场景可复用）。</summary>
    public static bool IsDeniedExtension(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;

        string extension;
        try { extension = Path.GetExtension(path); }
        catch (ArgumentException) { return false; }

        return !string.IsNullOrEmpty(extension) && DeniedExtensions.Contains(extension);
    }

    /// <summary>
    /// 校验一个固定项。
    /// </summary>
    /// <param name="item">固定项定义。</param>
    /// <param name="resolvedLinkTarget">.lnk 的真实目标（由 Windows 层解析后传入）。</param>
    /// <param name="userRoot">用户目录根 (默认当前用户目录)。</param>
    /// <param name="programDataRoot">ProgramData 根 (默认环境变量)。</param>
    /// <param name="requireExists">是否要求目标真实存在（单测可关闭）。</param>
    public static PinnedValidation Validate(
        PinnedItemDefinition item,
        string? resolvedLinkTarget = null,
        string? userRoot = null,
        string? programDataRoot = null,
        bool requireExists = true)
    {
        string? rawPath = item.Path;
        var raw = rawPath?.Trim();
        if (string.IsNullOrEmpty(raw)) return new PinnedValidation(false, null, "路径为空");

        // .lnk 只认解析出来的真实目标: 快捷方式本身放在哪儿不重要, 真正被打开的是目标。
        if (IsShortcut(raw))
        {
            var target = resolvedLinkTarget?.Trim();
            if (string.IsNullOrEmpty(target)) return new PinnedValidation(false, null, "快捷方式目标未解析");
            if (IsShortcut(target)) return new PinnedValidation(false, null, "快捷方式目标仍是快捷方式");
            return ValidateTarget(target, item.Kind, userRoot, programDataRoot, requireExists);
        }

        return ValidateTarget(raw, item.Kind, userRoot, programDataRoot, requireExists);
    }

    private static PinnedValidation ValidateTarget(
        string raw,
        PinnedItemKind kind,
        string? userRoot,
        string? programDataRoot,
        bool requireExists)
    {
        // 与 ActionValidation 一致: 先展开环境变量, 再要求绝对路径。
        var expanded = Environment.ExpandEnvironmentVariables(raw);
        if (!Path.IsPathFullyQualified(expanded))
            return new PinnedValidation(false, null, $"路径必须为绝对路径: {raw}");

        if (!ActionValidation.IsAllowedPath(expanded, out var normalized, userRoot, programDataRoot))
            return new PinnedValidation(false, null, $"路径越界或非法: {raw}");

        if (IsDeniedExtension(normalized))
            return new PinnedValidation(false, null, $"脚本类扩展名已禁止: {Path.GetExtension(normalized)}");

        if (requireExists)
        {
            if (kind == PinnedItemKind.Folder)
            {
                if (!Directory.Exists(normalized))
                    return new PinnedValidation(false, null, $"目录不存在: {normalized}");
            }
            else if (!File.Exists(normalized))
            {
                return new PinnedValidation(false, null, $"文件不存在: {normalized}");
            }
        }

        return new PinnedValidation(true, normalized, null);
    }

    private static bool IsShortcut(string path)
    {
        var extension = Path.GetExtension(path);
        return !string.IsNullOrEmpty(extension)
            && extension.Equals(ShortcutExtension, StringComparison.OrdinalIgnoreCase);
    }
}
