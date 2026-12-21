// COM 控制器工厂（Windows 层）：把「缓存 / 文档键 / 缩略图尺寸」注入控制器，
// 便于 UI 层换不同分辨率或换缓存目录。
using SmartSideBAR.Core.Presentation;

namespace SmartSideBAR.Windows.Office;

public delegate OfficePresentationController OfficeControllerFactory(
    ThumbnailCache cache, string documentKey);

public static class OfficeControllerFactories
{
    /// <summary>默认工厂：默认缩略图分辨率 160×90。</summary>
    public static OfficeControllerFactory Default { get; } = (cache, key) =>
        new OfficePresentationController(cache: cache, documentKey: key);

    /// <summary>指定分辨率的工厂。</summary>
    public static OfficeControllerFactory WithSize(int widthPx, int heightPx) => (cache, key) =>
        new OfficePresentationController(cache: cache, documentKey: key,
            thumbnailWidthPx: widthPx, thumbnailHeightPx: heightPx);
}
