// 学科图形库 (方案 §8.1) —— 参数化图形几何生成。
// 纯计算: 不引用 Avalonia / Win32, 不做 IO, 不读系统时间; 全部尺寸来自入参, 可测。
namespace SmartSideBAR.Core.Ink.Shapes;

/// <summary>参数化学科图形的几何生成器。</summary>
public static class SubjectShapeFactory
{
    // ---- 观感常量 (与 Avalonia InkCanvas.Arrow 的既有公式对齐) ----
    public const double DefaultSize = 200;
    public const double DefaultSecondary = 100;
    public const double DefaultStrokeWidth = 3;

    public const double DashLength = 8;                     // 虚线: 段长
    public const double DashGap = 4;                        // 虚线: 间隙
    public const double DashPeriod = DashLength + DashGap;  // 12
    public const double DotLength = 2;                      // 点线: 段长
    public const double DotGap = 6;                         // 点线: 间隙
    public const double DotPeriod = DotLength + DotGap;     // 8
    public const double CircleDashLength = 10;              // 虚线圆: 段长
    public const double CircleDashGap = 6;                  // 虚线圆: 间隙
    public const double CircleDashPeriod = CircleDashLength + CircleDashGap;  // 16

    public const double ArrowBarbAngle = 0.45;              // 羽翼与主轴夹角 (rad)
    public const double ArrowBarbMin = 14;                  // 羽翼最小长度
    public const double ArrowBarbRatio = 3.5;               // 羽翼长度 = StrokeWidth * 3.5

    public const double SolidEllipseRatio = 0.28;           // 立体几何椭圆 高/宽
    public const double CuboidDepthRatio = 0.25;            // 长方体背面偏移比例
    public const double AxisTickRatio = 0.10;               // 刻度长度 = Size * 0.10

