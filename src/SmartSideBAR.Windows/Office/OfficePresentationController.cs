// Office / WPS 放映控制器（Windows 层，方案 §5.2）。
//
// 权限边界（§4.3 最小权限 COM）：只读「幻灯片总数 / 当前页」，只调
// Next / Previous / GotoSlide / 黑屏 / 白屏 / Slide.Export —— 不读写文档内容。
//
// 兼容策略：PowerPoint 与 WPS 的对象模型基本一致，先试 COM（ProgID 依次尝试），
// 失败 N 次后由 PresentationCapabilityTracker 降级为「仅翻页」。
// 所有失败都转成 PresentationFailure（三段式提示），不把 COM 异常抛到 UI。
using System.Runtime.InteropServices;
using Microsoft.CSharp.RuntimeBinder;
using SmartSideBAR.Core.Presentation;

namespace SmartSideBAR.Windows.Office;

/// <summary>候选 ProgID 顺序：先 PowerPoint，后 WPS 演示。</summary>
public static class OfficeProgIds
{
    public static readonly IReadOnlyList<string> Default =
        ["PowerPoint.Application", "KWPP.Application", "WPP.Application"];
}

public sealed class OfficePresentationController : IPresentationController, IPresentationDiagnostics, IDisposable
{
    private readonly IReadOnlyList<string> _progIds;
    private readonly ThumbnailCache _cache;
    private readonly string _fallbackKey;
    private readonly int _thumbWidth;
    private readonly int _thumbHeight;
    private readonly PresentationCapabilityTracker _tracker = new();
    /// <summary>COM 访问串行化：缩略图导出在后台线程跑，不能与翻页并发。</summary>
    private readonly object _comGate = new();

    private object? _app;
    private object? _presentation;
    private object? _view;
    private nint _showWindow;
    private PresentationFailure? _lastFailure;

    public OfficePresentationController(
        IReadOnlyList<string>? progIds = null,
        ThumbnailCache? cache = null,
        string? documentKey = null,
        int thumbnailWidthPx = 160,
        int thumbnailHeightPx = 90)
    {
        _progIds = progIds is { Count: > 0 } ? progIds : OfficeProgIds.Default;
        _cache = cache ?? new ThumbnailCache();
        _fallbackKey = documentKey ?? string.Empty;
        _thumbWidth = Math.Max(32, thumbnailWidthPx);
        _thumbHeight = Math.Max(18, thumbnailHeightPx);
    }

    public PresentationCapabilities Capabilities => _tracker.Capabilities;

    public int SlideCount { get; private set; }

    public int CurrentIndex { get; private set; } = -1;

    public PresentationFailure? LastFailure => _lastFailure;

    /// <summary>
    /// 缓存键：优先用演示文稿自身的完整路径（不同文档不共用缩略图缓存），
    /// 拿不到路径时回落到构造时给的进程/窗口类键。
    /// </summary>
    public string DocumentKey { get; private set; } = string.Empty;

    /// <summary>放映窗口句柄（供 UI / 键盘路由判断焦点归属）。</summary>
    public nint ShowWindowHandle => _showWindow;

    public bool IsAttached => _view is not null;

    /// <summary>
    /// 尝试绑定到「正在放映」的实例。返回 false 表示没有放映中的演示软件。
    /// 绑定成功会刷新能力集。
    /// </summary>
    /// <summary>
    /// 放映联动自检（方案 §12 CheckCOM）：不改任何状态，只回答「能不能连上、会不会降级」。
    /// </summary>
    public PresentationAvailability Check(out string detail)
    {
        foreach (var progId in _progIds)
        {
            var instances = RunningObjectTable.Enumerate(progId);
            if (instances.Count == 0) continue;
            if (progId.Contains("POWERPOINT", StringComparison.OrdinalIgnoreCase))
            {
                detail = "Office 可用";
                return PresentationAvailability.Office;
            }
            detail = "WPS 已连接 —— 能力探测失败时会降级为仅翻页";
            return PresentationAvailability.WpsDegraded;
        }
        detail = "未检测到演示软件（PowerPoint / WPS）";
        return PresentationAvailability.Unavailable;
    }

    public bool Attach()
    {
        Release();
        lock (_comGate)
        {
            foreach (var progId in _progIds)
            {
                foreach (var app in RunningObjectTable.Enumerate(progId))
                {
                    if (!TryBind(app)) continue;
                    _app = app;
                    _tracker.SetCapabilities(ComputeCapabilities());
                    _lastFailure = null;
                    return true;
                }
            }
        }
        _lastFailure = new PresentationFailure(
            "未检测到放映",
            "没有找到正在放映的 PowerPoint 或 WPS 演示",
            "请先在演示软件中按 F5 开始放映，再点击放映控制面板");
        return false;
    }

    private bool TryBind(object app)
    {
        object? presentation = null;
        object? view = null;
        nint showWindow = 0;
        var slideCount = 0;
        var currentIndex = -1;
        try
        {
            dynamic dyn = app;
            dynamic presentations = dyn.Presentations;
            var count = (int)presentations.Count;
            for (var i = 1; i <= count; i++)
            {
                dynamic candidate = presentations.Item(i);
                dynamic showWindows = candidate.SlideShowWindows;
                if ((int)showWindows.Count <= 0) continue;

                dynamic showWindowObj = showWindows.Item(1);
                dynamic candidateView = showWindowObj.View;
                presentation = (object?)candidate;
                view = (object?)candidateView;
                try { showWindow = (nint)(long)showWindowObj.HWND; } catch (COMException) { showWindow = 0; }
                slideCount = (int)candidate.Slides.Count;
                currentIndex = Math.Max(0, (int)candidateView.CurrentShowPosition - 1);
                break;
            }
        }
        catch (COMException)
        {
            return false;
        }
        catch (RuntimeBinderException)
        {
            return false;
        }

        if (presentation is null || view is null) return false;
        _presentation = presentation;
        _view = view;
        _showWindow = showWindow;
        SlideCount = slideCount;
        CurrentIndex = currentIndex;
        DocumentKey = ResolveDocumentKey(presentation);
        return true;
    }

