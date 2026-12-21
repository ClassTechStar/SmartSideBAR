// smartsidebar:// 协议白名单（方案 §12.5 / §14）。
// 协议只接受已知动作 ID，不接任意命令行 —— 外部拉起的能力面必须封闭。
namespace SmartSideBAR.Core.Actions;

public static class SmartSidebarUriPolicy
{
    public const string Scheme = "smartsidebar";

    /// <summary>允许的动作 ID（外部可拉起的最小集合）。</summary>
    public static readonly IReadOnlyList<string> DefaultActions =
        ["toggle", "timer", "annotate", "collapse"];

    /// <summary>允许的查询参数名（其余参数一律忽略，不透传）。</summary>
    public static readonly IReadOnlyList<string> AllowedQueryKeys = ["target"];

    public static bool IsAllowedAction(string? action, IEnumerable<string>? allowed = null)
    {
        if (string.IsNullOrWhiteSpace(action)) return false;
        var name = action.Trim().ToLowerInvariant();
        if (name.Length == 0 || name.Length > 32) return false;
        var list = allowed ?? DefaultActions;
        return list.Any(a => string.Equals(a.Trim(), name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>解析并校验 smartsidebar:// 链接。</summary>
    public static UriCheck Validate(string? url, IEnumerable<string>? allowedActions = null)
    {
        if (string.IsNullOrWhiteSpace(url))
            return UriCheck.Fail("uri.empty", "链接为空", "请提供 smartsidebar://<动作> 形式的链接");

        if (!System.Uri.TryCreate(url.Trim(), System.UriKind.Absolute, out var uri))
            return UriCheck.Fail("uri.invalid", $"不是合法的绝对地址: {url}", "请以 smartsidebar:// 开头");

        if (!string.Equals(uri.Scheme, Scheme, StringComparison.OrdinalIgnoreCase))
        {
            return UriCheck.Fail(
                "uri.scheme",
                $"不是受支持的协议: {uri.Scheme}",
                $"只接受 {Scheme}:// 形式");
        }

        // 动作取主机名；smartsidebar:timer 这种无主机写法取首段路径
        var action = uri.Host;
        if (string.IsNullOrWhiteSpace(action))
            action = uri.AbsolutePath.Trim('/').Split('/')[0];

        if (!IsAllowedAction(action, allowedActions))
        {
            return UriCheck.Fail(
                "uri.action",
                $"动作不在白名单: {action}",
                $"允许的动作: {string.Join("/", allowedActions ?? DefaultActions)}");
        }

        // 参数白名单：出现未知参数直接拒绝，不做静默透传
        foreach (var key in uri.Query.TrimStart('?')
                     .Split('&', StringSplitOptions.RemoveEmptyEntries)
                     .Select(pair => pair.Split('=', 2)[0]))
        {
            if (!AllowedQueryKeys.Contains(key, StringComparer.OrdinalIgnoreCase))
            {
                return UriCheck.Fail(
                    "uri.param",
                    $"参数不在白名单: {key}",
                    $"允许的参数: {string.Join("/", AllowedQueryKeys)}");
            }
        }

        return UriCheck.Pass(uri);
    }
}
