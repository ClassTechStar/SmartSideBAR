// 焦点引导（方案 §6.3）：从面板打开「计时器 / 板中板」时聚光 800ms 指向目标窗口再淡出。
// 只产出计划，不负责播放；播放由 UI 层按 Duration / Animate 执行。
namespace SmartSideBAR.Core.Overlay;

/// <summary>焦点引导播放计划：目标区域 + 持续时长 + 是否做渐变动画。</summary>
public sealed record FocusGuidePlan(SpotlightRegion Region, TimeSpan Duration, bool Animate);

/// <summary>焦点引导计划工厂。</summary>
public static class FocusGuidePlanFactory
{
    /// <summary>默认聚光时长 800ms。</summary>
    public static readonly TimeSpan DefaultDuration = TimeSpan.FromMilliseconds(800);

    /// <summary>生成计划（无内边距）。</summary>
    public static FocusGuidePlan Create(SpotlightRegion target, bool reduceMotion, TimeSpan? duration = null)
        => Create(target, 0, reduceMotion, duration);

    /// <summary>
    /// 生成计划：目标区域向外扩 padding 后聚光。
    /// 减少动效时直接显示（Animate=false、Duration=Zero，不做渐变）；
    /// 否则时长取 duration（默认 800ms）。
    /// </summary>
    public static FocusGuidePlan Create(
        SpotlightRegion target, double padding, bool reduceMotion, TimeSpan? duration = null)
    {
        var region = Pad(target, padding);
        if (reduceMotion) return new FocusGuidePlan(region, TimeSpan.Zero, false);

        var d = duration ?? DefaultDuration;
        if (d < TimeSpan.Zero) d = TimeSpan.Zero;
        return new FocusGuidePlan(region, d, d > TimeSpan.Zero);
    }

    private static SpotlightRegion Pad(SpotlightRegion region, double padding)
    {
        if (padding <= 0) return region;
        return new SpotlightRegion(
            region.X - padding,
            region.Y - padding,
            region.Width + padding * 2,
            region.Height + padding * 2);
    }
}
