// 聚光灯几何与焦点引导（方案 §6.1 / §6.3）测试。
using SmartSideBAR.Core.Overlay;

namespace SmartSideBAR.Core.Tests;

public sealed class SpotlightGeometryTests
{
    private const double ScreenW = 1920;
    private const double ScreenH = 1080;

    [Fact]
    public void 归一化_正向拖拽()
    {
        var r = SpotlightGeometry.Normalize(100, 200, 400, 500);
        Assert.Equal(100, r.X);
        Assert.Equal(200, r.Y);
        Assert.Equal(300, r.Width);
        Assert.Equal(300, r.Height);
        Assert.Equal(400, r.Right);
        Assert.Equal(500, r.Bottom);
        Assert.Equal(250, r.CenterX);
        Assert.Equal(350, r.CenterY);
        Assert.Equal(90000, r.Area);
        Assert.False(r.IsEmpty);
    }

    [Fact]
    public void 归一化_反向拖拽结果一致()
    {
        var forward = SpotlightGeometry.Normalize(100, 200, 400, 500);
        var backward = SpotlightGeometry.Normalize(400, 500, 100, 200);
        Assert.Equal(forward, backward);
    }

    [Fact]
    public void 归一化_零面积视为空区域()
    {
        var r = SpotlightGeometry.Normalize(50, 50, 50, 50);
        Assert.Equal(50, r.X);
        Assert.Equal(50, r.Y);
        Assert.Equal(0, r.Width);
        Assert.Equal(0, r.Height);
        Assert.True(r.IsEmpty);
        Assert.Equal(0, r.Area);
    }

    [Fact]
    public void 裁剪_越界收敛到屏幕内()
    {
        var r = SpotlightGeometry.ClampTo(new SpotlightRegion(10, 10, 2000, 2000), ScreenW, ScreenH);
        Assert.Equal(10, r.X);
        Assert.Equal(10, r.Y);
        Assert.Equal(ScreenW - 10, r.Width);
        Assert.Equal(ScreenH - 10, r.Height);
        Assert.Equal(ScreenW, r.Right);
        Assert.Equal(ScreenH, r.Bottom);
    }

    [Fact]
    public void 裁剪_完全在屏外折叠为空()
    {
        var r = SpotlightGeometry.ClampTo(new SpotlightRegion(3000, 3000, 100, 100), ScreenW, ScreenH);
        Assert.True(r.IsEmpty);
        Assert.Equal(0, r.Area);

        var left = SpotlightGeometry.ClampTo(new SpotlightRegion(-500, -500, 100, 100), ScreenW, ScreenH);
        Assert.True(left.IsEmpty);
    }

    [Fact]
    public void 裁剪_屏幕尺寸非法原样返回()
    {
        var src = new SpotlightRegion(10, 20, 300, 400);
        Assert.Equal(src, SpotlightGeometry.ClampTo(src, 0, ScreenH));
        Assert.Equal(src, SpotlightGeometry.ClampTo(src, ScreenW, -1));
    }

    [Fact]
    public void 遮罩带_孔在屏内返回四条且与孔不重叠()
    {
        var hole = new SpotlightRegion(600, 400, 200, 100);
        var bands = SpotlightGeometry.DimBands(hole, ScreenW, ScreenH);

        Assert.Equal(4, bands.Count);
        foreach (var band in bands)
        {
            Assert.True(band.Width > 0 && band.Height > 0);
            Assert.Equal(0, IntersectionArea(band, hole), 1e-9);
        }
    }

    [Fact]
    public void 遮罩带_面积之和等于屏幕减孔()
    {
        var hole = new SpotlightRegion(600, 400, 200, 100);
        var bands = SpotlightGeometry.DimBands(hole, ScreenW, ScreenH);

        var sum = bands.Sum(b => b.Area);
        var expected = ScreenW * ScreenH - hole.Area;
        Assert.Equal(expected, sum, 1e-6);
    }

    [Fact]
    public void 遮罩带_孔覆盖全屏返回空()
    {
        var bands = SpotlightGeometry.DimBands(new SpotlightRegion(0, 0, ScreenW, ScreenH), ScreenW, ScreenH);
        Assert.Empty(bands);
    }

    [Fact]
    public void 遮罩带_空孔返回整屏一条()
    {
        var bands = SpotlightGeometry.DimBands(new SpotlightRegion(100, 100, 0, 0), ScreenW, ScreenH);
        Assert.Single(bands);
        Assert.Equal(new SpotlightRegion(0, 0, ScreenW, ScreenH), bands[0]);
    }

    [Fact]
    public void 遮罩带_越界孔返回整屏一条()
    {
        var bands = SpotlightGeometry.DimBands(new SpotlightRegion(5000, 5000, 100, 100), ScreenW, ScreenH);
        Assert.Single(bands);
        Assert.Equal(new SpotlightRegion(0, 0, ScreenW, ScreenH), bands[0]);
    }

