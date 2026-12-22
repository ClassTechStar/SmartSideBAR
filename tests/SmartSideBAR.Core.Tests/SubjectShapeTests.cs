// 学科图形库 (方案 §8.1) 几何测试: 纯计算, 不写文件, 不依赖 Avalonia。
using SmartSideBAR.Core.Ink;
using SmartSideBAR.Core.Ink.Shapes;

namespace SmartSideBAR.Core.Tests;

public sealed class SubjectShapeTests
{
    private const double Tol = 1e-6;
    private const double Loose = 1e-3;

    private static SubjectShape Create(
        SubjectShapeKind kind, double x = 100, double y = 200, double size = 200, double secondary = 100,
        double angle = 0, double paramA = 1, int segments = 64)
        => SubjectShapeFactory.Create(kind, new SubjectShapeParameters(x, y, size, secondary, angle, paramA, segments));

    private static double Dist(InkPoint a, InkPoint b)
        => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    private static InkPoint Mid(IReadOnlyList<InkPoint> line)
        => new((line[0].X + line[^1].X) / 2, (line[0].Y + line[^1].Y) / 2);

    private static double Deepness(SubjectShape s)
        => s.Points.Max(p => p.Y) - s.Points.Min(p => p.Y);

    // ---- 线条类 ----
    [Fact]
    public void 直线_两点且长度等于主尺度_旋转90度终点向下()
    {
        var s = Create(SubjectShapeKind.Line);
        Assert.Equal(SubjectShapeKind.Line, s.Kind);
        Assert.Equal(2, s.Points.Count);
        Assert.Equal(100, s.Points[0].X, Tol);
        Assert.Equal(200, s.Points[0].Y, Tol);
        Assert.Equal(200, Dist(s.Points[0], s.Points[1]), Loose);

        var turned = Create(SubjectShapeKind.Line, angle: 90);
        Assert.Equal(200, turned.Points[1].Y - turned.Points[0].Y, 1e-6);
        Assert.Equal(0, turned.Points[1].X - turned.Points[0].X, 1e-6);
    }

    [Fact]
    public void 虚线_按尺寸分段_段长8间隙4()
    {
        var s = Create(SubjectShapeKind.DashedLine);
        Assert.NotNull(s.SubPaths);
        Assert.Equal(16, s.SubPaths.Count);   // 200 / (8 + 4)
        foreach (var dash in s.SubPaths)
        {
            Assert.Equal(2, dash.Count);
            Assert.Equal(8, Dist(dash[0], dash[1]), Loose);
        }
        Assert.Equal(4, Dist(s.SubPaths[0][1], s.SubPaths[1][0]), Loose);
    }

    [Fact]
    public void 点线_段长2间隙6()
    {
        var s = Create(SubjectShapeKind.DottedLine);
        Assert.NotNull(s.SubPaths);
        Assert.Equal(25, s.SubPaths.Count);   // 200 / (2 + 6)
        foreach (var dot in s.SubPaths)
        {
            Assert.Equal(2, dot.Count);
            Assert.Equal(2, Dist(dot[0], dot[1]), Loose);
        }
        Assert.Equal(6, Dist(s.SubPaths[0][1], s.SubPaths[1][0]), Loose);
    }

    [Fact]
    public void 箭头_两支羽翼_夹角0点45弧度_长度取线宽与最小值之大()
    {
        var s = Create(SubjectShapeKind.Arrow);
        Assert.NotNull(s.SubPaths);
        Assert.Equal(2, s.SubPaths.Count);
        var tip = s.Points[1];
        var back = s.Points[0];
        foreach (var barb in s.SubPaths)
        {
            Assert.Equal(tip.X, barb[0].X, Tol);
            Assert.Equal(tip.Y, barb[0].Y, Tol);
            Assert.Equal(14, Dist(barb[0], barb[1]), Loose);   // max(14, 3 * 3.5)
            var v = new InkPoint(barb[1].X - tip.X, barb[1].Y - tip.Y);
            var w = new InkPoint(back.X - tip.X, back.Y - tip.Y);
            var cos = (v.X * w.X + v.Y * w.Y) / (Dist(new InkPoint(0, 0), v) * Dist(new InkPoint(0, 0), w));
            Assert.Equal(Math.Cos(0.45), cos, 1e-9);
        }

        // 线宽放大到 6 时羽翼长 21
        var wide = SubjectShapeFactory.Create(SubjectShapeKind.Arrow, new SubjectShapeParameters(0, 0), 6);
        Assert.NotNull(wide.SubPaths);
        Assert.Equal(21, Dist(wide.SubPaths[0][0], wide.SubPaths[0][1]), Loose);
    }

