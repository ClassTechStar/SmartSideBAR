// 第二轮优化（方案 §5 / §7）的测试假件：放映服务与固定项启动器。
using SmartSideBAR.Core.Actions;
using SmartSideBAR.Core.Presentation;
using SmartSideBAR.Windows.Presentation;
using SmartSideBAR.Windows.Shell;

namespace SmartSideBAR.Avalonia.Tests;

/// <summary>假放映服务：可注入状态 / 能力，记录被调用的动作。</summary>
internal sealed class FakePresentationService : IPresentationService
{
    private Action<PresentationState>? _stateChanged;

    public PresentationState State { get; set; } = PresentationState.Idle;
    public PresentationCapabilities Capabilities { get; set; } = PresentationCapabilities.None;
    public int SlideCount { get; set; }
    public int CurrentIndex { get; set; } = -1;
    public PresentationFailure? LastFailure { get; set; }
    public nint ShowWindowHandle => 0;

    /// <summary>记录调用过的动作名（next / previous / goto / black / white）。</summary>
    public List<string> Calls { get; } = [];

    public event Action<PresentationState>? StateChanged
    {
        add => _stateChanged += value;
        remove => _stateChanged -= value;
    }

    public void RaiseState(PresentationState state)
    {
        State = state;
        _stateChanged?.Invoke(state);
    }

    public void Start() { }
    public void Stop() { }

    public bool Next() { Calls.Add("next"); return true; }
    public bool Previous() { Calls.Add("previous"); return true; }
    public bool Goto(int index) { Calls.Add("goto:" + index); return true; }
    public bool Black() { Calls.Add("black"); return true; }
    public bool White() { Calls.Add("white"); return true; }

    public bool TryGetThumbnail(int index, out byte[] png)
    {
        png = [];
        return false;
    }
}

/// <summary>假固定项启动器：只记录，不真的启动任何程序。</summary>
internal sealed class FakePinnedItemLauncher : IPinnedItemLauncher
{
    public List<PinnedItemDefinition> Launched { get; } = [];

    public PinnedLaunchResult Launch(PinnedItemDefinition item)
    {
        Launched.Add(item);
        return PinnedLaunchResult.Success();
    }
}