    /// <summary>
    /// 生成图形几何。kind 不支持 → ArgumentOutOfRangeException; Segments &lt; 2 → 同样抛异常。
    /// Secondary &lt;= 0 时用 Size 兜底 (不抛); Size &lt;= 0 时用 DefaultSize 兜底。
    /// </summary>
    public static SubjectShape Create(
        SubjectShapeKind kind, SubjectShapeParameters p, double strokeWidth = DefaultStrokeWidth)
    {
        if (p.Segments < 2)
        {
            throw new ArgumentOutOfRangeException(
                nameof(SubjectShapeParameters.Segments), p.Segments, "曲线采样段数至少为 2。");
        }

        var size = p.Size > 0 ? p.Size : DefaultSize;
        var secondary = p.Secondary > 0 ? p.Secondary : size;
        var width = strokeWidth > 0 ? strokeWidth : DefaultStrokeWidth;

        return kind switch
        {
            SubjectShapeKind.Line => BuildLine(p, size, width),
            SubjectShapeKind.DashedLine =>
                BuildDashed(SubjectShapeKind.DashedLine, p, size, width, DashLength, DashGap),
            SubjectShapeKind.DottedLine =>
                BuildDashed(SubjectShapeKind.DottedLine, p, size, width, DotLength, DotGap),
            SubjectShapeKind.Arrow => BuildArrow(p, size, width),
            SubjectShapeKind.ParallelLines => BuildParallelLines(p, size, width),
            SubjectShapeKind.AxisX or SubjectShapeKind.AxisY
                or SubjectShapeKind.CartesianPlane or SubjectShapeKind.SpaceAxes =>
                BuildAxes(kind, p, size, width),
            SubjectShapeKind.Parabola => BuildParabola(p, size, p.Segments, width),
            SubjectShapeKind.Hyperbola => BuildHyperbola(p, size, secondary, p.Segments, width),
            SubjectShapeKind.EllipseWithFocus => BuildEllipseWithFocus(p, size, secondary, p.Segments, width),
            SubjectShapeKind.Circle => BuildCircle(p, size, p.Segments, width),
            SubjectShapeKind.DashedCircle => BuildDashedCircle(p, size, p.Segments, width),
            SubjectShapeKind.Rectangle => BuildRectangle(p, size, secondary, width),
            SubjectShapeKind.Cuboid => BuildCuboid(p, size, secondary, width),
            SubjectShapeKind.Cylinder => BuildCylinder(p, size, secondary, p.Segments, width),
            SubjectShapeKind.Cone => BuildCone(p, size, secondary, p.Segments, width),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "不支持的学科图形。"),
        };
    }

    // ---- 线条类 ----

    private static SubjectShape BuildLine(SubjectShapeParameters p, double size, double width)
    {
        var (dx, dy) = Dir(p.AngleDeg);
        var start = new InkPoint(p.X, p.Y);
        var end = new InkPoint(p.X + size * dx, p.Y + size * dy);
        return new SubjectShape(SubjectShapeKind.Line, [start, end], null, width);
    }

    /// <summary>虚线/点线: 主轴保留完整几何, 分段笔画放 SubPaths。段数 = Size / (段长 + 间隙)。</summary>
    private static SubjectShape BuildDashed(
        SubjectShapeKind kind, SubjectShapeParameters p, double size, double width, double dash, double gap)
    {
        var (dx, dy) = Dir(p.AngleDeg);
        var start = new InkPoint(p.X, p.Y);
        var end = new InkPoint(p.X + size * dx, p.Y + size * dy);
        var period = dash + gap;
        var count = Math.Max(1, (int)(size / period));
        var strokes = new List<IReadOnlyList<InkPoint>>();
        for (var i = 0; i < count; i++)
        {
            var s = i * period;
            var e = Math.Min(s + dash, size);
            if (e <= s) continue;
            strokes.Add([
                new InkPoint(p.X + s * dx, p.Y + s * dy),
                new InkPoint(p.X + e * dx, p.Y + e * dy),
            ]);
        }
        return new SubjectShape(kind, [start, end], strokes, width);
    }

    /// <summary>箭头: 主轴 + 两支羽翼 (羽翼长 = max(14, StrokeWidth*3.5), 与主轴夹角 0.45 rad)。</summary>
    private static SubjectShape BuildArrow(SubjectShapeParameters p, double size, double width)
    {
        var (dx, dy) = Dir(p.AngleDeg);
        var start = new InkPoint(p.X, p.Y);
        var tip = new InkPoint(p.X + size * dx, p.Y + size * dy);
        var barb = Math.Max(ArrowBarbMin, width * ArrowBarbRatio);
        var ang = Math.Atan2(dy, dx);
        var b1 = new InkPoint(
            tip.X - barb * Math.Cos(ang - ArrowBarbAngle), tip.Y - barb * Math.Sin(ang - ArrowBarbAngle));
        var b2 = new InkPoint(
            tip.X - barb * Math.Cos(ang + ArrowBarbAngle), tip.Y - barb * Math.Sin(ang + ArrowBarbAngle));
        return new SubjectShape(SubjectShapeKind.Arrow, [start, tip], [[tip, b1], [tip, b2]], width);
    }

    /// <summary>平行线: 3 条等距平行线, 间距 Size/6, 整体中心在锚点, 每条长度 Size。</summary>
    private static SubjectShape BuildParallelLines(SubjectShapeParameters p, double size, double width)
    {
        var (dx, dy) = Dir(p.AngleDeg);
        var px = -dy;
        var py = dx;
        var gap = size / 6.0;
        var lines = new List<IReadOnlyList<InkPoint>>();
        for (var i = -1; i <= 1; i++)
        {
            var off = i * gap;
            var cx = p.X + px * off;
            var cy = p.Y + py * off;
            lines.Add([
                new InkPoint(cx - dx * size / 2, cy - dy * size / 2),
                new InkPoint(cx + dx * size / 2, cy + dy * size / 2),
            ]);
        }
        return new SubjectShape(SubjectShapeKind.ParallelLines, lines[1], [lines[0], lines[2]], width);
    }

    // ---- 坐标系类 ----

    /// <summary>
    /// 坐标轴: 主轴 + 箭头羽翼×2 + 刻度×2。AxisX 向右, AxisY 向上 (屏幕 y 向下 → 取负),
    /// CartesianPlane = X 轴 + Y 轴, SpaceAxes 再加一条 45° 斜轴 (Z 轴)。
    /// 笔画顺序: 全部主轴在前, 随后按轴追加羽翼与刻度。
    /// </summary>
    private static SubjectShape BuildAxes(SubjectShapeKind kind, SubjectShapeParameters p, double size, double width)
    {
        var origin = new InkPoint(p.X, p.Y);
        var dirs = new List<(double X, double Y)>();
        if (kind != SubjectShapeKind.AxisY) dirs.Add((1, 0));                    // X 轴
        if (kind != SubjectShapeKind.AxisX) dirs.Add((0, -1));                   // Y 轴 (正方向朝上)
        if (kind == SubjectShapeKind.SpaceAxes)
        {
            var r = Math.Sqrt(0.5);
            dirs.Add((r, -r));                                                   // Z 轴 (45° 斜轴)
        }

        var mains = new List<IReadOnlyList<InkPoint>>();
        var decor = new List<IReadOnlyList<InkPoint>>();
        foreach (var (dx, dy) in dirs)
        {
            var tip = new InkPoint(origin.X + dx * size, origin.Y + dy * size);
            mains.Add([origin, tip]);
            decor.AddRange(AxisBarbs(tip, dx, dy, width));
            decor.AddRange(AxisTicks(origin, dx, dy, size));
        }

        var strokes = mains.Concat(decor).ToList();
        return new SubjectShape(kind, strokes[0], strokes.Skip(1).ToList(), width);
    }

    /// <summary>轴端箭头羽翼×2 (与 InkCanvas.Arrow 同公式)。</summary>
    private static List<IReadOnlyList<InkPoint>> AxisBarbs(InkPoint tip, double dx, double dy, double width)
    {
        var ang = Math.Atan2(dy, dx);
        var barb = Math.Max(ArrowBarbMin, width * ArrowBarbRatio);
        return
        [
            [tip, new InkPoint(tip.X - barb * Math.Cos(ang - ArrowBarbAngle), tip.Y - barb * Math.Sin(ang - ArrowBarbAngle))],
            [tip, new InkPoint(tip.X - barb * Math.Cos(ang + ArrowBarbAngle), tip.Y - barb * Math.Sin(ang + ArrowBarbAngle))],
        ];
    }

    /// <summary>轴上刻度短线×2 (位于 1/3 与 2/3 处, 垂直于轴)。</summary>
    private static List<IReadOnlyList<InkPoint>> AxisTicks(InkPoint origin, double dx, double dy, double size)
    {
        var px = -dy;
        var py = dx;
        var half = size * AxisTickRatio / 2;
        var ticks = new List<IReadOnlyList<InkPoint>>();
        foreach (var f in new[] { 1.0 / 3.0, 2.0 / 3.0 })
        {
            var cx = origin.X + dx * size * f;
            var cy = origin.Y + dy * size * f;
            ticks.Add([
                new InkPoint(cx - px * half, cy - py * half),
                new InkPoint(cx + px * half, cy + py * half),
            ]);
        }
        return ticks;
    }

    // ---- 曲线类 ----

    /// <summary>抛物线: 顶点 (X,Y), y = x²/(4a) (a = ParamA), 开口向上 (屏幕 y 向下故取负), x ∈ ±Size/2。</summary>
    private static SubjectShape BuildParabola(
        SubjectShapeParameters p, double size, int segments, double width)
    {
        var a = p.ParamA > 0 ? p.ParamA : 1;
        var mid = segments / 2;
        var pts = new List<InkPoint>(segments + 1);
        for (var i = 0; i <= segments; i++)
        {
            var x = ParabolaX(i, segments, mid, size);
            pts.Add(new InkPoint(p.X + x, p.Y - (x * x) / (4 * a)));
        }
        return new SubjectShape(SubjectShapeKind.Parabola, pts, null, width);
    }

    /// <summary>抛物线采样横坐标: 顶点恒被采到 (i == mid), 两端取 ±Size/2。</summary>
    private static double ParabolaX(int i, int segments, int mid, double size)
    {
        if (i == mid) return 0;
        if (i < mid) return -size / 2 + (size / 2) * (i / (double)mid);
        return (size / 2) * ((i - mid) / (double)(segments - mid));
    }

    /// <summary>双曲线: 中心 (X,Y), 横向开口 x = ±a·cosh(t), y = b·sinh(t), |x| ≤ Size, 两支都画。</summary>
    private static SubjectShape BuildHyperbola(
        SubjectShapeParameters p, double size, double secondary, int segments, double width)
    {
        var a = Math.Min(p.ParamA > 0 ? p.ParamA : 1, size);
        var b = secondary;
        var tMax = Math.Acosh(size / a);
        var right = new List<InkPoint>(segments + 1);
        var left = new List<InkPoint>(segments + 1);
        for (var i = 0; i <= segments; i++)
        {
            var t = -tMax + 2 * tMax * (i / (double)segments);
            var cosh = Math.Cosh(t);
            var sinh = Math.Sinh(t);
            right.Add(new InkPoint(p.X + a * cosh, p.Y + b * sinh));
            left.Add(new InkPoint(p.X - a * cosh, p.Y + b * sinh));
        }
        return new SubjectShape(SubjectShapeKind.Hyperbola, right, [left], width);
    }

    /// <summary>带焦点椭圆: 半轴 a = Size/2, b = Secondary/2; 焦点在长轴 (a≥b) 或短轴 (a&lt;b) 上。</summary>
    private static SubjectShape BuildEllipseWithFocus(
        SubjectShapeParameters p, double size, double secondary, int segments, double width)
    {
        var a = size / 2;
        var b = secondary / 2;
        var pts = EllipsePoints(p.X, p.Y, a, b, segments);
        var marker = Math.Max(4, size * 0.03);
        double c;
        IReadOnlyList<InkPoint> f1;
        IReadOnlyList<InkPoint> f2;
        if (a >= b)
        {
            // 焦点在长轴 (x 轴) 上, 标记为垂直短刻线
            c = Math.Sqrt(Math.Max(0, a * a - b * b));
            var x1 = p.X + c;
            var x2 = p.X - c;
            f1 = [new(x1, p.Y - marker), new(x1, p.Y + marker)];
            f2 = [new(x2, p.Y - marker), new(x2, p.Y + marker)];
        }
        else
        {
            // 短轴更长时焦点改落在 y 轴上 (不抛异常)
            c = Math.Sqrt(Math.Max(0, b * b - a * a));
            var y1 = p.Y + c;
            var y2 = p.Y - c;
            f1 = [new(p.X - marker, y1), new(p.X + marker, y1)];
            f2 = [new(p.X - marker, y2), new(p.X + marker, y2)];
        }
        return new SubjectShape(SubjectShapeKind.EllipseWithFocus, pts, [f1, f2], width);
    }

    /// <summary>正圆: 半径 Size/2, 闭合采样 (首尾同点)。</summary>
    private static SubjectShape BuildCircle(SubjectShapeParameters p, double size, int segments, double width)
        => new(SubjectShapeKind.Circle, EllipsePoints(p.X, p.Y, size / 2, size / 2, segments), null, width);

    /// <summary>虚线圆: 与正圆同半径, 弧段按 段长 10 / 间隙 6 切分。</summary>
    private static SubjectShape BuildDashedCircle(
        SubjectShapeParameters p, double size, int segments, double width)
    {
        var r = size / 2;
        var pts = EllipsePoints(p.X, p.Y, r, r, segments);
        var count = Math.Max(1, (int)(2 * Math.PI * r / CircleDashPeriod));
        var span = Math.Min(CircleDashLength / r, 2 * Math.PI / count);
        var steps = Math.Max(2, segments / count);
        var strokes = new List<IReadOnlyList<InkPoint>>();
        for (var i = 0; i < count; i++)
        {
            var a0 = 2 * Math.PI * i / count;
            var dash = new List<InkPoint>(steps + 1);
            for (var k = 0; k <= steps; k++)
            {
                var t = a0 + span * (k / (double)steps);
                dash.Add(new InkPoint(p.X + r * Math.Cos(t), p.Y + r * Math.Sin(t)));
            }
            strokes.Add(dash);
        }
        return new SubjectShape(SubjectShapeKind.DashedCircle, pts, strokes, width);
    }

    /// <summary>椭圆闭合采样: 共 Segments+1 点 (首尾同点)。</summary>
    private static List<InkPoint> EllipsePoints(double cx, double cy, double a, double b, int segments)
    {
        var pts = new List<InkPoint>(segments + 1);
        for (var i = 0; i <= segments; i++)
        {
            var t = 2 * Math.PI * i / segments;
            pts.Add(new InkPoint(cx + a * Math.Cos(t), cy + b * Math.Sin(t)));
        }
        return pts;
    }

    // ---- 平面与立体几何 ----

    /// <summary>矩形: 宽 Size, 高 Secondary, (X,Y) 为左上角 (屏幕 y 向下)。</summary>
    private static SubjectShape BuildRectangle(
        SubjectShapeParameters p, double size, double secondary, double width)
        => new(SubjectShapeKind.Rectangle, RectPoints(p.X, p.Y, size, secondary), null, width);

    /// <summary>矩形闭合采样 (左上角锚点, 屏幕 y 向下): 5 点, 首尾重合。</summary>
    private static List<InkPoint> RectPoints(double x, double y, double w, double h) =>
    [
        new(x, y), new(x + w, y), new(x + w, y + h), new(x, y + h), new(x, y),
    ];

    /// <summary>长方体: 正面 + 偏移 (Size*0.25, -Secondary*0.25) 的背面 + 4 条连接棱。</summary>
    private static SubjectShape BuildCuboid(
        SubjectShapeParameters p, double size, double secondary, double width)
    {
        var front = RectPoints(p.X, p.Y, size, secondary);
        var dx = size * CuboidDepthRatio;
        var dy = -secondary * CuboidDepthRatio;
        var back = front.Select(q => new InkPoint(q.X + dx, q.Y + dy)).ToList();
        var subs = new List<IReadOnlyList<InkPoint>> { back };
        for (var i = 0; i < 4; i++)
        {
            subs.Add([front[i], back[i]]);
        }
        return new SubjectShape(SubjectShapeKind.Cuboid, front, subs, width);
    }

    /// <summary>圆柱: 上下椭圆 (宽 Size, 高 Size*0.28) + 两条竖直母线, 高 = Secondary。</summary>
    private static SubjectShape BuildCylinder(
        SubjectShapeParameters p, double size, double secondary, int segments, double width)
    {
        var rx = size / 2;
        var ry = size * SolidEllipseRatio / 2;
        var top = EllipsePoints(p.X, p.Y, rx, ry, segments);
        var bottom = EllipsePoints(p.X, p.Y + secondary, rx, ry, segments);
        IReadOnlyList<InkPoint> left = [new(p.X - rx, p.Y), new(p.X - rx, p.Y + secondary)];
        IReadOnlyList<InkPoint> right = [new(p.X + rx, p.Y), new(p.X + rx, p.Y + secondary)];
        return new SubjectShape(SubjectShapeKind.Cylinder, top, [bottom, left, right], width);
    }

    /// <summary>圆锥: 顶点 (X,Y) + 底椭圆 (宽 Size, 高 Size*0.28) + 两条母线, 高 = Secondary。</summary>
    private static SubjectShape BuildCone(
        SubjectShapeParameters p, double size, double secondary, int segments, double width)
    {
        var rx = size / 2;
        var ry = size * SolidEllipseRatio / 2;
        var baseEllipse = EllipsePoints(p.X, p.Y + secondary, rx, ry, segments);
        var apex = new InkPoint(p.X, p.Y);
        IReadOnlyList<InkPoint> left = [apex, new(p.X - rx, p.Y + secondary)];
        IReadOnlyList<InkPoint> right = [apex, new(p.X + rx, p.Y + secondary)];
        return new SubjectShape(SubjectShapeKind.Cone, baseEllipse, [left, right], width);
    }

    // ---- 工具 ----

    /// <summary>角度 (度) → 单位方向向量。</summary>
    private static (double X, double Y) Dir(double angleDeg)
    {
        var rad = angleDeg * Math.PI / 180.0;
        return (Math.Cos(rad), Math.Sin(rad));
    }
}
