// InkCanvas 的渲染与导出部分（方案第三轮：从 InkCanvas.cs 拆出，纯代码搬移、行为不变）。
// 拆分的理由：400 行棘轮只许缩小 —— 把最长的渲染段独立成 partial 文件，主文件回到基线以下。
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace SmartSideBAR.Avalonia.Ui;

public sealed partial class InkCanvas
{
    // ---- 渲染 ----

    public override void Render(DrawingContext context) => DrawAll(context, 1.0);

    /// <param name="includeLasers">导出 PNG 时传 false —— 消隐中的激光轨迹不该被烤进文件。</param>
    internal void DrawAll(DrawingContext ctx, double opacity, bool includeLasers = true)
    {
        using var _ = ctx.PushOpacity(opacity);
        // 荧光笔在最底层 (ICC 同序), 激光笔最顶层
        foreach (var stroke in _strokes.Where(s => s.Kind == StrokeKind.Highlighter)) DrawStroke(ctx, stroke);
        foreach (var stroke in _strokes.Where(s => s.Kind != StrokeKind.Highlighter)) DrawStroke(ctx, stroke);
        if (includeLasers)
        {
            foreach (var laser in _lasers) DrawLaser(ctx, laser);
        }
        // 进行中笔迹实时渲染 (拆分 Ink/InkCanvas 时曾整段丢失 —— 用户画笔全程隐形直到松笔)
        if (_current is { Kind: not StrokeKind.Laser } current) DrawStroke(ctx, current);
    }

