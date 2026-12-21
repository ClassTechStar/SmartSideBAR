// smartsidebar:// 协议白名单测试（方案 §12.5 / §14）。
using SmartSideBAR.Core.Actions;

namespace SmartSideBAR.Core.Tests;

public sealed class SmartSidebarUriPolicyTests
{
    [Theory]
    [InlineData("smartsidebar://toggle")]
    [InlineData("smartsidebar://timer")]
    [InlineData("smartsidebar://annotate")]
    [InlineData("smartsidebar://collapse")]
    public void 白名单动作通过(string url)
    {
        var check = SmartSidebarUriPolicy.Validate(url);
        Assert.True(check.Ok, check.Message);
    }

    [Theory]
    [InlineData("smartsidebar://exec")]
    [InlineData("smartsidebar://shell")]
    [InlineData("smartsidebar://")]
    public void 非白名单动作被拒(string url)
    {
        var check = SmartSidebarUriPolicy.Validate(url);
        Assert.False(check.Ok);
        Assert.Equal("uri.action", check.Code);
    }

    [Theory]
    [InlineData("https://example.com")]
    [InlineData("file:///c:/windows")]
    [InlineData("javascript:alert(1)")]
    public void 非本协议被拒(string url)
    {
        var check = SmartSidebarUriPolicy.Validate(url);
        Assert.False(check.Ok);
    }

    [Fact]
    public void 未知参数被拒()
    {
        var check = SmartSidebarUriPolicy.Validate("smartsidebar://timer?evil=1");
        Assert.False(check.Ok);
        Assert.Equal("uri.param", check.Code);
    }

    [Fact]
    public void 白名单参数通过()
    {
        var check = SmartSidebarUriPolicy.Validate("smartsidebar://timer?target=board");
        Assert.True(check.Ok, check.Message);
    }

    [Fact]
    public void 空链接被拒()
    {
        var check = SmartSidebarUriPolicy.Validate(null);
        Assert.False(check.Ok);
        Assert.Equal("uri.empty", check.Code);
    }

    [Fact]
    public void 动作名归一化()
    {
        Assert.True(SmartSidebarUriPolicy.IsAllowedAction("TOGGLE"));
        Assert.True(SmartSidebarUriPolicy.IsAllowedAction(" toggle "));
        Assert.False(SmartSidebarUriPolicy.IsAllowedAction(""));
        Assert.False(SmartSidebarUriPolicy.IsAllowedAction(null));
        Assert.False(SmartSidebarUriPolicy.IsAllowedAction(new string('a', 40)));
    }
}