    [Fact]
    public void 平行线_三条等距_间距为主尺度六分之一()
    {
        var s = Create(SubjectShapeKind.ParallelLines);
        Assert.NotNull(s.SubPaths);
        var lines = new List<IReadOnlyList<InkPoint>> { s.Points };
        lines.AddRange(s.SubPaths);
        Assert.Equal(3, lines.Count);
        foreach (var line in lines)
        {
            Assert.Equal(200, Dist(line[0], line[1]), Loose);
        }
        var m0 = Mid(lines[0]);
        var m1 = Mid(lines[1]);
        var m2 = Mid(lines[2]);
        Assert.Equal(200.0 / 6, Dist(m0, m1), Loose);   // 中线到两条侧线各一个间距
        Assert.Equal(200.0 / 6, Dist(m0, m2), Loose);
        Assert.Equal(2 * (200.0 / 6), Dist(m1, m2), Loose);
    }

    // ---- 坐标系类 ----
    [Fact]
    public void X轴_主轴加两羽翼两刻度()
    {
        var s = Create(SubjectShapeKind.AxisX);
        Assert.Equal(2, s.Points.Count);
        Assert.Equal(200, Dist(s.Points[0], s.Points[1]), Loose);
        Assert.NotNull(s.SubPaths);
        Assert.Equal(4, s.SubPaths.Count);   // 羽翼×2 + 刻度×2
        var tip = s.Points[1];
        Assert.Equal(tip.X, s.SubPaths[0][0].X, Tol);
        Assert.Equal(tip.Y, s.SubPaths[0][0].Y, Tol);
        foreach (var tick in s.SubPaths.Skip(2))
        {
            Assert.Equal(2, tick.Count);
            Assert.Equal(20, Dist(tick[0], tick[1]), Loose);   // Size * 0.1
            Assert.Equal(tick[0].X, tick[1].X, Loose);         // 垂直于横轴
        }
    }

    [Fact]
    public void Y轴_方向向上()
    {
        var s = Create(SubjectShapeKind.AxisY);
        Assert.Equal(2, s.Points.Count);
        Assert.Equal(-200, s.Points[1].Y - s.Points[0].Y, Loose);
        Assert.Equal(0, s.Points[1].X - s.Points[0].X, Tol);
    }

    [Fact]
    public void 平面直角坐标系_组合两轴且原点在锚点()
    {
        var s = Create(SubjectShapeKind.CartesianPlane);
        Assert.NotNull(s.SubPaths);
        Assert.Equal(9, s.SubPaths.Count);   // Y 轴主轴 + (羽翼2 + 刻度2) × 2
        var yAxis = s.SubPaths[0];
        Assert.Equal(100, yAxis[0].X, Tol);
        Assert.Equal(200, yAxis[0].Y, Tol);
        Assert.Equal(200, Dist(yAxis[0], yAxis[1]), Loose);
        Assert.Equal(100, s.Points[0].X, Tol);
        Assert.Equal(200, s.Points[0].Y, Tol);
    }

    [Fact]
    public void 空间直角坐标系_额外一条45度斜轴()
    {
        var s = Create(SubjectShapeKind.SpaceAxes);
        Assert.NotNull(s.SubPaths);
        Assert.Equal(14, s.SubPaths.Count);   // 三轴各 5 笔 (主轴+羽翼2+刻度2), 去掉主轴
        var zAxis = s.SubPaths[1];
        var dx = zAxis[1].X - zAxis[0].X;
        var dy = zAxis[1].Y - zAxis[0].Y;
        Assert.Equal(-dy, dx, Loose);         // 45°
        Assert.Equal(200, Dist(zAxis[0], zAxis[1]), Loose);
    }

    // ---- 曲线类 ----
    [Fact]
    public void 抛物线_顶点在锚点_开口向上_采样含端点()
    {
        var s = Create(SubjectShapeKind.Parabola, paramA: 25);
        Assert.Equal(65, s.Points.Count);    // Segments + 1
        Assert.Equal(0, s.Points[0].X, Loose);        // X - Size/2
        Assert.Equal(200, s.Points[64].X, Loose);      // X + Size/2
        Assert.Contains(s.Points, p => Math.Abs(p.X - 100) < Tol && Math.Abs(p.Y - 200) < Tol);
        Assert.All(s.Points, p => Assert.True(p.Y <= 200 + Tol, "开口向上: y 不得大于顶点"));
        var vertex = s.Points.Single(p => Math.Abs(p.Y - 200) < Tol);
        Assert.Equal(100, vertex.X, Tol);

        // 开口深度随 a 变化: a 越大越浅
        var shallow = Create(SubjectShapeKind.Parabola, paramA: 100);
        var deep = Create(SubjectShapeKind.Parabola, paramA: 25);
        Assert.True(Deepness(shallow) < Deepness(deep));
    }

