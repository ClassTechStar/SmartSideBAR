// 屏幕边缘翻页区（方案 §7.5，ICC 语义）：左右各 96 DIP，命中即翻页。
// 与 PageTurnGate 共用限流 —— 边缘区被反复划过时不会连翻。
namespace SmartSideBAR.Core.Ink;

public static class EdgePageTurn
{
    /// <summary>边缘翻页区宽度（DIP）。</summary>
    public const double DefaultEdgeWidthDip = 96;

    public static bool IsInLeftEdge(double x, double screenWidth, double edgeWidth = DefaultEdgeWidthDip)
        => screenWidth > 0 && x >= 0 && x <= Math.Max(0, edgeWidth);

    public static bool IsInRightEdge(double x, double screenWidth, double edgeWidth = DefaultEdgeWidthDip)
        => screenWidth > 0 && x <= screenWidth && x >= screenWidth - Math.Max(0, edgeWidth);

    /// <summary>方向：1 = 下一页（右侧），-1 = 上一页（左侧），0 = 不在边缘区。</summary>
    public static int DirectionFor(double x, double screenWidth, double edgeWidth = DefaultEdgeWidthDip)
    {
        if (IsInLeftEdge(x, screenWidth, edgeWidth)) return -1;
        if (IsInRightEdge(x, screenWidth, edgeWidth)) return 1;
        return 0;
    }
}
