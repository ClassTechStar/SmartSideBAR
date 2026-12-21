// 冷启动分步计时（方案 §11）。
// 记录「配置 → 策略 → 窗口 → 钩子 → 放映探测 → 更新检查」各步骤耗时, 供启动日志与诊断页展示。
// 纯逻辑: 只计时, 不触发任何启动动作。
// 时间可测: 时间源走注入的 TimeProvider（未注入时用 TimeProvider.System）, 便于单测断言。
namespace SmartSideBAR.Core.Diagnostics;

/// <summary>启动步骤。</summary>
public enum StartupStage
{
    /// <summary>配置加载。</summary>
    Config,
    /// <summary>策略装配。</summary>
    Policy,
    /// <summary>窗口创建。</summary>
    Window,
    /// <summary>钩子注册。</summary>
    Hook,
    /// <summary>放映探测。</summary>
    PresentationProbe,
    /// <summary>更新检查。</summary>
    UpdateCheck,
}

/// <summary>一个步骤的耗时记录。</summary>
/// <param name="Stage">步骤。</param>
/// <param name="Duration">耗时。</param>
public sealed record StartupStep(StartupStage Stage, TimeSpan Duration);

/// <summary>
/// 启动时间线。
/// 同一阶段重复 Begin 的语义: 追加多条记录（不覆盖）—— 同一阶段可能真的跑了两遍
/// （如配置从策略层与用户层各读一次）, 覆盖会丢掉真实耗时, 追加则由调用方自行求和。
/// </summary>
public sealed class StartupTimeline
{
    private readonly TimeProvider _time;
    private readonly List<StartupStep> _steps = [];
    private readonly Lock _gate = new();

    /// <summary>构造时间线。</summary>
    /// <param name="timeProvider">时间源；null = TimeProvider.System。</param>
    public StartupTimeline(TimeProvider? timeProvider = null) => _time = timeProvider ?? TimeProvider.System;

    /// <summary>开始计时一个步骤；Dispose 时写入耗时。</summary>
    public IDisposable Begin(StartupStage stage)
    {
        var start = _time.GetUtcNow();
        return new StepScope(this, stage, start);
    }

    /// <summary>已记录的步骤（按开始顺序）。</summary>
    public IReadOnlyList<StartupStep> Steps
    {
        get { lock (_gate) return _steps.ToArray(); }
    }

    /// <summary>各步骤耗时之和。</summary>
    public TimeSpan Total
    {
        get
        {
            lock (_gate)
            {
                var total = TimeSpan.Zero;
                foreach (var step in _steps) total += step.Duration;
                return total;
            }
        }
    }

    /// <summary>耗时超过阈值的步骤（严格大于）。</summary>
    public IReadOnlyList<StartupStep> SlowSteps(TimeSpan threshold)
    {
        lock (_gate) return _steps.Where(s => s.Duration > threshold).ToArray();
    }

    /// <summary>中文摘要: 每步「阶段=耗时」, 慢步骤额外标注「慢」, 末尾给合计。</summary>
    public string Describe(TimeSpan threshold)
    {
        var steps = Steps;
        if (steps.Count == 0) return "启动耗时: 无记录";

        var parts = steps.Select(s =>
            $"{StageName(s.Stage)}={Format(s.Duration)}{(s.Duration > threshold ? "（慢）" : string.Empty)}");
        return $"启动耗时: {string.Join("、", parts)}；合计={Format(Total)}";
    }

    private void Record(StartupStage stage, TimeSpan duration)
    {
        var value = duration < TimeSpan.Zero ? TimeSpan.Zero : duration;
        lock (_gate) _steps.Add(new StartupStep(stage, value));
    }

    private static string StageName(StartupStage stage) => stage switch
    {
        StartupStage.Config => "配置",
        StartupStage.Policy => "策略",
        StartupStage.Window => "窗口",
        StartupStage.Hook => "钩子",
        StartupStage.PresentationProbe => "放映探测",
        StartupStage.UpdateCheck => "更新检查",
        _ => stage.ToString(),
    };

    private static string Format(TimeSpan duration) => duration < TimeSpan.FromSeconds(1)
        ? $"{duration.TotalMilliseconds:0}ms"
        : $"{duration.TotalSeconds:0.0}s";

    /// <summary>计时句柄: Dispose 时把耗时写回时间线, 重复 Dispose 只记一次。</summary>
    private sealed class StepScope(StartupTimeline owner, StartupStage stage, DateTimeOffset start) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            owner.Record(stage, owner._time.GetUtcNow() - start);
        }
    }
}
