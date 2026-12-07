// 本轮跨项目迁移的 UI 层守卫：SVG 图标缓存 / 异常链展开。
// 图标缓存是进程级静态状态，其他用例也会 Load 图标；这里只断言「同键命中同一实例 /
// 明暗两键互不覆盖」，不再断言全局条数（并行执行时条数不可控）。
using Avalonia.Headless.XUnit;
using SmartSideBAR.Avalonia;
using SmartSideBAR.Avalonia.Ui;

namespace SmartSideBAR.Avalonia.Tests;

public class FlowLauncherMigrationTests
{
    [AvaloniaFact]
    public void 同一图标重复加载命中缓存()
    {
        var first = SvgIcons.Load("capture", white: true);
        var second = SvgIcons.Load("capture", white: true);
        Assert.Same(first, second);
    }

    [AvaloniaFact]
    public void 明暗两套图标分别缓存()
    {
        var dark = SvgIcons.Load("link", white: false);
        var light = SvgIcons.Load("link", white: true);
        Assert.NotNull(dark);
        Assert.NotNull(light);
        Assert.NotSame(dark, light);
    }

    [AvaloniaFact]
    public void 不存在的图标返回空而不抛异常()
    {
        Assert.Null(SvgIcons.Load("__no_such_icon__"));
    }

    [Fact]
    public void 异常链逐层展开()
    {
        var innermost = new InvalidOperationException("root cause");
        var middle = new ArgumentException("middle", innermost);
        var outer = new Exception("outer", middle);

        var chain = CrashLog.BuildExceptionChain(outer);

        Assert.Equal(3, chain.Count);
        Assert.Equal("outer", chain[0]["message"]);
        Assert.Equal("middle", chain[1]["message"]);
        Assert.Equal("root cause", chain[2]["message"]);
    }

    [Fact]
    public void 单层异常与空异常安全()
    {
        Assert.Single(CrashLog.BuildExceptionChain(new Exception("only")));
        Assert.Empty(CrashLog.BuildExceptionChain(null));
    }
}
