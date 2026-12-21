// 冷启动分步计时测试（方案 §11）: 计时记录、总耗时、慢步骤筛选、中文摘要。
using SmartSideBAR.Core.Diagnostics;

namespace SmartSideBAR.Core.Tests;

public class StartupTimelineTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Begin与Dispose记录步骤耗时()
    {
        var clock = new FakeClock(T0);
        var timeline = new StartupTimeline(clock);
        using (timeline.Begin(StartupStage.Config)) clock.Advance(TimeSpan.FromMilliseconds(120));

        var step = Assert.Single(timeline.Steps);
        Assert.Equal(StartupStage.Config, step.Stage);
        Assert.Equal(TimeSpan.FromMilliseconds(120), step.Duration);
    }

    [Fact]
    public void 总耗时为各步骤之和()
    {
        var clock = new FakeClock(T0);
        var timeline = new StartupTimeline(clock);
        using (timeline.Begin(StartupStage.Config)) clock.Advance(TimeSpan.FromMilliseconds(120));
        using (timeline.Begin(StartupStage.Window)) clock.Advance(TimeSpan.FromMilliseconds(300));

        Assert.Equal(2, timeline.Steps.Count);
        Assert.Equal(TimeSpan.FromMilliseconds(420), timeline.Total);
    }

    [Fact]
    public void 慢步骤按阈值筛出()
    {
        var clock = new FakeClock(T0);
        var timeline = new StartupTimeline(clock);
        using (timeline.Begin(StartupStage.Config)) clock.Advance(TimeSpan.FromMilliseconds(120));
        using (timeline.Begin(StartupStage.Hook)) clock.Advance(TimeSpan.FromMilliseconds(1500));

        var slow = timeline.SlowSteps(TimeSpan.FromSeconds(1));
        var step = Assert.Single(slow);
        Assert.Equal(StartupStage.Hook, step.Stage);
        Assert.Empty(timeline.SlowSteps(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void 摘要包含阶段名与慢标注()
    {
        var clock = new FakeClock(T0);
        var timeline = new StartupTimeline(clock);
        using (timeline.Begin(StartupStage.Config)) clock.Advance(TimeSpan.FromMilliseconds(120));
        using (timeline.Begin(StartupStage.PresentationProbe)) clock.Advance(TimeSpan.FromMilliseconds(1500));

        var text = timeline.Describe(TimeSpan.FromSeconds(1));
        Assert.Contains("配置", text);
        Assert.Contains("放映探测", text);
        Assert.Contains("慢", text);
        Assert.Contains("合计", text);
    }

    [Fact]
    public void 摘要列出全部阶段名()
    {
        var clock = new FakeClock(T0);
        var timeline = new StartupTimeline(clock);
        foreach (var stage in Enum.GetValues<StartupStage>())
            using (timeline.Begin(stage)) clock.Advance(TimeSpan.FromMilliseconds(10));

        var text = timeline.Describe(TimeSpan.FromSeconds(1));
        foreach (var name in new[] { "配置", "策略", "窗口", "钩子", "放映探测", "更新检查" })
            Assert.Contains(name, text);
        Assert.DoesNotContain("慢", text);
    }

    [Fact]
    public void 同阶段重复计时按追加记录()
    {
        var clock = new FakeClock(T0);
        var timeline = new StartupTimeline(clock);
        using (timeline.Begin(StartupStage.Window)) clock.Advance(TimeSpan.FromMilliseconds(100));
        using (timeline.Begin(StartupStage.Window)) clock.Advance(TimeSpan.FromMilliseconds(200));

        Assert.Equal(2, timeline.Steps.Count);
        Assert.Equal(TimeSpan.FromMilliseconds(300), timeline.Total);
    }

    [Fact]
    public void 重复释放只记录一次()
    {
        var clock = new FakeClock(T0);
        var timeline = new StartupTimeline(clock);
        var scope = timeline.Begin(StartupStage.Policy);
        clock.Advance(TimeSpan.FromMilliseconds(50));
        scope.Dispose();
        scope.Dispose();

        Assert.Single(timeline.Steps);
    }

    [Fact]
    public void 空时间线摘要可用()
    {
        var timeline = new StartupTimeline(new FakeClock(T0));
        Assert.Empty(timeline.Steps);
        Assert.Equal(TimeSpan.Zero, timeline.Total);
        Assert.Contains("无记录", timeline.Describe(TimeSpan.FromSeconds(1)));
    }

    /// <summary>可控时钟: 只推进 GetUtcNow, 便于断言耗时。</summary>
    private sealed class FakeClock(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now += delta;
    }
}
