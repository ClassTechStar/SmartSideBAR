// 机型预设（方案 §10.4）：希沃三/五/六代、鸿合、MAXHUB、通用。
// 选定机型 → 一套推荐参数（压感倍率 / 手掌阈值 / 悬浮条拦截 / 自动折叠）。
namespace SmartSideBAR.Core.Ink;

public enum BoardModel { Generic, SeewoGen3, SeewoGen5, SeewoGen6, HiteVision, MaxHub }

public sealed record DevicePreset(
    BoardModel Model,
    string Name,
    double PressureGain,
    double PalmAreaThreshold,
    bool EnablePalmErase,
    /// <summary>是否建议开启厂商悬浮条拦截。</summary>
    bool BlockFloatingBar,
    /// <summary>是否建议把厂商白板进程加进自动折叠名单。</summary>
    bool AutoCollapse);

public static class DevicePresets
{
    public static DevicePreset Generic { get; } = new(
        BoardModel.Generic, "通用", 1.0, 0.35, false, false, false);

    public static DevicePreset SeewoGen3 { get; } = new(
        BoardModel.SeewoGen3, "希沃三代机", 0.9, 0.4, false, true, true);

    public static DevicePreset SeewoGen5 { get; } = new(
        BoardModel.SeewoGen5, "希沃五代机", 0.95, 0.38, false, true, true);

    /// <summary>希沃六代机：Artistry 明确适配该机型，触摸更稳，可开手掌擦。</summary>
    public static DevicePreset SeewoGen6 { get; } = new(
        BoardModel.SeewoGen6, "希沃六代机", 1.0, 0.34, true, true, true);

    public static DevicePreset HiteVision { get; } = new(
        BoardModel.HiteVision, "鸿合一体机", 1.0, 0.36, false, true, true);

    public static DevicePreset MaxHub { get; } = new(
        BoardModel.MaxHub, "MAXHUB 一体机", 1.0, 0.36, false, true, true);

    public static IReadOnlyList<DevicePreset> All { get; } =
    [
        Generic, SeewoGen3, SeewoGen5, SeewoGen6, HiteVision, MaxHub,
    ];

    public static DevicePreset For(BoardModel model) => model switch
    {
        BoardModel.SeewoGen3 => SeewoGen3,
        BoardModel.SeewoGen5 => SeewoGen5,
        BoardModel.SeewoGen6 => SeewoGen6,
        BoardModel.HiteVision => HiteVision,
        BoardModel.MaxHub => MaxHub,
        _ => Generic,
    };

    /// <summary>把机型预设套到设备画像上（压感倍率与手掌阈值覆盖）。</summary>
    public static InputProfile Apply(this DevicePreset preset, InputProfile profile)
        => profile with
        {
            PressureGain = preset.PressureGain,
            PalmAreaThreshold = preset.PalmAreaThreshold,
            EnablePalmErase = preset.EnablePalmErase,
        };
}
