// 聚光灯 / 放大镜 / 焦点引导（方案 §6）。
namespace SmartSideBAR.Core.Configuration;

public sealed record SpotlightConfig
{
    /// <summary>聚光与放大总开关。</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>区域外压暗的不透明度 (0~1)。</summary>
    public double DimAlpha { get; init; } = 0.75;

    /// <summary>透明聚光：只描边不压暗。</summary>
    public bool TransparentMode { get; init; }

    /// <summary>放大倍数。</summary>
    public double MagnifyFactor { get; init; } = 2.0;

    /// <summary>焦点引导聚光时长 (ms)。</summary>
    public int FocusGuideDurationMs { get; init; } = 800;

    /// <summary>是否显示演示框（预览区域边界）。</summary>
    public bool ShowDemoFrame { get; init; } = true;
}
