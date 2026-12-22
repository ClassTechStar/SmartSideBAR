// 双指手势仲裁（方案 §6.5）。
// 第二触点在 cancelWindowMs 内落下 → 取消当前单笔（用户其实想缩放/平移，不是画线）；
// 超过该窗口才落下 → 视为「笔仍在写」，不打断。
namespace SmartSideBAR.Core.Ink;

public sealed class TwoFingerGate
{
    /// <summary>第二触点落下后取消当前单笔的时间窗（毫秒）。</summary>
    public double CancelWindowMs { get; init; } = 80;

    public TwoFingerGate(double cancelWindowMs = 80) => CancelWindowMs = cancelWindowMs;

    private readonly Dictionary<int, (double X, double Y, double TimestampMs)> _active = [];
    private double? _firstDownMs;
    private bool _cancelStroke;

    public int ActivePointers => _active.Count;

    /// <summary>当前是否处于双指手势（两个及以上触点）。</summary>
    public bool IsGesture => _active.Count >= 2;

    /// <summary>是否需要取消正在进行的单笔（第二触点来得太快的信号）。</summary>
    public bool ShouldCancelActiveStroke => _cancelStroke;

    public void OnDown(int pointerId, double x, double y, double timestampMs)
    {
        if (_active.Count == 0) _firstDownMs = timestampMs;
        else if (_active.Count == 1 && _firstDownMs is { } first)
        {
            if (timestampMs - first <= CancelWindowMs) _cancelStroke = true;
        }
        _active[pointerId] = (x, y, timestampMs);
    }

    public void OnMove(int pointerId, double x, double y, double timestampMs)
    {
        if (_active.ContainsKey(pointerId)) _active[pointerId] = (x, y, timestampMs);
    }

    public void OnUp(int pointerId)
    {
        if (!_active.Remove(pointerId)) return;
        if (_active.Count == 0)
        {
            _firstDownMs = null;
            _cancelStroke = false;
        }
    }

    public void Reset()
    {
        _active.Clear();
        _firstDownMs = null;
        _cancelStroke = false;
    }
}
