// 放映服务（Windows 层，方案 §5.1 / §5.3 / §5.4）。
// 把「窗口探测 → 状态机 → COM 控制器 → 令牌桶」串成一条链：
//   · 轮询探测放映窗口（500ms，与方案的去抖窗口同频）；
//   · 状态跃迁交给 Core 的 PresentationMonitor 判定（纯逻辑，可单测）；
//   · 翻页经 PageTurnGate 限流 —— 1 秒内只翻一页；
//   · 缩略图按批渲染，每批最多 N 张（避免 >80 页时卡住 UI）。
using Microsoft.Extensions.Logging;
using SmartSideBAR.Core.Presentation;

namespace SmartSideBAR.Windows.Presentation;

public interface IPresentationService
{
    PresentationState State { get; }
    PresentationCapabilities Capabilities { get; }
    int SlideCount { get; }
    int CurrentIndex { get; }
    PresentationFailure? LastFailure { get; }

    /// <summary>放映窗口句柄（键盘路由只在它有焦点时接管按键）。</summary>
    nint ShowWindowHandle { get; }

    void Start();
    void Stop();

    bool Next();
    bool Previous();
    bool Goto(int index);
    bool Black();
    bool White();
    bool TryGetThumbnail(int index, out byte[] png);

    event Action<PresentationState>? StateChanged;
}

public sealed class PresentationService : IPresentationService, IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);

    private readonly IPresentationWindowDetector _detector;
    private readonly PresentationMonitor _monitor;
    private readonly Office.OfficeControllerFactory _factory;
    private readonly PageTurnGate _gate;
    private readonly ThumbnailCache _cache;
    private readonly IReadOnlyList<string> _processNames;
    private readonly IReadOnlyList<string> _windowClasses;
    private readonly ILogger? _log;

    private Office.OfficePresentationController? _controller;
    private Timer? _timer;
    private string _fallbackKey = string.Empty;
    private string _documentKey = string.Empty;
    private bool _disposed;

    public PresentationService(
        IPresentationWindowDetector? detector = null,
        Office.OfficeControllerFactory? factory = null,
        TimeProvider? timeProvider = null,
        ThumbnailCache? cache = null,
        IReadOnlyList<string>? processNames = null,
        IReadOnlyList<string>? windowClasses = null,
        int pageTurnCooldownMs = 1000,
        int thumbnailWidthPx = 160,
        int thumbnailHeightPx = 90,
        ILogger<PresentationService>? log = null)
    {
        _detector = detector ?? new PresentationWindowDetector();
        _factory = factory ?? Office.OfficeControllerFactories.WithSize(thumbnailWidthPx, thumbnailHeightPx);
        _monitor = new PresentationMonitor();
        _gate = new PageTurnGate(timeProvider, TimeSpan.FromMilliseconds(Math.Max(100, pageTurnCooldownMs)));
        _cache = cache ?? new ThumbnailCache();
        _processNames = processNames ?? [];
        _windowClasses = windowClasses ?? [];
        _log = log;
        _monitor.StateChanged += state => StateChanged?.Invoke(state);
    }

    public event Action<PresentationState>? StateChanged;

    public PresentationState State => _monitor.State;
    public PresentationCapabilities Capabilities => _controller?.Capabilities ?? PresentationCapabilities.None;
    public int SlideCount => _controller?.SlideCount ?? 0;
    public int CurrentIndex => _controller?.CurrentIndex ?? -1;
    public PresentationFailure? LastFailure => _controller?.LastFailure;
    public nint ShowWindowHandle => _controller?.ShowWindowHandle ?? 0;

    public void Start()
    {
        if (_timer is not null || _disposed) return;
        _timer = new Timer(_ => Probe(), null, TimeSpan.Zero, PollInterval);
    }

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
        Detach();
    }

    /// <summary>一次探测：窗口在不在 → 状态机 → 绑定 / 解绑控制器。</summary>
    private void Probe()
    {
        try
        {
            var window = _detector.Find(_windowClasses, _processNames);
            if (window is null)
            {
                if (_monitor.Observe(new PresentationObservation(false, null, DateTimeOffset.UtcNow)))
                {
                    Detach();
                    _log?.LogInformation("[Presentation] 放映已结束");
                }
                return;
            }

            var changed = _monitor.Observe(
                new PresentationObservation(true, window.Value.ProcessName, DateTimeOffset.UtcNow));
            if (!changed && _monitor.State == PresentationState.ControllerReady) return;

            if (_monitor.State == PresentationState.SlideshowDetected || _monitor.State == PresentationState.ControllerReady)
            {
                Attach(window.Value);
            }
        }
        catch (Exception ex)
        {
            // 探测线程绝不能把异常抛出去 —— 一次失败不该拖垮整个服务
            _log?.LogWarning(ex, "[Presentation] 放映探测异常");
        }
    }

    private void Attach(PresentationWindowInfo window)
    {
        var key = window.ProcessName + "|" + window.ClassName;
        if (_controller is null || _fallbackKey != key)
        {
            _fallbackKey = key;
            _controller?.Dispose();
            _controller = _factory(_cache, key);
        }
        if (_controller.Attach())
        {
            _monitor.AttachController(_controller.Capabilities);
            _documentKey = _controller.DocumentKey;
            _log?.LogInformation("[Presentation] 已接入放映: {Process}", window.ProcessName);
            return;
        }

        // COM 说「没有放映」→ 刚才那个窗口是编辑窗口（误判）。
        // 按「没有放映」处理, 否则状态机会停在 SlideshowDetected 且能力集为空。
        _log?.LogDebug("[Presentation] 窗口 {Class} 不是放映窗口（COM 无放映会话）", window.ClassName);
        _monitor.Observe(new PresentationObservation(false, null, DateTimeOffset.UtcNow));
        Detach();
    }

    private void Detach()
    {
        if (_controller is null) return;
        _controller.Dispose();
        _controller = null;
        // 只清理本次演示文稿的缩略图（不同文档各自一份）
        if (!string.IsNullOrEmpty(_documentKey)) _cache.Clear(_documentKey);
        _documentKey = string.Empty;
        _monitor.DetachController();
        _gate.Reset();
    }

    public bool Next() => Turn(() => _controller?.Next() ?? false, "下一页");

    public bool Previous() => Turn(() => _controller?.Previous() ?? false, "上一页");

    /// <summary>翻页走令牌桶：1 秒窗口内只放行一次（按钮与键盘共用）。</summary>
    private bool Turn(Func<bool> action, string label)
    {
        if (!_gate.TryConsume()) return false;
        var ok = action();
        if (!ok) _log?.LogWarning("[Presentation] {Label}失败", label);
        return ok;
    }

    public bool Goto(int index) => _controller?.Goto(index) ?? false;

    public bool Black() => _controller?.Black() ?? false;

    public bool White() => _controller?.White() ?? false;

    public bool TryGetThumbnail(int index, out byte[] png)
    {
        png = [];
        if (_controller is null) return false;
        return _controller.TryGetThumbnail(index, out png);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }
}
