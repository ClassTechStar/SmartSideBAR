// 翻页令牌桶（方案 §5.3）。纯逻辑：时间经 TimeProvider 注入，便于单测。
// 规则：1 秒窗口内最多消费 1 个令牌 —— 触屏连点 / 回声按键不会连翻两页。
// 按钮与键盘共用同一个闸门实例（UI 层只调 TryConsume）。
namespace SmartSideBAR.Core.Presentation;

public sealed class PageTurnGate
{
    /// <summary>Luminalium 同源窗口：1 秒。</summary>
    public static readonly TimeSpan DefaultWindow = TimeSpan.FromSeconds(1);

    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _window;
    private readonly object _gate = new();
    private DateTimeOffset? _lastConsumed;

    public PageTurnGate(TimeProvider? timeProvider = null, TimeSpan? window = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _window = window is { } w && w > TimeSpan.Zero ? w : DefaultWindow;
    }

    public TimeSpan Window => _window;

    /// <summary>尝试消费一个令牌。true = 这一下真的翻页；false = 仍在冷却窗口内。</summary>
    public bool TryConsume()
    {
        var now = _timeProvider.GetUtcNow();
        lock (_gate)
        {
            if (_lastConsumed is { } last && now - last < _window) return false;
            _lastConsumed = now;
            return true;
        }
    }

    /// <summary>距下一次可消费还需多久；null = 现在就能消费。</summary>
    public TimeSpan? CooldownRemaining()
    {
        var now = _timeProvider.GetUtcNow();
        lock (_gate)
        {
            if (_lastConsumed is not { } last) return null;
            var remain = _window - (now - last);
            return remain > TimeSpan.Zero ? remain : null;
        }
    }

    /// <summary>清空冷却（文档切换 / 放映结束时调用）。</summary>
    public void Reset()
    {
        lock (_gate) _lastConsumed = null;
    }
}
