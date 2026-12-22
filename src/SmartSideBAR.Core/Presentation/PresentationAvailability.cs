// 放映联动自检三态（方案 §12 的 CheckCOM 语义）：
// 设置页据此显示「Office 可用 / WPS 降级为仅翻页 / 不可用」。
namespace SmartSideBAR.Core.Presentation;

public enum PresentationAvailability
{
    /// <summary>未检测到任何演示软件。</summary>
    Unavailable,

    /// <summary>检测到 WPS —— 对象模型与 Office 有差异，可能降级为仅翻页。</summary>
    WpsDegraded,

    /// <summary>检测到 PowerPoint —— 能力最全。</summary>
    Office,
}
