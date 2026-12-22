// 指针事件 → 墨迹语义输入（UI 层适配，方案 §6.1 / §6.4 / §10.2）。
//
// Avalonia 11.3 的 PointerUpdateKind 只有鼠标按键系列，没有 Pen/Touch 之分 ——
// 笔与触控要靠 IPointer.Type 判断；压感用 PointerPointProperties.Pressure（笔才有真值）；
// 接触面积用 ContactRect（触控手掌大、指尖小）—— 正是「手掌即擦」需要的信号。
using Avalonia.Input;
using SmartSideBAR.Core.Ink;

namespace SmartSideBAR.Avalonia.Ui;

internal static class InkPointerInput
{
    /// <summary>指针类型 → 墨迹角色。</summary>
    public static InkInputRole RoleOf(IPointer? pointer) => pointer?.Type switch
    {
        PointerType.Pen => InkInputRole.Pen,
        PointerType.Touch => InkInputRole.Touch,
        _ => InkInputRole.Mouse,
    };

    /// <summary>真实压感总开关（配置 ink.realPressure，启动时写入）。关掉则一律走速度模拟。</summary>
    public static bool RealPressureEnabled { get; set; } = true;

    /// <summary>
    /// 真实压感：只有笔才有真值；鼠标 / 触控返回 null → 走速度模拟（方案 §6.3 兜底）。
    /// </summary>
    public static double? PressureOf(IPointer? pointer, PointerPointProperties props)
        => RealPressureEnabled && pointer?.Type == PointerType.Pen ? props.Pressure : null;

    /// <summary>接触面积归一化（0~1）：触控手掌接近 1，指尖很小，笔接近 0。</summary>
    public static double ContactAreaOf(PointerPointProperties props)
    {
        var rect = props.ContactRect;
        var area = Math.Max(0, rect.Width) * Math.Max(0, rect.Height);
        return Math.Clamp(area / (40.0 * 40.0), 0, 1);
    }

    /// <summary>倾斜角（度）。</summary>
    public static double TiltMagnitude(PointerPointProperties props)
        => Math.Sqrt((double)props.XTilt * props.XTilt + (double)props.YTilt * props.YTilt);
}
