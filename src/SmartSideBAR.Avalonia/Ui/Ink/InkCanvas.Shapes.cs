// InkCanvas 的形状 / 橡皮 / 激光消隐部分（方案第三轮：从 InkCanvas.cs 拆出，纯代码搬移、行为不变）。
using Avalonia;
using Avalonia.Media;
using Avalonia.Threading;

namespace SmartSideBAR.Avalonia.Ui;

public sealed partial class InkCanvas
{
    // ---- 形状 (预览由 (起点, 当前点) 整体重生成, ICC 不变量) ----

    private void UpdateShape(Point p)
    {
        var w = _width;
        List<List<Point>> sub = _tool switch
        {
            AnnotateTool.Line => [[_shapeStart, p]],
            AnnotateTool.Rect => [[_shapeStart, new Point(p.X, _shapeStart.Y), new Point(p.X, p.Y), new Point(_shapeStart.X, p.Y), _shapeStart]],
            AnnotateTool.Ellipse => [Ellipse(_shapeStart, p)],
            AnnotateTool.Arrow => Arrow(_shapeStart, p, w),
            _ => [[p]],
        };
        _current = new Stroke { Color = _color, Width = w, Kind = StrokeKind.Shape, SubPaths = sub };
        InvalidateVisual();
    }

    private static List<Point> Ellipse(Point a, Point b)
    {
        var cx = (a.X + b.X) / 2;
        var cy = (a.Y + b.Y) / 2;
        var rx = Math.Abs(b.X - a.X) / 2;
        var ry = Math.Abs(b.Y - a.Y) / 2;
        var pts = new List<Point>(73);
        for (var i = 0; i <= 72; i++)
        {
            var t = i * Math.PI / 36;
            pts.Add(new Point(cx + rx * Math.Cos(t), cy + ry * Math.Sin(t)));
        }
        return pts;
    }

    /// <summary>箭头 = 主轴 + 两支羽翼 (ICC MW_ShapeDrawing 几何, 尺寸随机宽自适应)。</summary>
    private static List<List<Point>> Arrow(Point start, Point end, double w)
    {
        var barb = Math.Max(14, w * 3.5);
        var ang = Math.Atan2(end.Y - start.Y, end.X - start.X);
        var b1 = new Point(end.X - barb * Math.Cos(ang - 0.45), end.Y - barb * Math.Sin(ang - 0.45));
        var b2 = new Point(end.X - barb * Math.Cos(ang + 0.45), end.Y - barb * Math.Sin(ang + 0.45));
        return [[start, end], [end, b1], [end, b2]];
    }

    // ---- 橡皮 (笔迹级: 任一点进入橡皮半径即整条移除; ICC stroke-eraser 语义) ----

    private void EraseAt(Point p)
    {
        var removed = false;
        for (var i = _strokes.Count - 1; i >= 0; i--)
        {
            if (!HitsStroke(_strokes[i], p, _eraserRadius)) continue;
            if (!_eraseSnapshotDone)
            {
                PushUndo(); // 真正要擦第一笔时才快照
                _eraseSnapshotDone = true;
            }
            _strokes.RemoveAt(i);
            removed = true;
        }
        if (removed)
        {
            InvalidateVisual();
            StrokesChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private static bool HitsStroke(Stroke s, Point p, double radius)
    {
        var paths = s.SubPaths ?? [s.Points];
        foreach (var path in paths)
        {
            for (var i = 0; i < path.Count; i++)
            {
                if (Dist(path[i], p) <= radius + s.Width / 2) return true;
            }
        }
        return false;
    }

    // ---- 激光笔自动消隐 (1.2s, ICC fade 语义) ----

    private void EnsureLaserTimer()
    {
        if (_laserTimer is not null)
        {
            // 上一轮排空后自停了; 新激光轨迹必须重新走表, 否则轨迹冻结在屏上
            if (!_laserTimer.IsEnabled) _laserTimer.Start();
            return;
        }
        _laserTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
        _laserTimer.Tick += (_, _) =>
        {
            _lasers.RemoveAll(l => l.Age > 1.2);
            if (_lasers.Count == 0) _laserTimer!.Stop();
            InvalidateVisual();
        };
        _laserTimer.Start();
    }

}
