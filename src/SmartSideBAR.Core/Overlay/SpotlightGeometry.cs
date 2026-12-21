// 聚光灯几何（方案 §6.1）：纯计算，不依赖 UI/Win32。
// 遮罩思路：屏幕减去「聚光孔」的部分用上/下/左/右四条矩形带拼出，
// 四带互不重叠且恰好铺满剩余区域（见 DimBands 的面积恒等式）。
namespace SmartSideBAR.Core.Overlay;

/// <summary>聚光孔矩形（屏幕坐标，单位由调用方保证一致）。</summary>
public readonly record struct SpotlightRegion(double X, double Y, double Width, double Height)
{
    /// <summary>右边界（X + Width）。</summary>
    public double Right => X + Width;

    /// <summary>下边界（Y + Height）。</summary>
    public double Bottom => Y + Height;

    /// <summary>水平中心。</summary>
    public double CenterX => X + Width / 2;

    /// <summary>垂直中心。</summary>
    public double CenterY => Y + Height / 2;

    /// <summary>面积；宽或高 ≤ 0 视为空孔，面积记 0（不出现负面积）。</summary>
    public double Area => Width <= 0 || Height <= 0 ? 0 : Width * Height;

    /// <summary>宽或高 ≤ 0 即为空区域。</summary>
    public bool IsEmpty => Width <= 0 || Height <= 0;
}

/// <summary>聚光孔几何工具：归一化、裁剪、遮罩分带、放大系数、缩略图分批窗口。</summary>
public static class SpotlightGeometry
{
    /// <summary>
    /// 两点框成区域：自动处理反向拖拽（宽高取绝对值），零面积得到宽/高为 0 的空区域。
    /// </summary>
    public static SpotlightRegion Normalize(double x1, double y1, double x2, double y2)
    {
        var left = Math.Min(x1, x2);
        var top = Math.Min(y1, y2);
        return new SpotlightRegion(left, top, Math.Abs(x2 - x1), Math.Abs(y2 - y1));
    }

    /// <summary>
    /// 裁剪到屏幕内；屏幕尺寸非法（≤ 0）时原样返回。
    /// 完全落在屏幕外的区域会被折叠成零面积（空孔）。
    /// </summary>
    public static SpotlightRegion ClampTo(SpotlightRegion region, double screenWidth, double screenHeight)
    {
        if (screenWidth <= 0 || screenHeight <= 0) return region;

        var r = Normalize(region.X, region.Y, region.Right, region.Bottom);
        var x = Math.Clamp(r.X, 0, screenWidth);
        var y = Math.Clamp(r.Y, 0, screenHeight);
        var right = Math.Clamp(r.Right, x, screenWidth);
        var bottom = Math.Clamp(r.Bottom, y, screenHeight);
        return new SpotlightRegion(x, y, right - x, bottom - y);
    }

    /// <summary>
    /// 返回遮住「聚光孔以外区域」的矩形带，最多 4 条（上/下/左/右）。
    /// 孔在屏内时四带互不重叠，且
    ///   上带面积 + 下带面积 = 屏宽 × (屏高 − 孔高)
    ///   左带面积 + 右带面积 = (屏宽 − 孔宽) × 孔高
    /// 两式相加 = 屏幕面积 − 孔面积 ⇒ 无重叠、无遗漏。
    /// 孔为空或完全在屏外时返回一条覆盖整屏的带；孔覆盖全屏时返回空列表。
    /// 零面积（退化）的带不返回。
    /// </summary>
    public static IReadOnlyList<SpotlightRegion> DimBands(
        SpotlightRegion hole, double screenWidth, double screenHeight)
    {
        if (screenWidth <= 0 || screenHeight <= 0) return Array.Empty<SpotlightRegion>();

        var h = ClampTo(hole, screenWidth, screenHeight);
        if (h.IsEmpty) return [new SpotlightRegion(0, 0, screenWidth, screenHeight)];
        if (h.Width >= screenWidth && h.Height >= screenHeight) return Array.Empty<SpotlightRegion>();

        var bands = new List<SpotlightRegion>(4);
        Add(bands, new SpotlightRegion(0, 0, screenWidth, h.Y));                             // 上
        Add(bands, new SpotlightRegion(0, h.Bottom, screenWidth, screenHeight - h.Bottom));  // 下
        Add(bands, new SpotlightRegion(0, h.Y, h.X, h.Height));                             // 左
        Add(bands, new SpotlightRegion(h.Right, h.Y, screenWidth - h.Right, h.Height));      // 右
        return bands;
    }

    /// <summary>
    /// 放大镜实际能用的缩放系数：源区域在视口里「装得下」时的比例为
    /// fit = min(源宽/视口宽, 源高/视口高)；请求倍数超过 fit 时只能取 fit，
    /// 低于 1 时按 1 处理（结果不小于 1，且不通过裁剪变形来硬凑）。
    /// 源或视口尺寸 ≤ 0 时返回 1。
    /// </summary>
    public static double MagnifyScale(
        double factor, double sourceWidth, double sourceHeight, double viewportWidth, double viewportHeight)
    {
        if (sourceWidth <= 0 || sourceHeight <= 0 || viewportWidth <= 0 || viewportHeight <= 0) return 1;

        var fit = Math.Min(sourceWidth / viewportWidth, sourceHeight / viewportHeight);
        var scale = Math.Min(factor, fit);
        return scale < 1 ? 1 : scale;
    }

    /// <summary>
    /// 缩略图分批渲染的「当前批」索引：从 firstIndex 起，最多 maxCount 个，
    /// 且不越过当前批（批次按 batchSize 对齐）的末尾；越界索引直接剔除。
    /// batchSize ≤ 0 视为 1；total ≤ 0、maxCount ≤ 0、firstIndex &lt; 0 返回空列表。
    /// </summary>
    public static IReadOnlyList<int> BatchWindow(int total, int firstIndex, int maxCount, int batchSize)
    {
        if (total <= 0 || maxCount <= 0 || firstIndex < 0) return Array.Empty<int>();

        var size = batchSize <= 0 ? 1 : batchSize;
        var batchStart = firstIndex / size * size;
        var batchEnd = (long)batchStart + size;
        var end = Math.Min(batchEnd, (long)firstIndex + maxCount);
        end = Math.Min(end, (long)total);
        if (end <= firstIndex) return Array.Empty<int>();

        var list = new List<int>((int)(end - firstIndex));
        for (var i = firstIndex; i < end; i++) list.Add(i);
        return list;
    }

    private static void Add(List<SpotlightRegion> bands, SpotlightRegion band)
    {
        if (band.Width > 0 && band.Height > 0) bands.Add(band);
    }
}