    /// <summary>形状笔画是否非退化 (原地轻点会生成零尺寸形状, 不该进历史/命中测试)。</summary>
    private static bool BboxLargeEnough(Stroke s)
    {
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var path in s.SubPaths ?? [s.Points])
        {
            foreach (var p in path)
            {
                minX = Math.Min(minX, p.X); minY = Math.Min(minY, p.Y);
                maxX = Math.Max(maxX, p.X); maxY = Math.Max(maxY, p.Y);
            }
        }
        return maxX - minX >= 3 || maxY - minY >= 3;
    }

    private static void DrawStroke(DrawingContext ctx, Stroke stroke)
    {
        var paths = stroke.SubPaths ?? [stroke.Points];
        var isHighlighter = stroke.Kind == StrokeKind.Highlighter;
        using var _ = isHighlighter ? ctx.PushOpacity(0.4) : default(DrawingContext.PushedState);

        if (isHighlighter)
        {
            // 荧光笔: 方头宽笔 (ICC: flat caps + 宽度下限), 单几何一次合成不叠深
            var hw = Math.Max(stroke.Width, 14);
            foreach (var path in paths)
            {
                if (path.Count < 2) continue;
                var geo = new StreamGeometry();
                using (var g = geo.Open())
                {
                    g.BeginFigure(path[0], isFilled: false);
                    for (var i = 1; i < path.Count; i++) g.LineTo(path[i]);
                    g.EndFigure(false);
                }
                ctx.DrawGeometry(null, new Pen(new SolidColorBrush(stroke.Color), hw, lineCap: PenLineCap.Flat, lineJoin: PenLineJoin.Miter), geo);
            }
            return;
        }

        if (stroke.Pressure is { Count: > 1 } pressure && stroke.SubPaths is null)
        {
            // 压感逐段渲染 (ICC StrokeVisual: scale = clamp(0.42 + 1.16×p, 0.22, 2.1))
            for (var i = 1; i < stroke.Points.Count; i++)
            {
                var scale = Math.Clamp(0.42 + 1.16 * pressure[i], 0.22, 2.1);
                var pen = new Pen(new SolidColorBrush(stroke.Color), stroke.Width * scale, lineCap: PenLineCap.Round);
                ctx.DrawLine(pen, stroke.Points[i - 1], stroke.Points[i]);
            }
            if (stroke.Points.Count == 1)
            {
                var p0 = stroke.Points[0];
                ctx.DrawEllipse(new SolidColorBrush(stroke.Color), null, p0, stroke.Width / 2, stroke.Width / 2);
            }
            return;
        }

        foreach (var path in paths)
        {
            if (path.Count == 0) continue;
            if (path.Count == 1)
            {
                var p = path[0];
                ctx.DrawEllipse(new SolidColorBrush(stroke.Color), null, p, stroke.Width / 2, stroke.Width / 2);
                continue;
            }
            var geometry = new StreamGeometry();
            using (var g = geometry.Open())
            {
                g.BeginFigure(path[0], isFilled: false);
                for (var i = 1; i < path.Count; i++) g.LineTo(path[i]);
                g.EndFigure(false);
            }
            ctx.DrawGeometry(null, new Pen(new SolidColorBrush(stroke.Color), stroke.Width, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), geometry);
        }
    }

    /// <summary>激光笔三层渲染 (ICC InkFadeManager 配方: 光晕 2.2×/0.22 + 主体 1.02×/0.92 + 白芯 0.38×/0.98)。</summary>
    private static void DrawLaser(DrawingContext ctx, LaserStroke laser)
    {
        if (laser.Points.Count < 2) return;
        var fade = laser.Age >= 0.8 ? Math.Max(0, 1 - (laser.Age - 0.8) / 0.4) : 1.0;
        using var _ = ctx.PushOpacity(fade);
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(laser.Points[0], isFilled: false);
            for (var i = 1; i < laser.Points.Count; i++) g.LineTo(laser.Points[i]);
            g.EndFigure(false);
        }
        ctx.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(0x38, laser.Color.R, laser.Color.G, laser.Color.B)), laser.Width * 2.2, lineCap: PenLineCap.Round), geo);
        ctx.DrawGeometry(null, new Pen(new SolidColorBrush(laser.Color), laser.Width * 1.02, lineCap: PenLineCap.Round), geo);
        ctx.DrawGeometry(null, new Pen(new SolidColorBrush(BlendTowardWhite(laser.Color, 0.94)), laser.Width * 0.38, lineCap: PenLineCap.Round), geo);
    }

    private static Color BlendTowardWhite(Color c, double amount) => Color.FromArgb(
        c.A,
        (byte)(c.R + (255 - c.R) * amount),
        (byte)(c.G + (255 - c.G) * amount),
        (byte)(c.B + (255 - c.B) * amount));

    /// <summary>导出仅笔迹 (透明底, 激光笔除外)。B26  位图 DPI 固定 96, 缩放只由 PushTransform 施加一次。</summary>
    public Bitmap ExportStrokesOnly(int width, int height, double scale)
    {
        var rtb = new RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        try
        {
            using (var ctx = rtb.CreateDrawingContext())
            {
                using (ctx.PushTransform(Matrix.CreateScale(scale, scale)))
                {
                    DrawAll(ctx, 1.0, includeLasers: false);
                }
            }
            return rtb;
        }
        catch
        {
            rtb.Dispose(); // 渲染中途抛出时不把 RTB 留给终结器
            throw;
        }
    }

    /// <summary>
    /// 导出指定一组笔画 (仅这些笔画, 白底, 浅色笔强制改黑) —— 供 OCR 使用:
    /// 手写文字在白底上比在玻璃/黑板底上识别率高一个档次。
    /// </summary>
    public Bitmap ExportStrokeGroup(IReadOnlyList<Stroke> strokes, double scale)
    {
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var s in strokes)
        {
            foreach (var path in s.SubPaths ?? [s.Points])
            {
                foreach (var p in path)
                {
                    minX = Math.Min(minX, p.X); minY = Math.Min(minY, p.Y);
                    maxX = Math.Max(maxX, p.X); maxY = Math.Max(maxY, p.Y);
                }
            }
        }
        const double pad = 8;
        var w = (int)Math.Ceiling((maxX - minX + pad * 2) * scale);
        var h = (int)Math.Ceiling((maxY - minY + pad * 2) * scale);
        if (w <= 0 || h <= 0) throw new ArgumentException("笔画组尺寸为零");

        var rtb = new RenderTargetBitmap(new PixelSize(w, h), new Vector(96, 96));
        try
        {
            using (var ctx = rtb.CreateDrawingContext())
            {
                using (ctx.PushTransform(Matrix.CreateTranslation(pad - minX, pad - minY)))
                using (ctx.PushTransform(Matrix.CreateScale(scale, scale)))
                {
                    ctx.FillRectangle(global::Avalonia.Media.Brushes.White,
                        new Rect(minX - pad, minY - pad, maxX - minX + pad * 2, maxY - minY + pad * 2));
                    foreach (var s in strokes)
                    {
                        // OCR 对深色字更友好: 浅色笔迹强制改黑
                        var lum = 0.299 * s.Color.R + 0.587 * s.Color.G + 0.114 * s.Color.B;
                        var color = lum > 140 ? Colors.Black : s.Color;
                        DrawStroke(ctx, new Stroke
                        {
                            Points = s.Points,
                            SubPaths = s.SubPaths,
                            Color = color,
                            Width = s.Width,
                            Kind = s.Kind,
                            Pressure = null, // 压感粗细在低分辨率下伤识别
                        });
                    }
                }
            }
            return rtb;
        }
        catch
        {
            rtb.Dispose();
            throw;
        }
    }
}

