// 外部看门狗策略（S5）测试：正常退出不拉起、崩溃拉起、第 2 次安全模式、1 小时 3 次上限、延迟。
using SmartSideBAR.Core.Diagnostics;

namespace SmartSideBAR.Core.Tests;

public class GuardianPolicyTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void 正常退出不拉起()
    {
        var d = new GuardianPolicy().Decide(0, T0, []);
        Assert.False(d.Restart);
        Assert.Contains("正常退出", d.Reason);
    }

    [Fact]
    public void 异常退出拉起且首次不安全模式()
    {
        var d = new GuardianPolicy().Decide(1, T0, []);
        Assert.True(d.Restart);
        Assert.False(d.SafeMode);
    }

    [Fact]
    public void 第二次拉起进入安全模式()
    {
        var d = new GuardianPolicy().Decide(1, T0, [T0.AddMinutes(-1)]);
        Assert.True(d.Restart);
        Assert.True(d.SafeMode);
    }

    [Fact]
    public void 一小时内三次后停止拉起()
    {
        var policy = new GuardianPolicy();
        var restarts = new[] { T0.AddMinutes(-30), T0.AddMinutes(-20), T0.AddMinutes(-10) };
        var d = policy.Decide(1, T0, restarts);
        Assert.False(d.Restart);
        Assert.Contains("停止", d.Reason);
    }

    [Fact]
    public void 超过一小时的不计入上限()
    {
        var restarts = new[] { T0.AddHours(-2), T0.AddMinutes(-30), T0.AddMinutes(-20) };
        var d = new GuardianPolicy().Decide(1, T0, restarts);
        Assert.True(d.Restart);
        Assert.False(d.SafeMode); // 窗口内只有 2 次，不是第 2 次拉起
    }

    [Fact]
    public void 延迟未到不满足()
    {
        var policy = new GuardianPolicy();
        Assert.False(policy.DelayElapsed(T0, T0.AddSeconds(4)));
        Assert.True(policy.DelayElapsed(T0, T0.AddSeconds(5)));
    }
}
