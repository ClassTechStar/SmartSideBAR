// 放映状态机（方案 §5.1）：Idle → SlideshowDetected → ControllerReady → Ended。
// 纯逻辑：Windows 层把「窗口是否可见」的观察喂进来，状态跃迁在这里判定，便于单测。
// 去抖策略：
//   · 进入放映立即跃迁 —— 检测延迟直接决定可用性，不值得压 500ms；
//   · 离开放映需连续 500ms 不可见才判结束 —— 放映切换 / 窗口闪断不该误判。
namespace SmartSideBAR.Core.Presentation;

public enum PresentationState
{
    Idle,
    SlideshowDetected,
    ControllerReady,
    Ended,
}

/// <summary>一次观察：放映窗口是否可见 + 所属进程名。</summary>
public readonly record struct PresentationObservation(bool SlideshowVisible, string? ProcessName, DateTimeOffset At);

public sealed class PresentationMonitor
{
    public const int DefaultDebounceMs = 500;

    private readonly int _debounceMs;
    private readonly object _gate = new();
    private DateTimeOffset? _notVisibleSince;

    public PresentationMonitor(int debounceMs = DefaultDebounceMs)
        => _debounceMs = Math.Max(0, debounceMs);

    public PresentationState State { get; private set; } = PresentationState.Idle;

    /// <summary>检测到的演示软件进程名（小写）。</summary>
    public string? ProcessName { get; private set; }

    /// <summary>已连接控制器的能力集。</summary>
    public PresentationCapabilities Capabilities { get; private set; } = PresentationCapabilities.None;

    /// <summary>状态跃迁事件（供通知中心 / 工作区切换订阅）。</summary>
    public event Action<PresentationState>? StateChanged;

    /// <summary>喂一次观察。返回 true 表示发生了状态跃迁。</summary>
    public bool Observe(PresentationObservation observation)
    {
        PresentationState? next = null;
        lock (_gate)
        {
            if (observation.SlideshowVisible)
            {
                _notVisibleSince = null;
                ProcessName = observation.ProcessName;
                if (State is PresentationState.Idle or PresentationState.Ended)
                    next = PresentationState.SlideshowDetected;
            }
            else
            {
                _notVisibleSince ??= observation.At;
                if (observation.At - _notVisibleSince.Value >= TimeSpan.FromMilliseconds(_debounceMs))
                {
                    _notVisibleSince = null;
                    if (State is PresentationState.SlideshowDetected or PresentationState.ControllerReady)
                        next = PresentationState.Ended;
                }
            }
        }
        if (next is null) return false;
        State = next.Value;
        StateChanged?.Invoke(State);
        return true;
    }

    /// <summary>控制器就绪：跃迁到 ControllerReady。返回 true 表示发生了跃迁。</summary>
    public bool AttachController(PresentationCapabilities capabilities)
    {
        PresentationState? next = null;
        lock (_gate)
        {
            Capabilities = capabilities;
            if (State == PresentationState.SlideshowDetected) next = PresentationState.ControllerReady;
        }
        if (next is null) return false;
        State = next.Value;
        StateChanged?.Invoke(State);
        return true;
    }

    /// <summary>控制器失效：退回 SlideshowDetected（能力集清空）。</summary>
    public void DetachController()
    {
        PresentationState? next = null;
        lock (_gate)
        {
            Capabilities = PresentationCapabilities.None;
            if (State == PresentationState.ControllerReady) next = PresentationState.SlideshowDetected;
        }
        if (next is null) return;
        State = next.Value;
        StateChanged?.Invoke(State);
    }

    /// <summary>回到空闲（文档关闭 / 放映结束）。</summary>
    public void Reset()
    {
        PresentationState? next = null;
        lock (_gate)
        {
            _notVisibleSince = null;
            ProcessName = null;
            Capabilities = PresentationCapabilities.None;
            if (State != PresentationState.Idle) next = PresentationState.Idle;
        }
        if (next is null) return;
        State = next.Value;
        StateChanged?.Invoke(State);
    }
}
