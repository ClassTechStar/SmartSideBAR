// 指定窗口自动收起（方案 §12.3 / §12.4）。
// 场景: EasiNote / ClassIsland 等抢焦点的应用在前台时侧栏自动收起, 播报结束（窗口消失）后恢复。
// 纯逻辑: 只回答「此刻该不该收起 / 恢复」, 不碰窗口、不注册全局钩子。
// 时间可测: 判定吃注入的 now —— Core 里不取系统时间。
namespace SmartSideBAR.Core.Display;

/// <summary>
/// 指定进程前台 → 侧栏自动收起 / 恢复。
/// 名单来自配置（display.autoCollapseFor）；进程名比较忽略大小写与 .exe 后缀。
/// </summary>
public sealed class AutoCollapsePolicy
{
    private readonly HashSet<string> _keys;                          // 规范化后的进程名（小写、无 .exe）
    private readonly List<string> _displayNames;                     // 配置原样（去重、保序）
    private readonly Dictionary<string, DateTimeOffset> _lastCollapseAt = new(StringComparer.Ordinal);
    private readonly int _debounceMs;

    /// <summary>构造自动收起策略。</summary>
    /// <param name="processNames">名单进程名；null / 空 = 不启用任何自动收起。</param>
    /// <param name="debounceMs">去抖窗口（ms）: 同一进程连续变化时, 两次收起至少间隔这么久。</param>
    public AutoCollapsePolicy(IEnumerable<string>? processNames = null, int debounceMs = 500)
    {
        _debounceMs = Math.Max(0, debounceMs);
        _keys = new HashSet<string>(StringComparer.Ordinal);
        _displayNames = [];
        if (processNames is null) return;
        foreach (var raw in processNames)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var key = Normalize(raw);
            if (key.Length == 0) continue;
            if (_keys.Add(key)) _displayNames.Add(raw.Trim());
        }
    }

    /// <summary>配置里的进程名（去重保序, 原样返回, 供 UI 展示）。</summary>
    public IReadOnlyList<string> ProcessNames => _displayNames;

    /// <summary>去抖窗口 (ms)。</summary>
    public int DebounceMs => _debounceMs;

    /// <summary>前台进程是否在名单内。</summary>
    public bool IsListed(string? processName)
    {
        var key = Normalize(processName);
        return key.Length > 0 && _keys.Contains(key);
    }

    /// <summary>
    /// 是否应当收起侧栏: 名单内 + 已过去抖窗口。
    /// 去抖语义: 同一进程连续变化时, 两次收起至少间隔 DebounceMs; 首次遇到立即返回 true。
    /// </summary>
    public bool ShouldCollapse(string? foregroundProcessName, DateTimeOffset now)
    {
        var key = Normalize(foregroundProcessName);
        if (key.Length == 0 || !_keys.Contains(key)) return false;
        if (_lastCollapseAt.TryGetValue(key, out var last) &&
            now - last < TimeSpan.FromMilliseconds(_debounceMs)) return false;
        _lastCollapseAt[key] = now;
        return true;
    }

    /// <summary>是否应当恢复侧栏: 当前前台进程不在名单内（含窗口消失、前台为空）。</summary>
    public bool ShouldRestore(string? foregroundProcessName, DateTimeOffset now)
    {
        if (IsListed(foregroundProcessName)) return false;
        Prune(now);
        return true;
    }

    /// <summary>
    /// 单条配置的进程名是否与当前前台进程匹配（忽略大小写与 .exe 后缀）。
    /// 供上层把「全屏收起」与「指定窗口收起」合到同一条判定路径。
    /// </summary>
    public static bool Matches(string? configured, string? foregroundProcessName)
    {
        var a = Normalize(configured);
        var b = Normalize(foregroundProcessName);
        return a.Length > 0 && b.Length > 0 && a == b;
    }

    /// <summary>清掉早已超出去抖窗口的记账, 避免字典无限增长。</summary>
    private void Prune(DateTimeOffset now)
    {
        if (_lastCollapseAt.Count == 0) return;
        var window = TimeSpan.FromMilliseconds(_debounceMs);
        foreach (var key in _lastCollapseAt.Where(kv => now - kv.Value > window).Select(kv => kv.Key).ToArray())
            _lastCollapseAt.Remove(key);
    }

    /// <summary>进程名规范化: 去空白、去掉 .exe 后缀、转小写。</summary>
    private static string Normalize(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return string.Empty;
        var trimmed = processName.Trim();
        if (trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) trimmed = trimmed[..^4];
        return trimmed.ToLowerInvariant();
    }
}
