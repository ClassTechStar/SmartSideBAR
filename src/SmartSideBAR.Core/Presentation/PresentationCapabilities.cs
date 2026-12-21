// 放映能力集（方案 §5.2）。纯逻辑：UI 据此决定按钮是否可用。
// Office / WPS 版本差异大 —— 探测到的能力缓存起来，失败 N 次后降级为「仅翻页」。
namespace SmartSideBAR.Core.Presentation;

[Flags]
public enum PresentationCapabilities
{
    None = 0,
    Next = 1 << 0,
    Previous = 1 << 1,
    Goto = 1 << 2,
    Black = 1 << 3,
    White = 1 << 4,
    Thumbnails = 1 << 5,
    SlideCount = 1 << 6,
    FirstLast = 1 << 7,
}

/// <summary>仅翻页的降级能力集（WPS 能力探测失败时用）。</summary>
public static class PresentationCapabilitiesExtensions
{
    /// <summary>降级后仍保留的能力：上一页 / 下一页。</summary>
    public const PresentationCapabilities PageTurnOnly = PresentationCapabilities.Next | PresentationCapabilities.Previous;

    public static bool Has(this PresentationCapabilities capabilities, PresentationCapabilities flag)
        => (capabilities & flag) == flag;

    public static bool HasAny(this PresentationCapabilities capabilities, PresentationCapabilities flag)
        => (capabilities & flag) != 0;
}

/// <summary>能力探测结果缓存 + 降级（方案 §5.2）。</summary>
public sealed class PresentationCapabilityTracker
{
    public const int DefaultFailureThreshold = 3;

    public int FailureThreshold { get; init; } = DefaultFailureThreshold;

    public PresentationCapabilities Capabilities { get; private set; } = PresentationCapabilities.None;

    /// <summary>是否已降级为「仅翻页」。</summary>
    public bool IsDegraded { get; private set; }

    public int ConsecutiveFailures { get; private set; }

    /// <summary>探测成功：写入能力集并清零失败计数。</summary>
    public void SetCapabilities(PresentationCapabilities capabilities)
    {
        Capabilities = capabilities;
        ConsecutiveFailures = 0;
        IsDegraded = false;
    }

    public void RecordSuccess() => ConsecutiveFailures = 0;

    /// <summary>记录一次失败。返回 true 表示本次触发降级。</summary>
    public bool RecordFailure()
    {
        ConsecutiveFailures++;
        if (IsDegraded || ConsecutiveFailures < Math.Max(1, FailureThreshold)) return false;
        Capabilities = PresentationCapabilitiesExtensions.PageTurnOnly;
        IsDegraded = true;
        return true;
    }
}
