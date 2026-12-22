// 学科图形库 (方案 §8.1) —— 参数化数理图形的类型定义。
// 分层约束: 纯逻辑, 不引用 Avalonia / Win32, 不做 IO, 不读系统时间。
// 能力对齐 ICC / InkCanvasForClass: 直线/虚线/点线/箭头/平行线 +
// 坐标轴/抛物线/双曲线/带焦点椭圆/正圆/虚线圆/圆柱/圆锥/长方体/平面与空间直角坐标系。
namespace SmartSideBAR.Core.Ink.Shapes;

/// <summary>
/// 学科图形种类。
/// 线条类: Line/DashedLine/DottedLine/Arrow/ParallelLines;
/// 坐标系类: AxisX/AxisY/CartesianPlane/SpaceAxes;
/// 曲线类: Parabola/Hyperbola/EllipseWithFocus/Circle/DashedCircle;
/// 平面与立体几何: Rectangle/Cuboid/Cylinder/Cone。
/// </summary>
public enum SubjectShapeKind
{
    Line, DashedLine, DottedLine, Arrow, ParallelLines,
    AxisX, AxisY, CartesianPlane, SpaceAxes,
    Parabola, Hyperbola, EllipseWithFocus,
    Circle, DashedCircle,
    Rectangle, Cuboid, Cylinder, Cone,
}

/// <summary>
/// 图形参数。
/// X/Y: 锚点 (起点/顶点/中心/原点, 语义随图形种类而定);
/// Size: 主尺度 (长度/直径/宽); Secondary: 次尺度 (高 / 半轴 b / 立体几何高度);
/// AngleDeg: 旋转角 (度, 仅线条类生效); ParamA: 形状参数 (抛物线 a / 双曲线 a);
/// Segments: 曲线采样段数 (曲线点数 = Segments + 1)。
/// </summary>
public sealed record SubjectShapeParameters(
    double X,
    double Y,
    double Size = 200,
    double Secondary = 100,
    double AngleDeg = 0,
    double ParamA = 1,
    int Segments = 64);

/// <summary>
/// 图形几何结果。Points = 主轮廓 (第一笔); SubPaths = 其余辅助笔画
/// (虚线分段 / 坐标轴刻度 / 长方体棱线 / 圆柱母线 / 椭圆焦点标记)。
/// </summary>
public sealed record SubjectShape(
    SubjectShapeKind Kind,
    IReadOnlyList<InkPoint> Points,
    IReadOnlyList<IReadOnlyList<InkPoint>>? SubPaths = null,
    double StrokeWidth = 3);
