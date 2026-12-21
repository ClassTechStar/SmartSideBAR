// 放映窗口探测（Windows 层，方案 §5.1）。
// 枚举顶层窗口 → 取窗口类名 + 所属进程名 → 交给 Core 的 PresentationCatalog 判定。
// 只读：不改窗口、不抢焦点。
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using SmartSideBAR.Core.Presentation;

namespace SmartSideBAR.Windows.Presentation;

public readonly record struct PresentationWindowInfo(
    nint Handle,
    string ClassName,
    string ProcessName,
    string Title);

public interface IPresentationWindowDetector
{
    /// <summary>找出当前存在的放映窗口；没有返回 null。</summary>
    PresentationWindowInfo? Find(IReadOnlyList<string>? extraClasses = null, IReadOnlyList<string>? extraProcesses = null);
}

public sealed class PresentationWindowDetector : IPresentationWindowDetector
{
    private const int MaxWindows = 512;

    private delegate bool EnumWindowsProc(nint hWnd, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, nint lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint hWnd, StringBuilder buffer, int maxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint hWnd, StringBuilder buffer, int maxCount);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hWnd, out uint processId);

    public PresentationWindowInfo? Find(
        IReadOnlyList<string>? extraClasses = null, IReadOnlyList<string>? extraProcesses = null)
    {
        PresentationWindowInfo? found = null;
        var count = 0;
        EnumWindows((hWnd, _) =>
        {
            count++;
            if (count > MaxWindows) return false;
            if (!IsWindowVisible(hWnd)) return true;

            var className = ReadClassName(hWnd);
            var processName = ReadProcessName(hWnd);
            if (!PresentationCatalog.IsSlideshowWindow(className, processName, extraClasses, extraProcesses))
                return true;

            found = new PresentationWindowInfo(hWnd, className, processName, ReadTitle(hWnd));
            return false; // 找到一个即可
        }, 0);
        return found;
    }

    private static string ReadClassName(nint hWnd)
    {
        var buffer = new StringBuilder(256);
        var length = GetClassName(hWnd, buffer, buffer.Capacity);
        return length > 0 ? buffer.ToString() : string.Empty;
    }

    private static string ReadTitle(nint hWnd)
    {
        var buffer = new StringBuilder(512);
        var length = GetWindowText(hWnd, buffer, buffer.Capacity);
        return length > 0 ? buffer.ToString() : string.Empty;
    }

    private static string ReadProcessName(nint hWnd)
    {
        try
        {
            GetWindowThreadProcessId(hWnd, out var pid);
            if (pid == 0) return string.Empty;
            using var process = Process.GetProcessById((int)pid);
            return process.ProcessName;
        }
        catch (ArgumentException) { return string.Empty; }
        catch (InvalidOperationException) { return string.Empty; }
    }
}
