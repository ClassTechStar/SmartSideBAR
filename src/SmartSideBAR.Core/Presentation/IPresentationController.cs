// 放映控制器接口（方案 §5.2）。
// Core 定义窄接口，Windows 层实现 COM / WPS 适配；UI 只依赖这个接口。
// 约定：
//   · CurrentIndex / Goto / TryGetThumbnail 的页码一律 0 基（与 UI 列表一致），
//     COM 的 1 基页码在 Windows 层换算。
//   · 失败一律返回 false 并写入 LastFailure（三段式提示），不把异常抛到 UI。
namespace SmartSideBAR.Core.Presentation;

/// <summary>三段式失败提示：现象 / 原因 / 建议。</summary>
public sealed record PresentationFailure(string Title, string Reason, string Hint)
{
    public string ToDisplayString() => string.IsNullOrEmpty(Hint)
        ? $"{Title}：{Reason}"
        : $"{Title}：{Reason}。{Hint}";
}

public interface IPresentationController
{
    /// <summary>当前探测到的能力集（决定哪些按钮可点）。</summary>
    PresentationCapabilities Capabilities { get; }

    /// <summary>幻灯片总数；未知时为 0。</summary>
    int SlideCount { get; }

    /// <summary>当前页（0 基）；未知时为 -1。</summary>
    int CurrentIndex { get; }

    bool Next();

    bool Previous();

    /// <summary>跳转到指定页（0 基）。</summary>
    bool Goto(int index);

    /// <summary>黑屏（关灯效果）。</summary>
    bool Black();

    /// <summary>白屏。</summary>
    bool White();

    /// <summary>取某页缩略图 PNG 字节（0 基）。</summary>
    bool TryGetThumbnail(int index, out byte[] png);
}

/// <summary>附加诊断：控制器实现可提供最近一次失败原因，供 UI 拼提示。</summary>
public interface IPresentationDiagnostics
{
    PresentationFailure? LastFailure { get; }
}
