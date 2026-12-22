// InkCanvas 批注引擎, P1-8 从 AnnotateWindow.cs 拆出 (798 行 → 引擎/壳分离)。
// 全屏批注与板中板共用同一引擎 (压感/平滑/荧光/激光/形状/识别接入)。
// 算法出处 (ICC-CE 移植, 见各内联注释): 速度模拟压感、Catmull-Rom 收笔平滑、
// 荧光笔单几何合成、激光笔三层渲染 + 1.2s 消隐、形状预览整体再生、笔迹级橡皮、快照撤销。
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SmartSideBAR.Core.Ink;

namespace SmartSideBAR.Avalonia.Ui;

public enum AnnotateTool { Pen, Highlighter, Laser, Text, Line, Arrow, Rect, Ellipse, Eraser }

/// <summary>笔迹画布: 全类型指针接受, 渲染即状态。</summary>
public sealed partial class InkCanvas : Control
{
    public enum StrokeKind { Pen, Highlighter, Laser, Shape }

    public sealed class Stroke
    {
        public List<Point> Points { get; init; } = [];
        /// <summary>箭头等多段子路径 (单条笔画 = 一次撤销单元)。</summary>
        public List<List<Point>>? SubPaths { get; init; }
        /// <summary>逐点压感 (0~1), 与 ICC 速度模拟公式对应; 形状笔画为空。</summary>
        public List<double>? Pressure { get; set; }
        public Color Color { get; init; } = Colors.DodgerBlue;
        public double Width { get; init; } = 4;
        public StrokeKind Kind { get; init; } = StrokeKind.Pen;
    }

    private sealed class LaserStroke
    {
        public required List<Point> Points;
        public required Color Color;
        public required double Width;
        public readonly DateTime Born = DateTime.UtcNow;
        public double Age => (DateTime.UtcNow - Born).TotalSeconds;
    }

    private readonly List<Stroke> _strokes = [];
    private readonly List<List<Stroke>> _undo = []; // 操作前快照 (≤50)
    private readonly List<LaserStroke> _lasers = [];
    private DispatcherTimer? _laserTimer; // 激光笔消隐时钟 (惰性创建, 全窗共用)
    private Stroke? _current;
    private bool _eraseSnapshotDone;
    private Point _shapeStart;
    private Color _color = Color.Parse("#E53935");
    private double _width = 4;
    private AnnotateTool _tool = AnnotateTool.Pen;
    private double _eraserRadius = 16;

    // ---- 墨迹引擎（方案 §6）: 真实压感 + α-β 平滑/预测 ----
    private StrokeModeler _modeler = new(InputProfiles.Mouse.ToModelerOptions());
    private int _sampleIndex;
    private Point _lastSamplePoint;
    private bool _hasRealPressure;

    public event EventHandler? StrokesChanged;

    /// <summary>「转文字」工具收笔后携带该组笔画, 由宿主渲染 → OCR → 展示结果卡。</summary>
    public event EventHandler<Stroke>? TextInkSubmitted;

    public void SetColor(Color c) => _color = c;
    public void SetWidth(double w) => _width = w;
    public void SetTool(AnnotateTool tool) => _tool = tool;

    /// <summary>墨迹识别转形: 收笔后把闭合图形/直线替换为干净形状 (Core.Ink 纯几何识别)。</summary>
    public bool InkToShape { get; set; } = true;

    /// <summary>当前墨色 (板中板切底色时判定对比度用)。</summary>
    public Color PeekColor() => _color;

    /// <summary>是否已有笔画进行中 (多指/掌压保护: 第二触点不得覆盖活动笔画)。</summary>
    public bool HasActiveStroke => _current is not null;

    public AnnotateTool PeekTool() => _tool;

    /// <summary>笔锋策略（方案 §6.3）：关 / 速度 / 压感优先。</summary>
    public NibMode Nib { get; set; } = DefaultNib;

    /// <summary>输入设备画像（方案 §10.1）—— 平滑与预测参数来源。</summary>
    public InputProfile Profile { get; set; } = DefaultProfile;

    /// <summary>全局默认笔锋（启动时由配置写入，方案 §6.3）。</summary>
    public static NibMode DefaultNib { get; set; } = NibMode.Speed;

    /// <summary>全局默认设备画像（启动时由配置写入，方案 §10.1）。</summary>
    public static InputProfile DefaultProfile { get; set; } = InputProfiles.Stylus;

