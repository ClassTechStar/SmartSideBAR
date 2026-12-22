// 合成鼠标事件过滤（方案 §10.2）。
// Windows 在触控/笔之后会合成鼠标消息：笔刚落下 120ms 内的鼠标按下会被当成
// 「另一只笔」→ 同一笔被画两遍。这里在笔事件后短暂压制鼠标事件。
namespace SmartSideBAR.Windows.Input;

public sealed class SyntheticMouseFilter
{
    /// <summary>笔事件后压制鼠标事件的时长（毫秒）。</summary>
    public double SuppressWindowMs { get; init; } = 120;

    private double? _lastPenMs;

    /// <summary>记一笔笔/触控事件。</summary>
    public void NotePenEvent(double timestampMs) => _lastPenMs = timestampMs;

    /// <summary>该鼠标事件是否应被丢弃（笔事件后的一小段时间内）。</summary>
    public bool ShouldSuppressMouse(double timestampMs)
    {
        if (_lastPenMs is not { } pen) return false;
        var dt = timestampMs - pen;
        if (dt < 0) return false; // 时间倒流（时钟跳变）时不压制
        return dt < SuppressWindowMs;
    }

    public void Reset() => _lastPenMs = null;
}