    [Fact]
    public void 放大系数_倍率为二()
    {
        var scale = SpotlightGeometry.MagnifyScale(2, 800, 600, 400, 300);
        Assert.Equal(2, scale, 1e-9);
    }

    [Fact]
    public void 放大系数_视口大于源返回一()
    {
        var scale = SpotlightGeometry.MagnifyScale(2, 800, 600, 1600, 1200);
        Assert.Equal(1, scale, 1e-9);
    }

    [Fact]
    public void 放大系数_非法输入返回一()
    {
        Assert.Equal(1, SpotlightGeometry.MagnifyScale(2, 0, 600, 400, 300));
        Assert.Equal(1, SpotlightGeometry.MagnifyScale(2, 800, 600, 0, 300));
        Assert.Equal(1, SpotlightGeometry.MagnifyScale(2, -1, -1, 400, 300));
    }

    [Fact]
    public void 分批窗口_按批推进()
    {
        Assert.Equal(new[] { 0, 1 }, SpotlightGeometry.BatchWindow(10, 0, 3, 2));
        Assert.Equal(new[] { 2, 3 }, SpotlightGeometry.BatchWindow(10, 2, 3, 2));
        Assert.Equal(new[] { 4, 5 }, SpotlightGeometry.BatchWindow(10, 4, 3, 2));
    }

    [Fact]
    public void 分批窗口_批大小非正视为一()
    {
        Assert.Equal(new[] { 2 }, SpotlightGeometry.BatchWindow(5, 2, 3, 0));
        Assert.Equal(new[] { 2 }, SpotlightGeometry.BatchWindow(5, 2, 3, -3));
    }

    [Fact]
    public void 分批窗口_受最大数量截断()
    {
        Assert.Equal(new[] { 0 }, SpotlightGeometry.BatchWindow(10, 0, 1, 5));
        Assert.Equal(new[] { 0, 1 }, SpotlightGeometry.BatchWindow(10, 0, 2, 5));
    }

    [Fact]
    public void 分批窗口_越界索引剔除()
    {
        Assert.Equal(new[] { 2 }, SpotlightGeometry.BatchWindow(3, 2, 5, 2));
        Assert.Empty(SpotlightGeometry.BatchWindow(3, 3, 5, 2));
        Assert.Empty(SpotlightGeometry.BatchWindow(0, 0, 5, 2));
        Assert.Empty(SpotlightGeometry.BatchWindow(10, 0, 0, 2));
        Assert.Empty(SpotlightGeometry.BatchWindow(10, -1, 5, 2));
    }

    [Fact]
    public void 焦点引导_默认八百毫秒()
    {
        var target = new SpotlightRegion(100, 100, 200, 100);
        var plan = FocusGuidePlanFactory.Create(target, reduceMotion: false);
        Assert.Equal(TimeSpan.FromMilliseconds(800), plan.Duration);
        Assert.True(plan.Animate);
        Assert.Equal(target, plan.Region);
    }

    [Fact]
    public void 焦点引导_减少动效直接显示()
    {
        var target = new SpotlightRegion(100, 100, 200, 100);
        var plan = FocusGuidePlanFactory.Create(target, reduceMotion: true);
        Assert.False(plan.Animate);
        Assert.Equal(TimeSpan.Zero, plan.Duration);
        Assert.Equal(target, plan.Region);
    }

    [Fact]
    public void 焦点引导_内边距生效()
    {
        var target = new SpotlightRegion(100, 100, 200, 100);
        var plan = FocusGuidePlanFactory.Create(target, 10, reduceMotion: false);
        Assert.Equal(new SpotlightRegion(90, 90, 220, 120), plan.Region);
        Assert.Equal(TimeSpan.FromMilliseconds(800), plan.Duration);
        Assert.True(plan.Animate);
    }

    [Fact]
    public void 焦点引导_负内边距按零处理()
    {
        var target = new SpotlightRegion(100, 100, 200, 100);
        var plan = FocusGuidePlanFactory.Create(target, -50, reduceMotion: false);
        Assert.Equal(target, plan.Region);
    }

    [Fact]
    public void 焦点引导_自定义时长生效()
    {
        var target = new SpotlightRegion(0, 0, 10, 10);
        var plan = FocusGuidePlanFactory.Create(target, reduceMotion: false, TimeSpan.FromMilliseconds(250));
        Assert.Equal(TimeSpan.FromMilliseconds(250), plan.Duration);
        Assert.True(plan.Animate);
    }

    private static double IntersectionArea(SpotlightRegion a, SpotlightRegion b)
    {
        var w = Math.Min(a.Right, b.Right) - Math.Max(a.X, b.X);
        var h = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Y, b.Y);
        if (w <= 0 || h <= 0) return 0;
        return w * h;
    }
}
