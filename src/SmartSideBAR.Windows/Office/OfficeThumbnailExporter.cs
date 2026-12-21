// 缩略图导出（Windows 层，方案 §5.4）。
// COM Slide.Export 只能写文件，不能直接给字节流 —— 先导出到缓存目录再读回。
// 导出参数：宽 160 / 高 90（Luminalium 同源分辨率），失败由调用方降级为"不可预览"。
using System.Runtime.InteropServices;
using Microsoft.CSharp.RuntimeBinder;
using SmartSideBAR.Core.Presentation;

namespace SmartSideBAR.Windows.Office;

internal static class OfficeThumbnailExporter
{
    /// <summary>导出某页缩略图（0 基）。成功返回 PNG 字节，失败返回 null。</summary>
    public static byte[]? Export(object presentation, int index0Based, ThumbnailCache cache,
        string documentKey, int widthPx, int heightPx)
    {
        if (index0Based < 0) return null;
        string? tempPath = null;
        try
        {
            var dir = cache.DirectoryFor(documentKey);
            Directory.CreateDirectory(dir);
            tempPath = Path.Combine(dir, $"export-{index0Based:D4}-{Guid.NewGuid():N}.png");

            dynamic dyn = presentation;
            dynamic slides = dyn.Slides;
            dynamic slide = slides.Item(index0Based + 1); // COM 页码 1 基
            slide.Export(tempPath, "PNG", widthPx, heightPx);

            if (!File.Exists(tempPath)) return null;
            var bytes = File.ReadAllBytes(tempPath);
            return bytes.Length > 0 ? bytes : null;
        }
        catch (COMException) { return null; }
        catch (RuntimeBinderException) { return null; }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        finally
        {
            try
            {
                if (tempPath is not null && File.Exists(tempPath)) File.Delete(tempPath);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
