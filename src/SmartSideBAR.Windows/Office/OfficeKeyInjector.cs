// 向放映窗口投递按键（Windows 层，方案 §5.2 的 Black / White）。
// PowerPoint 的"黑屏 / 白屏"没有 COM 接口（SlideShowView.State 只读），
// 官方行为等价于放映中按 B / W —— 这里用 PostMessage 投递按键消息，
// 不抢焦点（不调用 SetForegroundWindow），符合 §4.2「不抢焦点」。
using System.Runtime.InteropServices;

namespace SmartSideBAR.Windows.Office;

internal static class OfficeKeyInjector
{
    private const uint WM_KEYDOWN = 0x0100;
    private const uint WM_KEYUP = 0x0101;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessage(nint hWnd, uint msg, nint wParam, nint lParam);

    /// <summary>向窗口投递一次按键（down + up）。窗口无效返回 false。</summary>
    public static bool Send(nint hWnd, char key)
    {
        if (hWnd == 0) return false;
        try
        {
            var vk = (nint)char.ToUpperInvariant(key);
            var down = PostMessage(hWnd, WM_KEYDOWN, vk, 1);
            var up = PostMessage(hWnd, WM_KEYUP, vk, 1);
            return down || up;
        }
        catch (DllNotFoundException) { return false; }
        catch (EntryPointNotFoundException) { return false; }
    }
}
