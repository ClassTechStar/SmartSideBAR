// 墨迹回放（方案 §7.6）：按原始时间戳重演书写过程，支持 0.5× / 1× / 2×。
// 纯逻辑：算出每帧的坐标与相对延迟，UI 只负责按帧重绘。
namespace SmartSideBAR.Core.Ink;

public readonly record struct InkReplayFrame(double X, double Y, double Pressure, double DelayMs);

public static class InkReplay
{
    /// <summary>支持的倍速。</summary>
    public static readonly IReadOnlyList<double> SupportedSpeeds = [0.5, 1.0, 2.0];

    /// <summary>把一串采样点转成回放帧（DelayMs = 相对上一帧的等待时长）。</summary>
    public static IReadOnlyList<InkReplayFrame> Build(IReadOnlyList<InkSample> samples, double speed = 1.0)
    {
        if (samples.Count == 0) return [];
        var factor = speed <= 0 ? 1.0 : Math.Clamp(speed, 0.1, 8.0);
        var frames = new List<InkReplayFrame>(samples.Count);
        var prevMs = samples[0].TimestampMs;
        for (var i = 0; i < samples.Count; i++)
        {
            var s = samples[i];
            var delay = i == 0 ? 0 : Math.Max(0, (s.TimestampMs - prevMs) / factor);
            if (i > 0) prevMs = s.TimestampMs;
            frames.Add(new InkReplayFrame(s.X, s.Y, s.Pressure, delay));
        }
        return frames;
    }

    /// <summary>回放总时长。</summary>
    public static TimeSpan TotalDuration(IReadOnlyList<InkSample> samples, double speed = 1.0)
    {
        if (samples.Count < 2) return TimeSpan.Zero;
        var span = samples[^1].TimestampMs - samples[0].TimestampMs;
        if (span <= 0) return TimeSpan.Zero;
        var factor = speed <= 0 ? 1.0 : Math.Clamp(speed, 0.1, 8.0);
        return TimeSpan.FromMilliseconds(span / factor);
    }
}
