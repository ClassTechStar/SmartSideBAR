// 课堂计时器的共享宿主（S1）：面板与独立计时窗共用同一个 ClassroomTimer，
// 避免"关掉面板计时就没了"。Tick 由任一 UI 定时器驱动，到点只在这里广播一次。
using SmartSideBAR.Avalonia.Ui;
using SmartSideBAR.Core.Timers;

namespace SmartSideBAR.Avalonia.Ui;

internal static class TimerHost
{
    public static ClassroomTimer Timer { get; } = new();

    public static TimerMode Mode => Timer.Mode;
    public static TimeSpan Target => Timer.Target;

    /// <summary>状态或显示刷新时触发（面板/独立窗订阅）。</summary>
    public static event Action? Changed;

    public static TimerSnapshot Snapshot() => Timer.SnapshotAt(DateTimeOffset.Now);

    public static void Configure(TimeSpan target, TimerMode mode)
    {
        Timer.Configure(target, mode);
        Changed?.Invoke();
    }

    public static void Start() { Timer.Start(DateTimeOffset.Now); Changed?.Invoke(); }
    public static void Pause() { Timer.Pause(DateTimeOffset.Now); Changed?.Invoke(); }
    public static void Reset() { Timer.Reset(); Changed?.Invoke(); }

    /// <summary>推进计时；到点时弹一条通知（全应用只触发一次）。</summary>
    public static void Tick()
    {
        var now = DateTimeOffset.Now;
        if (!Timer.Tick(now)) return;
        Changed?.Invoke();
        ToastService.Instance.Show("课堂计时结束", "success");
        NotificationCenter.Instance.Push("课堂计时结束", "success");
    }

    public static void RaiseChanged() => Changed?.Invoke();
}
