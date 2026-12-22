// 合成鼠标事件过滤测试（方案 §10.2）：笔落下后的一小段时间内丢弃鼠标事件。
using SmartSideBAR.Windows.Input;

namespace SmartSideBAR.Windows.Tests;

public sealed class SyntheticMouseFilterTests
{
    [Fact]
    public void 没有笔事件时鼠标事件照常通过()
    {
        var filter = new SyntheticMouseFilter();
        Assert.False(filter.ShouldSuppressMouse(0));
        Assert.False(filter.ShouldSuppressMouse(10_000));
    }

    [Fact]
    public void 笔落下后一百二十毫秒内压制鼠标()
    {
        var filter = new SyntheticMouseFilter();
        filter.NotePenEvent(1000);
        Assert.True(filter.ShouldSuppressMouse(1000));
        Assert.True(filter.ShouldSuppressMouse(1080));
        Assert.True(filter.ShouldSuppressMouse(1119));
    }

    [Fact]
    public void 超过压制窗口后放行()
    {
        var filter = new SyntheticMouseFilter();
        filter.NotePenEvent(1000);
        Assert.False(filter.ShouldSuppressMouse(1120));
        Assert.False(filter.ShouldSuppressMouse(2000));
    }

    [Fact]
    public void 时钟倒流时不压制()
    {
        var filter = new SyntheticMouseFilter();
        filter.NotePenEvent(1000);
        Assert.False(filter.ShouldSuppressMouse(900));
    }

    [Fact]
    public void 重置后不再压制()
    {
        var filter = new SyntheticMouseFilter();
        filter.NotePenEvent(1000);
        filter.Reset();
        Assert.False(filter.ShouldSuppressMouse(1001));
    }
}
