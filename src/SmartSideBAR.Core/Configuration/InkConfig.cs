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

    /// <summary>倾斜笔尖 / 指尖精确擦。</summary>
    public bool EnableFingertipErase { get; init; } = true;

    /// <summary>预测时长（毫秒，0–16）；0 = 不预测。</summary>
    public double PredictionMs { get; init; } = 6;

    /// <summary>屏幕边缘翻页区宽度（DIP）；0 = 关闭。</summary>
    public double EdgePageTurnWidthDip { get; init; } = 96;

    /// <summary>墨迹自动保存：保留最近多少个演示。</summary>
    public int InkKeepPresentations { get; init; } = 30;

    /// <summary>墨迹自动保存：保留多少天。</summary>
    public int InkKeepDays { get; init; } = 180;

    /// <summary>把笔迹写到文档同目录（随 PPT 携带）。</summary>
    public bool InkPortableWithDocument { get; init; }
}
