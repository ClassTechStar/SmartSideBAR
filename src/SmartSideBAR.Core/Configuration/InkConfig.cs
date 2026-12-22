// 墨迹引擎配置（方案 §6 / §7 / §10）。
namespace SmartSideBAR.Core.Configuration;

public sealed record InkConfig
{
    /// <summary>是否读取真实压感（关掉则一律走速度模拟）。</summary>
    public bool RealPressure { get; init; } = true;

    /// <summary>笔锋：off / speed / pressure。</summary>
    public string NibMode { get; init; } = "speed";

    /// <summary>输入设备画像：auto / mouse / touch / stylus / tablet。</summary>
    public string DeviceProfile { get; init; } = "auto";

    /// <summary>机型预设：generic / seewo3 / seewo5 / seewo6 / hite / maxhub。</summary>
    public string BoardModel { get; init; } = "generic";

    /// <summary>手掌即范围擦（误判会擦掉笔迹，默认关）。</summary>
    public bool EnablePalmErase { get; init; }

    /// <summary>笔身反转当橡皮。</summary>
    public bool EnablePenBarrelErase { get; init; } = true;

    /// <summary>预测时长（毫秒，0–16）；0 = 不预测。</summary>
    public double PredictionMs { get; init; } = 6;

}