    [Fact]
    public void 双曲线_两支关于中心对称()
    {
        var s = Create(SubjectShapeKind.Hyperbola, paramA: 60);
        Assert.Equal(65, s.Points.Count);
        Assert.NotNull(s.SubPaths);
        Assert.Single(s.SubPaths);
        var left = s.SubPaths[0];
        Assert.Equal(65, left.Count);
        foreach (var p in s.Points)
        {
            var mirrored = new InkPoint(200 - p.X, 400 - p.Y);
            Assert.Contains(left, q => Dist(q, mirrored) < 1e-6);
            Assert.True(Math.Abs(p.X - 100) <= 200 + Tol, "|x| ≤ Size");
        }
    }

    [Fact]
    public void 椭圆焦点_长轴时焦点对称且距离为2c()
    {
        var s = Create(SubjectShapeKind.EllipseWithFocus, size: 200, secondary: 120);
        Assert.NotNull(s.SubPaths);
        Assert.Equal(2, s.SubPaths.Count);
        var f1 = Mid(s.SubPaths[0]);
        var f2 = Mid(s.SubPaths[1]);
        var c = Math.Sqrt(100.0 * 100 - 60.0 * 60);
        Assert.Equal(100 + c, f1.X, Loose);
        Assert.Equal(200, f1.Y, Loose);
        Assert.Equal(100 - c, f2.X, Loose);
        Assert.Equal(2 * c, Dist(f1, f2), Loose);
        Assert.Equal(c, Dist(f1, new InkPoint(100, 200)), Loose);
    }

    [Fact]
    public void 椭圆焦点_短轴更长时改落短轴且不抛异常()
    {
        var s = Create(SubjectShapeKind.EllipseWithFocus, size: 100, secondary: 200);
        Assert.NotNull(s.SubPaths);
        var f1 = Mid(s.SubPaths[0]);
        var f2 = Mid(s.SubPaths[1]);
        var c = Math.Sqrt(100.0 * 100 - 50.0 * 50);
        Assert.Equal(100, f1.X, Loose);
        Assert.Equal(200 + c, f1.Y, Loose);
        Assert.Equal(200 - c, f2.Y, Loose);
    }

    [Fact]
    public void 正圆_半径为主尺度一半且闭合()
    {
        var s = Create(SubjectShapeKind.Circle);
        Assert.Equal(65, s.Points.Count);
        foreach (var p in s.Points)
        {
            Assert.Equal(100, Dist(new InkPoint(100, 200), p), Loose);
        }
        Assert.Equal(s.Points[0].X, s.Points[64].X, Tol);
        Assert.Equal(s.Points[0].Y, s.Points[64].Y, Tol);
    }

    [Fact]
    public void 虚线圆_弧段按段长10间隙6切分()
    {
        var s = Create(SubjectShapeKind.DashedCircle);
        Assert.NotNull(s.SubPaths);
        Assert.Equal((int)(2 * Math.PI * 100 / 16), s.SubPaths.Count);
        foreach (var dash in s.SubPaths)
        {
            var len = dash.Zip(dash.Skip(1), (a, b) => Dist(a, b)).Sum();
            Assert.Equal(10, len, 0.5);
        }
    }

    // ---- 平面与立体几何 ----
    [Fact]
    public void 矩形_宽高正确且锚点为左上角()
    {
        var s = Create(SubjectShapeKind.Rectangle, size: 200, secondary: 120);
        Assert.Equal(5, s.Points.Count);
        Assert.Equal(100, s.Points[0].X, Tol);
        Assert.Equal(200, s.Points[0].Y, Tol);
        Assert.Equal(200, s.Points[1].X - s.Points[0].X, Tol);
        Assert.Equal(120, s.Points[3].Y - s.Points[0].Y, Tol);
    }

    [Fact]
    public void 长方体_正面背面加四条棱()
    {
        var s = Create(SubjectShapeKind.Cuboid, size: 200, secondary: 120);
        Assert.NotNull(s.SubPaths);
        Assert.Equal(5, s.SubPaths.Count);   // 背面 + 棱×4
        var back = s.SubPaths[0];
        Assert.Equal(5, back.Count);
        Assert.Equal(100 + 50, back[0].X, Loose);       // Size * 0.25
        Assert.Equal(200 - 30, back[0].Y, Loose);       // -Secondary * 0.25
        var edgeLen = Math.Sqrt(50.0 * 50 + 30.0 * 30);
        foreach (var edge in s.SubPaths.Skip(1))
        {
            Assert.Equal(2, edge.Count);
            Assert.Equal(edgeLen, Dist(edge[0], edge[1]), Loose);
        }
    }

