// 指定窗口自动收起测试（方案 §12.3 / §12.4）: 名单命中、名单外、去抖窗口、恢复、大小写与 .exe 后缀。
using SmartSideBAR.Core.Display;

namespace SmartSideBAR.Core.Tests;

public class AutoCollapsePolicyTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void 名单内进程触发收起()
    {
        var p = new AutoCollapsePolicy(["EasiNote.exe"]);
        Assert.True(p.ShouldCollapse("EasiNote.exe", T0));
    }

    [Fact]
    public void 名单外进程不触发收起()
    {
        var p = new AutoCollapsePolicy(["EasiNote.exe"]);
        Assert.False(p.ShouldCollapse("chrome.exe", T0));
    }

    [Fact]
    public void 前台进程不在名单则恢复()
    {
        var p = new AutoCollapsePolicy(["EasiNote.exe", "ClassIsland.exe"]);
        Assert.True(p.ShouldRestore("chrome.exe", T0));
        Assert.False(p.ShouldRestore("EasiNote.exe", T0));
        Assert.True(p.ShouldRestore(null, T0));
    }

    [Fact]
    public void 去抖窗口内二次触发被抑制()
    {
        var p = new AutoCollapsePolicy(["EasiNote.exe"]);
        Assert.True(p.ShouldCollapse("EasiNote.exe", T0));
        Assert.False(p.ShouldCollapse("EasiNote.exe", T0.AddMilliseconds(100)));
        Assert.False(p.ShouldCollapse("EasiNote.exe", T0.AddMilliseconds(499)));
        Assert.True(p.ShouldCollapse("EasiNote.exe", T0.AddMilliseconds(600)));
    }

    [Fact]
    public void 进程名比较忽略大小写与exe后缀()
    {
        var p = new AutoCollapsePolicy(["EasiNote.exe"]);
        Assert.True(p.ShouldCollapse("easinote.exe", T0));
        Assert.True(p.ShouldCollapse("EASINOTE", T0.AddSeconds(1)));
        Assert.True(AutoCollapsePolicy.Matches("EasiNote.exe", "easinote"));
        Assert.True(AutoCollapsePolicy.Matches("EasiNote", "EASINOTE.EXE"));
        Assert.False(AutoCollapsePolicy.Matches("EasiNote.exe", "chrome.exe"));
        Assert.False(AutoCollapsePolicy.Matches(null, "EasiNote.exe"));
        Assert.False(AutoCollapsePolicy.Matches("EasiNote.exe", null));
    }

    [Fact]
    public void 空名单不触发任何收起()
    {
        var p = new AutoCollapsePolicy();
        Assert.False(p.ShouldCollapse("EasiNote.exe", T0));
        Assert.Empty(p.ProcessNames);
    }

    [Fact]
    public void 名单去重并保留配置顺序()
    {
        var p = new AutoCollapsePolicy(["EasiNote.exe", "ClassIsland.exe", "easinote"]);
        Assert.Equal(["EasiNote.exe", "ClassIsland.exe"], p.ProcessNames);
        Assert.True(p.IsListed("EASINOTE.EXE"));
        Assert.False(p.IsListed("chrome.exe"));
    }

    [Fact]
    public void 去抖窗口可配置()
    {
        var p = new AutoCollapsePolicy(["EasiNote.exe"], debounceMs: 1000);
        Assert.Equal(1000, p.DebounceMs);
        Assert.True(p.ShouldCollapse("EasiNote.exe", T0));
        Assert.False(p.ShouldCollapse("EasiNote.exe", T0.AddMilliseconds(900)));
        Assert.True(p.ShouldCollapse("EasiNote.exe", T0.AddMilliseconds(1100)));
    }
}