    public double PeekWidth() => _width;

    public int Count => _strokes.Count;

    // ---- 撤销 (快照语义: 每次提交性操作前压栈) ----

    private void PushUndo()
    {
        _undo.Add([.. _strokes]);
        if (_undo.Count > 50) _undo.RemoveAt(0);
    }

    public void Undo()
    {
        if (_undo.Count == 0) return;
        _strokes.Clear();
        _strokes.AddRange(_undo[^1]);
        _undo.RemoveAt(_undo.Count - 1);
        InvalidateVisual();
        StrokesChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        if (_strokes.Count == 0) return;
        PushUndo();
        _strokes.Clear();
        InvalidateVisual();
        StrokesChanged?.Invoke(this, EventArgs.Empty);
    }

    // ---- 笔画生命周期 (由宿主 inkHost 驱动) ----

    public void BeginStroke(
        Point p, IPointer pointer, IInputElement? captureTarget = null,
        double? pressure = null, InkInputRole role = InkInputRole.Mouse)
    {
        // 笔身反转 / 橡皮笔尖 = 按笔画擦（方案 §6.4）
        var effectiveTool = role is InkInputRole.InvertedPen or InkInputRole.EraserTip
            ? AnnotateTool.Eraser
            : _tool;
        _hasRealPressure = pressure is not null;
        _modeler = new StrokeModeler(Profile.ToModelerOptions());
        _sampleIndex = 0;
        _lastSamplePoint = p;
        switch (effectiveTool)
        {
            case AnnotateTool.Eraser:
                _eraseSnapshotDone = false; // 首次真正擦除时才压栈 (空擦不耗撤销步数)
                EraseAt(p);
                break;
            case AnnotateTool.Line or AnnotateTool.Arrow or AnnotateTool.Rect or AnnotateTool.Ellipse:
                _shapeStart = p;
                _current = new Stroke { Color = _color, Width = _width, Kind = StrokeKind.Shape };
                UpdateShape(p);
                break;
            default:
                var kind = _tool switch
                {
                    AnnotateTool.Highlighter => StrokeKind.Highlighter,
                    AnnotateTool.Laser => StrokeKind.Laser,
                    _ => StrokeKind.Pen,
                };
                _current = new Stroke
                {
                    Color = _color,
                    Width = kind == StrokeKind.Highlighter ? Math.Max(_width * 2, 14) : _width,
                    Kind = kind,
                    Pressure = kind == StrokeKind.Pen ? [] : null,
                };
                if (kind != StrokeKind.Laser) PushUndo(); // 激光不持久化, 压栈只会留下幽灵撤销
                if (kind == StrokeKind.Pen) AppendSample(p, pressure);
                else _current.Points.Add(p);
                break;
        }
        // B5  捕获目标必须是「挂载了 Pointer 处理器的元素」。
        pointer.Capture(captureTarget ?? this);
        InvalidateVisual();
    }

    public void ExtendStroke(Point p, double? pressure = null)
    {
        switch (_tool)
        {
            case AnnotateTool.Eraser:
                EraseAt(p);
                break;
            case AnnotateTool.Line or AnnotateTool.Arrow or AnnotateTool.Rect or AnnotateTool.Ellipse:
                UpdateShape(p);
                break;
            case AnnotateTool.Laser:
                if (_current is not null)
                {
                    _current.Points.Add(p);
                    // 激光笔实时画到 _lasers (不进历史), 离开即逝
                    _lasers.Add(new LaserStroke { Points = [.. _current.Points], Color = _current.Color, Width = _current.Width });
                    if (_lasers.Count > 12) _lasers.RemoveAt(0);
                    EnsureLaserTimer();
                    InvalidateVisual();
                }
                break;
            default:
                if (_current is null) return;
                if (_current.Pressure is not null) AppendSample(p, pressure);
                else _current.Points.Add(p);
                InvalidateVisual();
                break;
        }
    }

