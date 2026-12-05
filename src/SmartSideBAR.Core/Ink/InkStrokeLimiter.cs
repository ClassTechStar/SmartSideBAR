// 单笔点数上限 (P1-D 第一级)。
// 45 分钟课堂可能画出数万点；这里对超长单笔做 Ramer-Douglas-Peucker 抽稀，
// 视觉误差控制在亚像素级，同时返回保留点下标，便于压感数组同步采样。
namespace SmartSideBAR.Core.Ink;

public static class InkStrokeLimiter
{
    public const int DefaultMaxPointsPerStroke = 2000;

    /// <summary>
    /// 返回应保留的点下标（升序，含首尾）。点数未超限时返回全部下标。
    /// </summary>
    public static IReadOnlyList<int> SimplifyIndexes(
        IReadOnlyList<InkPoint> points, int maxPoints = DefaultMaxPointsPerStroke, double tolerance = 0.5)
    {
        var all = Enumerable.Range(0, points.Count).ToArray();
        if (points.Count <= maxPoints) return all;

        var eps = Math.Max(0.01, tolerance);
        var keep = new bool[points.Count];
        keep[0] = true;
        keep[^1] = true;
        SimplifySegment(points, 0, points.Count - 1, eps, keep);

        var selected = new List<int>();
        for (var i = 0; i < keep.Length; i++) if (keep[i]) selected.Add(i);

        // 阈值过小时仍可能超限：用均匀抽样兜底，保证硬上限成立
        if (selected.Count > maxPoints)
        {
            var sampled = new List<int>(maxPoints);
            var step = (points.Count - 1) / (double)(maxPoints - 1);
            for (var i = 0; i < maxPoints; i++) sampled.Add((int)Math.Round(i * step));
            sampled[^1] = points.Count - 1;
            return sampled;
        }
        return selected;
    }

    private static void SimplifySegment(
        IReadOnlyList<InkPoint> pts, int first, int last, double eps, bool[] keep)
    {
        if (last <= first + 1) return;

        var maxDist = 0.0;
        var index = -1;
        var (x1, y1) = (pts[first].X, pts[first].Y);
        var (x2, y2) = (pts[last].X, pts[last].Y);
        for (var i = first + 1; i < last; i++)
        {
            var d = PerpendicularDistance(pts[i].X, pts[i].Y, x1, y1, x2, y2);
            if (d <= maxDist) continue;
            maxDist = d;
            index = i;
        }

        if (index < 0 || maxDist <= eps) return;
        keep[index] = true;
        SimplifySegment(pts, first, index, eps, keep);
        SimplifySegment(pts, index, last, eps, keep);
    }

    private static double PerpendicularDistance(
        double px, double py, double x1, double y1, double x2, double y2)
    {
        var dx = x2 - x1;
        var dy = y2 - y1;
        var lenSq = dx * dx + dy * dy;
        if (lenSq <= double.Epsilon) return Math.Sqrt((px - x1) * (px - x1) + (py - y1) * (py - y1));
        var t = ((px - x1) * dx + (py - y1) * dy) / lenSq;
        t = Math.Clamp(t, 0, 1);
        var cx = x1 + t * dx;
        var cy = y1 + t * dy;
        return Math.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
    }
}
