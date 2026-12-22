// 学科图形目录 (方案 §8.1) —— 图形种类索引 (中英文名)、分类与默认参数。
// 纯逻辑: 不引用 Avalonia / Win32, 不做 IO。
namespace SmartSideBAR.Core.Ink.Shapes;

/// <summary>学科图形目录: 名称查找 / 分类 / 默认参数。</summary>
public static class SubjectShapeCatalog
{
    /// <summary>全部支持的图形种类 (顺序 = 工具栏建议顺序)。</summary>
    public static IReadOnlyList<SubjectShapeKind> All { get; } =
    [
        SubjectShapeKind.Line, SubjectShapeKind.DashedLine, SubjectShapeKind.DottedLine,
        SubjectShapeKind.Arrow, SubjectShapeKind.ParallelLines,
        SubjectShapeKind.AxisX, SubjectShapeKind.AxisY,
        SubjectShapeKind.CartesianPlane, SubjectShapeKind.SpaceAxes,
        SubjectShapeKind.Parabola, SubjectShapeKind.Hyperbola, SubjectShapeKind.EllipseWithFocus,
        SubjectShapeKind.Circle, SubjectShapeKind.DashedCircle,
        SubjectShapeKind.Rectangle, SubjectShapeKind.Cuboid, SubjectShapeKind.Cylinder, SubjectShapeKind.Cone,
    ];

    private static readonly Dictionary<string, SubjectShapeKind> Index = BuildIndex();

    /// <summary>
    /// 按名称查找图形种类。大小写不敏感, 接受英文名 ("parabola" / "dashedline") 与
    /// 中文名 ("抛物线" / "虚线")。未命中返回 false。
    /// </summary>
    public static bool TryGet(string? name, out SubjectShapeKind kind)
    {
        kind = default;
        if (string.IsNullOrWhiteSpace(name)) return false;
        return Index.TryGetValue(name.Trim(), out kind);
    }

    /// <summary>图形分类: 线条 / 坐标系 / 数理 / 平面几何 / 立体几何。</summary>
    public static string CategoryOf(SubjectShapeKind kind) => kind switch
    {
        SubjectShapeKind.Line or SubjectShapeKind.DashedLine or SubjectShapeKind.DottedLine
            or SubjectShapeKind.Arrow or SubjectShapeKind.ParallelLines => "线条",
        SubjectShapeKind.AxisX or SubjectShapeKind.AxisY
            or SubjectShapeKind.CartesianPlane or SubjectShapeKind.SpaceAxes => "坐标系",
        SubjectShapeKind.Parabola or SubjectShapeKind.Hyperbola or SubjectShapeKind.EllipseWithFocus
            or SubjectShapeKind.Circle or SubjectShapeKind.DashedCircle => "数理",
        SubjectShapeKind.Rectangle => "平面几何",
        SubjectShapeKind.Cuboid or SubjectShapeKind.Cylinder or SubjectShapeKind.Cone => "立体几何",
        _ => "其它",
    };

    /// <summary>图形中文名 (UI 展示用)。</summary>
    public static string DisplayName(SubjectShapeKind kind) => kind switch
    {
        SubjectShapeKind.Line => "直线",
        SubjectShapeKind.DashedLine => "虚线",
        SubjectShapeKind.DottedLine => "点线",
        SubjectShapeKind.Arrow => "箭头",
        SubjectShapeKind.ParallelLines => "平行线",
        SubjectShapeKind.AxisX => "X 轴",
        SubjectShapeKind.AxisY => "Y 轴",
        SubjectShapeKind.CartesianPlane => "平面直角坐标系",
        SubjectShapeKind.SpaceAxes => "空间直角坐标系",
        SubjectShapeKind.Parabola => "抛物线",
        SubjectShapeKind.Hyperbola => "双曲线",
        SubjectShapeKind.EllipseWithFocus => "椭圆",
        SubjectShapeKind.Circle => "正圆",
        SubjectShapeKind.DashedCircle => "虚线圆",
        SubjectShapeKind.Rectangle => "矩形",
        SubjectShapeKind.Cuboid => "长方体",
        SubjectShapeKind.Cylinder => "圆柱",
        SubjectShapeKind.Cone => "圆锥",
        _ => "未知",
    };

    /// <summary>各图形的默认参数 (锚点在原点, 尺寸给可直接落笔的比例)。</summary>
    public static SubjectShapeParameters DefaultParameters(SubjectShapeKind kind) => kind switch
    {
        // 抛物线 a 决定开口深度: a = Size/8 时开口深度约为 Size/2, 视觉比例合理
        SubjectShapeKind.Parabola => new SubjectShapeParameters(0, 0, 200, 100) with { ParamA = 25 },
        SubjectShapeKind.Hyperbola => new SubjectShapeParameters(0, 0, 200, 100) with { ParamA = 60 },
        SubjectShapeKind.EllipseWithFocus => new SubjectShapeParameters(0, 0, 200, 120),
        SubjectShapeKind.Rectangle or SubjectShapeKind.Cuboid => new SubjectShapeParameters(0, 0, 200, 120),
        SubjectShapeKind.Cylinder or SubjectShapeKind.Cone => new SubjectShapeParameters(0, 0, 200, 100),
        _ => new SubjectShapeParameters(0, 0, 200, 100),
    };

    private static Dictionary<string, SubjectShapeKind> BuildIndex()
    {
        var map = new Dictionary<string, SubjectShapeKind>(StringComparer.OrdinalIgnoreCase);

        void Add(SubjectShapeKind kind, params string[] aliases)
        {
            map[kind.ToString()] = kind;
            foreach (var alias in aliases)
            {
                map[alias] = kind;
            }
        }

        Add(SubjectShapeKind.Line, "直线", "线段");
        Add(SubjectShapeKind.DashedLine, "虚线", "dashed");
        Add(SubjectShapeKind.DottedLine, "点线", "dotted", "dot");
        Add(SubjectShapeKind.Arrow, "箭头", "带箭头直线");
        Add(SubjectShapeKind.ParallelLines, "平行线", "parallel");
        Add(SubjectShapeKind.AxisX, "x轴", "x轴线", "横轴");
        Add(SubjectShapeKind.AxisY, "y轴", "y轴线", "纵轴");
        Add(SubjectShapeKind.CartesianPlane, "平面直角坐标系", "平面坐标系", "直角坐标系", "cartesian");
        Add(SubjectShapeKind.SpaceAxes, "空间直角坐标系", "空间坐标系", "space");
        Add(SubjectShapeKind.Parabola, "抛物线");
        Add(SubjectShapeKind.Hyperbola, "双曲线");
        Add(SubjectShapeKind.EllipseWithFocus, "椭圆", "ellipse");
        Add(SubjectShapeKind.Circle, "圆", "正圆", "circle");
        Add(SubjectShapeKind.DashedCircle, "虚线圆");
        Add(SubjectShapeKind.Rectangle, "矩形", "rect");
        Add(SubjectShapeKind.Cuboid, "长方体", "立方体");
        Add(SubjectShapeKind.Cylinder, "圆柱");
        Add(SubjectShapeKind.Cone, "圆锥");

        return map;
    }
}