    public void EndStroke()
    {
        if (_current is null)
        {
            InvalidateVisual();
            return;
        }
        if (_current.Kind == StrokeKind.Shape)
        {
            // 退化形状 (原地轻点) 不入历史; 有效形状必须补压撤销快照 —— 显式形状工具此前
            // 从不压栈, 撤销要么是死按钮要么把上一笔手绘一起吞掉
            if (_current.SubPaths is { Count: > 0 } && BboxLargeEnough(_current))
            {
                PushUndo();
                _strokes.Add(_current);
            }
        }
        else if (_current.Kind == StrokeKind.Laser)
        {
            // 激光笔已实时进 _lasers, 不持久化
        }
        else if (_current.Points.Count > 0)
        {
            // P1-D: 单笔点数硬上限（45 分钟课堂的超长单笔会累积成内存热点）
            LimitStrokePoints(_current);
            if (_current.Kind == StrokeKind.Pen)
            {
                // 墨迹识别转形: 命中则整个笔画替换为干净形状 (撤销快照在 BeginStroke 已压栈,
                // 再撤销一次即回到手绘前, 转形不额外消耗撤销步数)
                if (InkToShape && TryRecognize(_current) is { } shape)
                {
                    _current = shape;
                    _strokes.Add(_current);
                    _current = null;
                    InvalidateVisual();
                    StrokesChanged?.Invoke(this, EventArgs.Empty);
                    return;
                }
            }
            _strokes.Add(_current);
            if (_tool == AnnotateTool.Text) TextInkSubmitted?.Invoke(this, _current);
        }
        _current = null;
        InvalidateVisual();
        StrokesChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>P1-D: 超过上限的单笔用 RDP 抽稀，压感数组同步按保留下标采样。</summary>
    private static void LimitStrokePoints(Stroke stroke)
    {
        var max = InkStrokeLimiter.DefaultMaxPointsPerStroke;
        if (stroke.Points.Count <= max) return;

        var ink = stroke.Points.Select(p => new InkPoint(p.X, p.Y)).ToList();
        var keep = InkStrokeLimiter.SimplifyIndexes(ink, max);
        var points = new List<Point>(keep.Count);
        var pressures = stroke.Pressure is null ? null : new List<double>(keep.Count);
        foreach (var i in keep)
        {
            points.Add(stroke.Points[i]);
            if (pressures is not null) pressures.Add(stroke.Pressure![i]);
        }

        stroke.Points.Clear();
        stroke.Points.AddRange(points);
        if (pressures is not null && stroke.Pressure is not null)
        {
            stroke.Pressure.Clear();
            stroke.Pressure.AddRange(pressures);
        }
    }

    /// <summary>手绘折线 → 干净形状笔画 (识别失败返回 null, 走原平滑路径)。</summary>
    private Stroke? TryRecognize(Stroke stroke)
    {
        if (stroke.Points.Count < 6) return null;
        var inkPts = stroke.Points.Select(p => new InkPoint(p.X, p.Y)).ToList();
        var result = InkShapeRecognizer.Recognize(inkPts);
        if (result.Kind == RecognizedShape.None) return null;
        return new Stroke
        {
            Color = stroke.Color,
            Width = Math.Max(stroke.Width, 2.5),
            Kind = StrokeKind.Shape,
            SubPaths = [result.Points.Select(p => new Point(p.X, p.Y)).ToList()],
        };
    }

    // ---- 采样 → 平滑/预测 → 追加（方案 §6.1 / §6.2）----

    /// <summary>
    /// 一个原始采样点经 StrokeModeler（α-β 平滑 + 预测）后落到当前笔画。
    /// 坐标与压感因子同步追加 —— 渲染按点索引取压感，两边必须等长。
    /// </summary>
    private void AppendSample(Point p, double? pressure)
    {
        if (_current?.Pressure is not { } pressures) return;
        var raw = Math.Clamp(pressure ?? 0.7, 0, 1);
        var sample = new InkSample(p.X, p.Y, raw, 0, 0, Environment.TickCount64);
        var speed = SpeedFactor(_lastSamplePoint, p);
        var total = Math.Max(1, _sampleIndex + 1);
        foreach (var outPoint in _modeler.Push(sample))
        {
            pressures.Add(StrokeModel.ResolvePressureFactor(
                Nib, _hasRealPressure, raw, speed, _sampleIndex, total));
            _current!.Points.Add(new Point(outPoint.X, outPoint.Y));
            _sampleIndex++;
        }
        _lastSamplePoint = p;
    }

    /// <summary>速度 → 压感因子（ICC 速度模拟；除以 10 与旧公式的两段位移同尺度）。</summary>
    private static double SpeedFactor(Point a, Point b)
        => StrokeModel.SpeedFactor(Dist(a, b) / 10.0);

    private static double Dist(Point a, Point b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
}