    [Fact]
    public void 圆柱_上下椭圆加两条竖直母线()
    {
        var s = Create(SubjectShapeKind.Cylinder, size: 200, secondary: 100);
        Assert.NotNull(s.SubPaths);
        Assert.Equal(3, s.SubPaths.Count);   // 底椭圆 + 母线×2
        var bottom = s.SubPaths[0];
        Assert.Equal(65, bottom.Count);
        Assert.Equal(200 + 100 - 28, bottom.Min(p => p.Y), Loose);   // 中心下移 Secondary
        Assert.Equal(200 + 100 + 28, bottom.Max(p => p.Y), Loose);   // 椭圆高 Size * 0.28
        foreach (var gen in s.SubPaths.Skip(1))
        {
            Assert.Equal(2, gen.Count);
            Assert.Equal(gen[0].X, gen[1].X, Tol);     // 竖直
            Assert.Equal(100, Dist(gen[0], gen[1]), Loose);
        }
    }

    [Fact]
    public void 圆锥_顶点在锚点_底椭圆高度为主尺度的百分之二十八()
    {
        var s = Create(SubjectShapeKind.Cone, size: 200, secondary: 100);
        Assert.Equal(65, s.Points.Count);
        Assert.Equal(200 + 100 - 28, s.Points.Min(p => p.Y), Loose);
        Assert.Equal(200 + 100 + 28, s.Points.Max(p => p.Y), Loose);
        Assert.NotNull(s.SubPaths);
        Assert.Equal(2, s.SubPaths.Count);
        foreach (var gen in s.SubPaths)
        {
            Assert.Equal(100, gen[0].X, Tol);          // 起点 = 顶点
            Assert.Equal(200, gen[0].Y, Tol);
            Assert.Equal(2, gen.Count);
        }
    }

    // ---- 参数校验 ----
    [Fact]
    public void 采样段数不足与不支持的图形都抛异常()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(SubjectShapeKind.Circle, segments: 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(SubjectShapeKind.Circle, segments: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(SubjectShapeKind.Parabola, segments: -1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SubjectShapeFactory.Create((SubjectShapeKind)999, new SubjectShapeParameters(0, 0)));
    }

    [Fact]
    public void 次尺度非法时用主尺度兜底且不抛异常()
    {
        var s = Create(SubjectShapeKind.Rectangle, size: 200, secondary: 0);
        Assert.Equal(200, s.Points[3].Y - s.Points[0].Y, Tol);
        var negative = Create(SubjectShapeKind.Rectangle, size: 200, secondary: -50);
        Assert.Equal(200, negative.Points[3].Y - negative.Points[0].Y, Tol);
    }

    // ---- 目录 ----
    [Theory]
    [InlineData("parabola", SubjectShapeKind.Parabola)]
    [InlineData("PARABOLA", SubjectShapeKind.Parabola)]
    [InlineData("抛物线", SubjectShapeKind.Parabola)]
    [InlineData("虚线", SubjectShapeKind.DashedLine)]
    [InlineData("dashedline", SubjectShapeKind.DashedLine)]
    [InlineData("虚线圆", SubjectShapeKind.DashedCircle)]
    [InlineData("圆柱", SubjectShapeKind.Cylinder)]
    [InlineData("空间直角坐标系", SubjectShapeKind.SpaceAxes)]
    [InlineData("椭圆", SubjectShapeKind.EllipseWithFocus)]
    public void 目录_中英文名都能命中(string name, SubjectShapeKind expected)
    {
        Assert.True(SubjectShapeCatalog.TryGet(name, out var kind));
        Assert.Equal(expected, kind);
    }

    [Theory]
    [InlineData("不存在的图形")]
    [InlineData("")]
    [InlineData("   ")]
    public void 目录_未知名返回false(string name)
    {
        Assert.False(SubjectShapeCatalog.TryGet(name, out _));
    }

    [Fact]
    public void 目录_全部种类去重且分类与默认参数齐备()
    {
        Assert.Equal(18, SubjectShapeCatalog.All.Count);
        Assert.Equal(18, SubjectShapeCatalog.All.Distinct().Count());
        foreach (var kind in SubjectShapeCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(SubjectShapeCatalog.CategoryOf(kind)));
            Assert.False(string.IsNullOrWhiteSpace(SubjectShapeCatalog.DisplayName(kind)));
            var p = SubjectShapeCatalog.DefaultParameters(kind);
            Assert.True(p.Size > 0);
            Assert.True(p.Secondary > 0);
            var shape = SubjectShapeFactory.Create(kind, p);
            Assert.Equal(kind, shape.Kind);
            Assert.NotEmpty(shape.Points);
        }

        // 默认抛物线的开口深度约为主尺度一半 (a = Size / 8)
        var dp = SubjectShapeCatalog.DefaultParameters(SubjectShapeKind.Parabola);
        Assert.Equal(100, Deepness(SubjectShapeFactory.Create(SubjectShapeKind.Parabola, dp)), Loose);

    }
}
