// 硬件语义判定（方案 §6.4）：笔身反转 = 按笔画擦、手掌 = 范围擦、指尖/倾斜笔尖 = 精确擦。
// 纯逻辑：Core 不读硬件，只判定「这个输入点该干什么」；面积/时长阈值进设备画像可覆盖。
namespace SmartSideBAR.Core.Ink;

/// <summary>输入来源与角色。</summary>
public enum InkInputRole
{
    Pen,
    Touch,
    Mouse,
    /// <summary>笔身反转（笔尾朝下）。</summary>
    InvertedPen,
    /// <summary>硬件报告的橡皮笔尖。</summary>
    EraserTip,
}

/// <summary>这个输入点应该产生什么行为。</summary>
public enum InkInteraction
{
    /// <summary>正常书写。</summary>
    Write,
    /// <summary>按笔画擦（命中笔画整条删除）。</summary>
    StrokeErase,
    /// <summary>范围擦（手掌划过即擦一片）。</summary>
    AreaErase,
    /// <summary>精确擦（小范围，指尖或倾斜笔尖）。</summary>
    PreciseErase,
    /// <summary>忽略（不当作书写输入）。</summary>
    Ignore,
}

/// <summary>一个输入点的完整描述。</summary>
public sealed record InkPointerSample(
    InkInputRole Role,
    double X,
    double Y,
    double Pressure,
    /// <summary>接触面积（归一化 0~1；笔一般接近 0，触控手掌接近 1）。</summary>
    double ContactArea,
    double TiltX,
    double TiltY,
    double TimestampMs);

public sealed record InputSemanticsOptions
{
    /// <summary>笔身反转当橡皮（ICC IsEnableNibMode）。</summary>
    public bool EnablePenBarrelErase { get; init; } = true;

    /// <summary>手掌即范围擦。默认关 —— 误判会擦掉笔迹，按方案 §18 需用户显式开启。</summary>
    public bool EnablePalmErase { get; init; }

    /// <summary>倾斜笔尖 / 指尖精确擦。</summary>
    public bool EnableFingertipErase { get; init; } = true;

    /// <summary>判定为手掌的接触面积阈值。</summary>
    public double PalmAreaThreshold { get; init; } = 0.35;

    /// <summary>手掌需持续的时长（毫秒），避免瞬时大接触误判。</summary>
    public double PalmMinDurationMs { get; init; } = 120;

    /// <summary>判定为指尖的接触面积上限。</summary>
    public double FingertipAreaThreshold { get; init; } = 0.12;

    /// <summary>倾斜角度超过该值视为「侧锋」（度）。</summary>
    public double TiltEraseThresholdDeg { get; init; } = 45;
}

public static class InputSemantics
{
    /// <summary>无状态判定（不含手掌持续时长）。</summary>
    public static InkInteraction Classify(InkPointerSample s, InputSemanticsOptions? options = null)
    {
        var o = options ?? new InputSemanticsOptions();
        switch (s.Role)
        {
            case InkInputRole.InvertedPen:
            case InkInputRole.EraserTip:
                return o.EnablePenBarrelErase ? InkInteraction.StrokeErase : InkInteraction.Ignore;
            case InkInputRole.Touch:
                if (s.ContactArea >= o.PalmAreaThreshold) return InkInteraction.Ignore; // 手掌候选（需持续时长，由 PalmTracker 判定）
                if (o.EnableFingertipErase && TiltMagnitude(s) >= o.TiltEraseThresholdDeg)
                    return InkInteraction.PreciseErase;
                return InkInteraction.Write;
            default:
                return InkInteraction.Write;
        }
    }

    /// <summary>倾斜角幅度（度）。</summary>
    public static double TiltMagnitude(InkPointerSample s)
        => Math.Sqrt(s.TiltX * s.TiltX + s.TiltY * s.TiltY);
}

/// <summary>带状态的手掌判定：面积够大**且**持续够久才算手掌（即碰即擦）。</summary>
public sealed class PalmTracker
{
    private readonly InputSemanticsOptions _options;
    private double? _palmSinceMs;

    public PalmTracker(InputSemanticsOptions? options = null)
        => _options = options ?? new InputSemanticsOptions();

    public void Reset() => _palmSinceMs = null;

    /// <summary>判定一次输入；返回 AreaErase 表示这一下应当范围擦。</summary>
    public InkInteraction Classify(InkPointerSample s)
    {
        if (s.Role != InkInputRole.Touch)
        {
            _palmSinceMs = null;
            return InputSemantics.Classify(s, _options);
        }

        if (s.ContactArea < _options.PalmAreaThreshold)
        {
            _palmSinceMs = null;
            return InputSemantics.Classify(s, _options);
        }

        _palmSinceMs ??= s.TimestampMs;
        if (!_options.EnablePalmErase) return InkInteraction.Ignore;
        if (s.TimestampMs - _palmSinceMs.Value < _options.PalmMinDurationMs) return InkInteraction.Ignore;
        return InkInteraction.AreaErase;
    }
}
