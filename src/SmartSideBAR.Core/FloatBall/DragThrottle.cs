// 悬浮球拖拽节流 (P1-C)。
// 120Hz 触屏每秒派发 120 次 PointerMoved，每次都写 Window.Position 会同步走 SetWindowPos，
// 低配一体机上拖拽跟随迟滞。这里只做"最小间隔内丢弃中间帧"，松手仍由吸附逻辑做最终定位。
namespace SmartSideBAR.Core.FloatBall;

public sealed class DragThrottle(int minIntervalMs = 16)
{
    private readonly int _minIntervalMs = Math.Max(0, minIntervalMs);
    private long _lastApplyMs = long.MinValue;

    /// <summary>本帧是否允许写窗口位置。时间源由调用方传入（毫秒），便于单测。</summary>
    public bool ShouldApply(long nowMs)
    {
        if (_lastApplyMs != long.MinValue && nowMs - _lastApplyMs < _minIntervalMs) return false;
        _lastApplyMs = nowMs;
        return true;
    }

    /// <summary>下一次移动无条件放行（吸附/松手前调用）。</summary>
    public void Reset() => _lastApplyMs = long.MinValue;
}
