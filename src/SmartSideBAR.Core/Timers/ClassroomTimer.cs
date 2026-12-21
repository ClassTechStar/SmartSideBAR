// 课堂计时器状态机（S1）。纯逻辑：时间由调用方传入，便于单测。
// 支持倒计时/正计时、暂停恢复、到点只触发一次（edge），进度 0..1。
namespace SmartSideBAR.Core.Timers;

public enum TimerMode
{
    Countdown,
    CountUp,
}

public enum TimerState
{
    Idle,
    Running,
    Paused,
    Finished,
}

public readonly record struct TimerSnapshot(
    TimerMode Mode,
    TimerState State,
    TimeSpan Elapsed,
    TimeSpan Remaining,
    double Progress)
{
    public bool IsFinished => State == TimerState.Finished;
    public bool IsRunning => State == TimerState.Running;
}

public sealed class ClassroomTimer
{
    private DateTimeOffset? _startedAt;
    private TimeSpan _accumulated;
    private bool _finishRaised;

    public TimerMode Mode { get; private set; } = TimerMode.Countdown;
    public TimeSpan Target { get; private set; } = TimeSpan.FromMinutes(5);
    public TimerState State { get; private set; } = TimerState.Idle;

    /// <summary>配置计时目标（会重置为 Idle）。正计时模式下 Target 仅用于进度条刻度。</summary>
    public void Configure(TimeSpan target, TimerMode mode = TimerMode.Countdown)
    {
        Target = target < TimeSpan.Zero ? TimeSpan.Zero : target;
        Mode = mode;
        State = TimerState.Idle;
        _accumulated = TimeSpan.Zero;
        _startedAt = null;
        _finishRaised = false;
    }

    /// <summary>开始（从 Idle 或 Paused 进入 Running）。</summary>
    public void Start(DateTimeOffset now)
    {
        if (State is TimerState.Running or TimerState.Finished) return;
        _startedAt = now;
        State = TimerState.Running;
    }

    /// <summary>暂停（累计已用时间）。</summary>
    public void Pause(DateTimeOffset now)
    {
        if (State != TimerState.Running) return;
        _accumulated += now - _startedAt!.Value;
        _startedAt = null;
        State = TimerState.Paused;
    }

    /// <summary>重置为 Idle（保留目标与模式）。</summary>
    public void Reset()
    {
        State = TimerState.Idle;
        _accumulated = TimeSpan.Zero;
        _startedAt = null;
        _finishRaised = false;
    }

    public TimeSpan ElapsedAt(DateTimeOffset now)
    {
        if (State == TimerState.Running && _startedAt is { } started)
            return _accumulated + (now - started);
        return _accumulated;
    }

    public TimerSnapshot SnapshotAt(DateTimeOffset now)
    {
        var elapsed = ElapsedAt(now);
        var remaining = Mode == TimerMode.Countdown
            ? (elapsed >= Target ? TimeSpan.Zero : Target - elapsed)
            : TimeSpan.Zero;
        var progress = Target > TimeSpan.Zero
            ? Math.Clamp(elapsed.TotalMilliseconds / Target.TotalMilliseconds, 0, 1)
            : 0;
        return new TimerSnapshot(Mode, State, elapsed, remaining, progress);
    }

    /// <summary>
    /// 推进并返回本次是否「刚刚到点」（倒计时到 Target）。
    /// 仅首次跨越返回 true；之后状态为 Finished，不再重复触发。
    /// </summary>
    public bool Tick(DateTimeOffset now)
    {
        if (State != TimerState.Running) return false;
        if (Mode != TimerMode.Countdown) return false;
        if (ElapsedAt(now) < Target) return false;

        State = TimerState.Finished;
        _accumulated = Target;
        _startedAt = null;
        if (_finishRaised) return false;
        _finishRaised = true;
        return true;
    }
}
