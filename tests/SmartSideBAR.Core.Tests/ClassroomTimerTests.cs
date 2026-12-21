// 课堂计时器（S1）测试：到点一次且仅一次、暂停恢复、正计时、进度与边界。
using SmartSideBAR.Core.Timers;

namespace SmartSideBAR.Core.Tests;

public class ClassroomTimerTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void 开始前处于Idle()
    {
        var t = new ClassroomTimer();
        t.Configure(TimeSpan.FromSeconds(10));
        Assert.Equal(TimerState.Idle, t.State);
        Assert.Equal(TimeSpan.Zero, t.ElapsedAt(T0));
    }

    [Fact]
    public void 倒计时到点只触发一次()
    {
        var t = new ClassroomTimer();
        t.Configure(TimeSpan.FromSeconds(10));
        t.Start(T0);

        Assert.False(t.Tick(T0.AddSeconds(9)));
        Assert.True(t.Tick(T0.AddSeconds(10)));
        Assert.False(t.Tick(T0.AddSeconds(11))); // 不重复触发
        Assert.Equal(TimerState.Finished, t.State);
        Assert.Equal(TimeSpan.Zero, t.SnapshotAt(T0.AddSeconds(15)).Remaining);
    }

    [Fact]
    public void 暂停与恢复累计时间()
    {
        var t = new ClassroomTimer();
        t.Configure(TimeSpan.FromSeconds(10));
        t.Start(T0);
        t.Pause(T0.AddSeconds(4));
        Assert.Equal(TimerState.Paused, t.State);
        Assert.Equal(TimeSpan.FromSeconds(4), t.ElapsedAt(T0.AddSeconds(100)));

        t.Start(T0.AddSeconds(100)); // 恢复到 Running
        Assert.Equal(TimerState.Running, t.State);
        Assert.True(t.Tick(T0.AddSeconds(106))); // 4 + 6 = 10
    }

    [Fact]
    public void 正计时不自动结束()
    {
        var t = new ClassroomTimer();
        t.Configure(TimeSpan.FromSeconds(10), TimerMode.CountUp);
        t.Start(T0);
        Assert.False(t.Tick(T0.AddSeconds(30)));
        Assert.Equal(TimerState.Running, t.State);
        Assert.Equal(TimeSpan.FromSeconds(30), t.SnapshotAt(T0.AddSeconds(30)).Elapsed);
        Assert.Equal(TimeSpan.Zero, t.SnapshotAt(T0.AddSeconds(30)).Remaining);
    }

    [Fact]
    public void 进度在零到一之间()
    {
        var t = new ClassroomTimer();
        t.Configure(TimeSpan.FromSeconds(10));
        t.Start(T0);
        Assert.Equal(0, t.SnapshotAt(T0).Progress);
        Assert.Equal(0.5, t.SnapshotAt(T0.AddSeconds(5)).Progress, 3);
        Assert.Equal(1, t.SnapshotAt(T0.AddSeconds(12)).Progress, 3);
    }

    [Fact]
    public void 重置回到Idle并保留目标()
    {
        var t = new ClassroomTimer();
        t.Configure(TimeSpan.FromSeconds(20));
        t.Start(T0);
        t.Tick(T0.AddSeconds(25));
        Assert.Equal(TimerState.Finished, t.State);
        t.Reset();
        Assert.Equal(TimerState.Idle, t.State);
        Assert.Equal(TimeSpan.FromSeconds(20), t.Target);
        Assert.Equal(TimeSpan.Zero, t.ElapsedAt(T0));
    }

    [Fact]
    public void 负数目标按零处理()
    {
        var t = new ClassroomTimer();
        t.Configure(TimeSpan.FromSeconds(-5));
        Assert.Equal(TimeSpan.Zero, t.Target);
    }

    [Fact]
    public void 重复开始不重置已用时间()
    {
        var t = new ClassroomTimer();
        t.Configure(TimeSpan.FromSeconds(10));
        t.Start(T0);
        t.Start(T0.AddSeconds(3)); // 已 Running → 忽略
        Assert.Equal(TimeSpan.FromSeconds(3), t.ElapsedAt(T0.AddSeconds(3)));
    }
}