    /// <summary>取演示文稿的完整路径作为缓存键（不同文档不共用缩略图缓存）。</summary>
    private string ResolveDocumentKey(object presentation)
    {
        try
        {
            dynamic dyn = presentation;
            var fullName = dyn.FullName as string;
            if (!string.IsNullOrWhiteSpace(fullName)) return fullName;
        }
        catch (COMException) { }
        catch (RuntimeBinderException) { }
        return _fallbackKey;
    }

    private PresentationCapabilities ComputeCapabilities()
    {
        if (_view is null) return PresentationCapabilities.None;
        var caps = PresentationCapabilities.Next | PresentationCapabilities.Previous;
        if (SlideCount > 0)
            caps |= PresentationCapabilities.Goto | PresentationCapabilities.SlideCount | PresentationCapabilities.FirstLast;
        if (_showWindow != 0) caps |= PresentationCapabilities.Black | PresentationCapabilities.White;
        caps |= PresentationCapabilities.Thumbnails;
        return caps;
    }

    public bool Next() => Invoke(() => { dynamic v = _view!; v.Next(); }, "下一页");

    public bool Previous() => Invoke(() => { dynamic v = _view!; v.Previous(); }, "上一页");

    public bool Goto(int index)
    {
        if (index < 0 || (SlideCount > 0 && index >= SlideCount))
        {
            _lastFailure = new PresentationFailure(
                "无法跳转",
                $"页码超出范围（当前共 {Math.Max(SlideCount, 0)} 页）",
                "请选择范围内的页码");
            return false;
        }
        // COM 页码 1 基；动画效果 0 = 无动画（立即切换，课堂节奏更跟手）
        return Invoke(() => { dynamic v = _view!; v.GotoSlide(index + 1, 0); }, "跳转到指定页");
    }

    public bool Black() => SendScreenKey('B', "黑屏");

    public bool White() => SendScreenKey('W', "白屏");

    private bool SendScreenKey(char key, string label)
    {
        if (_showWindow == 0)
        {
            _lastFailure = new PresentationFailure(
                $"{label}失败",
                "没有拿到放映窗口句柄",
                "请重新开始放映后再试");
            return false;
        }
        if (!OfficeKeyInjector.Send(_showWindow, key))
        {
            _lastFailure = new PresentationFailure(
                $"{label}失败",
                "放映窗口没有接受按键消息",
                "请改用演示软件自带的黑屏快捷键");
            return false;
        }
        return true;
    }

    public bool TryGetThumbnail(int index, out byte[] png)
    {
        png = [];
        if (_presentation is null || index < 0) return false;

        var key = DocumentKey;
        if (_cache.TryRead(key, index, out png)) return true;

        byte[]? bytes;
        lock (_comGate)
        {
            bytes = OfficeThumbnailExporter.Export(
                _presentation, index, _cache, key, _thumbWidth, _thumbHeight);
        }
        if (bytes is null)
        {
            png = [];
            _lastFailure = new PresentationFailure(
                "缩略图不可预览",
                $"第 {index + 1} 页导出失败（可能处于只读 / 受保护视图）",
                "该页将显示为占位图，其余页不受影响");
            return false;
        }
        png = bytes;
        _cache.Write(key, index, bytes);
        return true;
    }

    /// <summary>执行一个 COM 调用；异常一律转成三段式提示，不外抛。</summary>
    private bool Invoke(Action action, string label)
    {
        if (_view is null)
        {
            _lastFailure = new PresentationFailure(
                $"{label}失败",
                "当前没有可用的放映控制器",
                "请确认演示软件正在放映后重试");
            return false;
        }
        try
        {
            lock (_comGate) action();
            _tracker.RecordSuccess();
            _lastFailure = null;
            RefreshPosition();
            return true;
        }
        catch (COMException ex)
        {
            _tracker.RecordFailure();
            _lastFailure = new PresentationFailure(
                $"{label}失败",
                $"演示软件拒绝了操作（{ex.HResult}）",
                "请确认仍在放映中；若反复失败请重启演示软件");
            return false;
        }
        catch (RuntimeBinderException)
        {
            _tracker.RecordFailure();
            _lastFailure = new PresentationFailure(
                $"{label}失败",
                "当前演示软件不支持该操作",
                "该功能会降级为仅支持翻页");
            return false;
        }
    }

    /// <summary>翻页后同步当前页（COM 侧读 CurrentShowPosition）。</summary>
    private void RefreshPosition()
    {
        try
        {
            dynamic v = _view!;
            CurrentIndex = Math.Max(0, (int)v.CurrentShowPosition - 1);
        }
        catch (COMException) { }
        catch (RuntimeBinderException) { }
    }

    public void Dispose() => Release();

    private void Release()
    {
        lock (_comGate)
        {
            _view = null;
            _presentation = null;
            _app = null;
            _showWindow = 0;
            SlideCount = 0;
            CurrentIndex = -1;
            DocumentKey = string.Empty;
        }
    }
}
