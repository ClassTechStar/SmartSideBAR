// 墨迹点与宽度模型（方案 §6.1 / §6.3）。纯逻辑：Core 不碰硬件、不碰 UI。
// 三处公式来源：
//   · 压力→宽度：分段线性（令牌给 0.5–1.6 倍），保证单调 —— 压感屏上「按得越重越粗」；
//   · 笔锋兜底：ICC 起收笔锋公式 (0.5 - p) * (n - i) / x + p（两端细、中间满），
//     给没有压感屏的设备补出「起收笔渐变」；
//   · 速度衰减：沿用 ICC 速度模拟（慢 0.9 / 中速 0.5 / 快 0.22），快则细。
namespace SmartSideBAR.Core.Ink;

/// <summary>一个墨迹采样点（压感 0~1，倾斜角为度，时间戳为毫秒）。</summary>
public readonly record struct InkSample(
    double X,
    double Y,
    double Pressure,
    double TiltX,
    double TiltY,
    double TimestampMs);

/// <summary>笔锋策略。</summary>
public enum NibMode
{
    /// <summary>不模拟笔锋（只有真实压感时用）。</summary>
    Off,

    /// <summary>按速度模拟（无压感设备默认）。</summary>
    Speed,

    /// <summary>压感优先（压感设备默认，笔锋只做起收笔微调）。</summary>
    Pressure,
}

public static class StrokeModel
{
    /// <summary>压力 → 宽度倍率的最低档（方案 §6.1 令牌区间 0.5–1.6）。</summary>
    public const double MinWidthFactor = 0.5;

    /// <summary>压力 → 宽度倍率的最高档。</summary>
    public const double MaxWidthFactor = 1.6;

    /// <summary>
    /// 压力 → 宽度倍率（分段线性，单调不减）。
    /// [0, 0.5] → [0.5, 1.0]；[0.5, 1] → [1.0, 1.6]。
    /// </summary>
    public static double WidthFactor(double pressure)
    {
        var p = Math.Clamp(pressure, 0, 1);
        return p <= 0.5
            ? MinWidthFactor + (1.0 - MinWidthFactor) * (p / 0.5)
            : 1.0 + (MaxWidthFactor - 1.0) * ((p - 0.5) / 0.5);
    }

    /// <summary>按压力算笔画宽度（base × 倍率）。</summary>
    public static double Width(double baseWidth, double pressure)
        => Math.Max(0.1, baseWidth * WidthFactor(pressure));

    /// <summary>
    /// ICC 起收笔锋公式：(0.5 - p) * (n - i) / x + p。
    /// 从起点与终点各算一次取较小者 → 两端细、中间满，笔锋自然收放。
    /// </summary>
    /// <param name="index">当前点下标（0 起）。</param>
    /// <param name="count">总点数。</param>
    /// <param name="basePressure">笔压基准（通常来自速度模拟）。</param>
    /// <param name="halfLength">渐变半程（点数的一半即可）。</param>
    public static double NibFactor(int index, int count, double basePressure, double halfLength)
    {
        if (count <= 1) return Math.Clamp(basePressure, 0.02, 1);
        var x = Math.Max(1e-6, halfLength);
        var p = Math.Clamp(basePressure, 0, 1);
        var d = Math.Min(index, count - 1 - index);
        var ramp = Math.Clamp(d / x, 0, 1);
        // ICC 起收笔锋的等价形式：两端 35%、中段满压 —— 只「收细」，不改总压感。
        // （ICC 原式 (0.5-p)*(n-i)/x+p 在 p>0.5 的真实压感下会把中段压得比基准更细，方向反了。）
        var fromEnd = p * (0.35 + 0.65 * ramp);
        return Math.Clamp(fromEnd, 0.02, 1.0);
    }

    /// <summary>
    /// 速度 → 压感因子（快则细）。speed 单位与既有 ICC 公式一致：
    /// 相邻两次采样的位移和 ÷ 20。慢 0.9 / 中速 0.5 / 快 0.22。
    /// </summary>
    public static double SpeedFactor(double speed)
    {
        var s = Math.Abs(speed);
        if (s >= 0.25) return 0.5 - 0.3 * (Math.Min(s, 1.5) - 0.3) / 1.2;
        if (s >= 0.05) return 0.5;
        return 0.5 + 0.4 * (0.05 - s) / 0.05;
    }

    /// <summary>
    /// 统一解析「这一笔这一点的压力因子」。
    /// 有真实压感时以压感为主（笔锋只做起收笔微调）；没有则退回速度模拟 + 笔锋。
    /// </summary>
    public static double ResolvePressureFactor(
        NibMode mode,
        bool hasRealPressure,
        double realPressure,
        double speedFactor,
        int index,
        int count)
    {
        var basePressure = hasRealPressure ? Math.Clamp(realPressure, 0, 1) : speedFactor;
        if (mode == NibMode.Off) return basePressure;
        if (mode == NibMode.Pressure && !hasRealPressure) return basePressure;
        var half = Math.Max(1, count / 2.0);
        var nib = NibFactor(index, count, basePressure, half);
        // 压感优先时笔锋只占 30% 权重，避免吃掉真实压感的动态
        var weight = mode == NibMode.Pressure ? 0.15 : 1.0;
        return Math.Clamp(basePressure * (1 - weight) + nib * weight, 0.02, 1.0);
    }
}
