// 输入设备画像（方案 §10.1 / §10.3）：鼠标 / 触控 / 屏幕笔 / 数位板四套参数。
// 同一套墨迹参数在鼠标与笔之间差异极大 —— 画像把「平滑强度 / 预测时长 / 压感倍率 /
// 手掌阈值 / 笔锋策略」打包，自动识别后也可手动覆盖。
namespace SmartSideBAR.Core.Ink;

public enum InkDeviceKind { Mouse, Touch, Stylus, Tablet }

public sealed record InputProfile(
    InkDeviceKind Kind,
    string Name,
    /// <summary>平滑修正系数（越大越跟手）。</summary>
    double SmoothingAlpha,
    /// <summary>预测时长（毫秒，0–16）。</summary>
    double PredictionMs,
    /// <summary>压感倍率（硬件压感 → 笔宽）。</summary>
    double PressureGain,
    /// <summary>手掌接触面积阈值。</summary>
    double PalmAreaThreshold,
    /// <summary>手掌持续时长阈值（毫秒）。</summary>
    double PalmMinDurationMs,
    bool EnablePalmErase,
    bool EnablePenBarrelErase,
    NibMode Nib,
    bool EnableResampling);

public static class InputProfiles
{
    /// <summary>鼠标：无压感、无预测、平滑最重（鼠标抖动大）。</summary>
    public static InputProfile Mouse { get; } = new(
        InkDeviceKind.Mouse, "鼠标", 0.45, 0, 1.0, 0.35, 120, false, false, NibMode.Speed, true);

    /// <summary>触控：无压感、关闭预测（手指抖动大）、不放大倍率。</summary>
    public static InputProfile Touch { get; } = new(
        InkDeviceKind.Touch, "触控", 0.5, 0, 1.0, 0.3, 140, false, false, NibMode.Speed, true);

    /// <summary>屏幕笔：有压感、短预测、笔身可当橡皮。</summary>
    public static InputProfile Stylus { get; } = new(
        InkDeviceKind.Stylus, "屏幕笔", 0.6, 6, 1.0, 0.35, 120, false, true, NibMode.Pressure, true);

    /// <summary>数位板：压感最线性、预测略长（笔尖离屏有距离）。</summary>
    public static InputProfile Tablet { get; } = new(
        InkDeviceKind.Tablet, "数位板", 0.55, 8, 1.15, 0.4, 150, false, true, NibMode.Pressure, true);

    public static InputProfile For(InkDeviceKind kind) => kind switch
    {
        InkDeviceKind.Touch => Touch,
        InkDeviceKind.Stylus => Stylus,
        InkDeviceKind.Tablet => Tablet,
        _ => Mouse,
    };

    /// <summary>
    /// 自动识别：优先数位板（笔 + 触摸），其次屏幕笔，其次触控，最后鼠标。
    /// </summary>
    public static InputProfile Detect(bool hasStylus, bool hasTouch, bool isTablet)
    {
        if (hasStylus && hasTouch && isTablet) return Tablet;
        if (hasStylus) return Stylus;
        if (hasTouch) return Touch;
        return Mouse;
    }

    /// <summary>把画像转成平滑器参数。</summary>
    public static StrokeModelerOptions ToModelerOptions(this InputProfile profile)
        => new()
        {
            SmoothingAlpha = Math.Clamp(profile.SmoothingAlpha, 0.05, 1.0),
            PredictionMs = Math.Clamp(profile.PredictionMs, 0, 16),
            EnableResampling = profile.EnableResampling,
        };

    /// <summary>把画像转成语义判定参数。</summary>
    public static InputSemanticsOptions ToSemanticsOptions(this InputProfile profile)
        => new()
        {
            EnablePalmErase = profile.EnablePalmErase,
            EnablePenBarrelErase = profile.EnablePenBarrelErase,
            PalmAreaThreshold = profile.PalmAreaThreshold,
            PalmMinDurationMs = profile.PalmMinDurationMs,
        };
}
