// URI 方案白名单（G3）。默认 http/https + 希沃/班级工具的厂商方案；
// 管理员可在策略层（policy.allowedUriSchemes）增删——为空时用默认。
// 只允许绝对 URI；拒绝 javascript:/file:/data: 等危险方案。
using System.Collections.Generic;

namespace SmartSideBAR.Core.Actions;

public readonly record struct UriCheck(bool Ok, Uri? Uri, string Code, string Message, string Hint)
{
    public static UriCheck Pass(Uri uri) => new(true, uri, "", "", "");
    public static UriCheck Fail(string code, string message, string hint) => new(false, null, code, message, hint);
}

public static class UriSchemePolicy
{
    /// <summary>默认方案（最小集）：网页 + 希沃 ICC + 截屏工具 + 班级工具。</summary>
    public static readonly IReadOnlyList<string> DefaultSchemes =
        ["http", "https", "icc", "ms-screenclip", "classisland"];

    /// <summary>策略列表为空（未配置）时回落到默认；否则以策略列表为准（可增可删）。</summary>
    public static IReadOnlyList<string> Effective(IEnumerable<string>? configured)
    {
        if (configured is null) return DefaultSchemes;
        var list = configured
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim().ToLowerInvariant())
            .Distinct()
            .ToArray();
        return list.Length > 0 ? list : DefaultSchemes;
    }

    public static bool IsAllowed(string? url, IEnumerable<string>? configured = null)
        => Validate(url, configured).Ok;

    public static UriCheck Validate(string? url, IEnumerable<string>? configured = null)
    {
        if (string.IsNullOrWhiteSpace(url))
            return UriCheck.Fail("uri.empty", "链接为空", "请填写完整的 URL，例如 https://example.com");

        if (!System.Uri.TryCreate(url.Trim(), System.UriKind.Absolute, out var uri))
            return UriCheck.Fail("uri.invalid", $"不是合法的绝对地址: {url}", "请以 https:// 开头，或使用受支持的厂商方案（icc://）");

        var scheme = uri.Scheme.ToLowerInvariant();
        var allowed = Effective(configured);
        if (!allowed.Contains(scheme, StringComparer.OrdinalIgnoreCase))
        {
            return UriCheck.Fail(
                "uri.scheme",
                $"URL 不在允许范围 (允许方案: {string.Join("/", allowed)}): {url}",
                "若需打开该类型链接，请让管理员在策略层 policy.allowedUriSchemes 添加对应方案；http/https 始终可用");
        }
        return UriCheck.Pass(uri);
    }
}
