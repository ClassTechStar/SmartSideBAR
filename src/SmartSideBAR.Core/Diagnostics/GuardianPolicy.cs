// 外部看门狗策略（S5）：决定「主程序退出后是否该拉起」。
// 纯逻辑：退出码 / 重启时间窗 / 次数 / 安全模式标记都可由调用方注入，便于单测。
// 规则（方案 §7.1）：
//   - 正常退出（exitCode == 0）→ 不重启；
//   - 1 小时内最多 3 次；超过则停止（防风暴）；
//   - 第 2 次重启带安全模式（--safe）；
//   - 两次重启间至少等 5 秒。
namespace SmartSideBAR.Core.Diagnostics;

public sealed record GuardianDecision(bool Restart, bool SafeMode, string Reason);

public sealed class GuardianPolicy
{
    public int MaxRestartsPerHour { get; init; } = 3;
    public TimeSpan RestartDelay { get; init; } = TimeSpan.FromSeconds(5);
    public TimeSpan Window { get; init; } = TimeSpan.FromHours(1);

    /// <summary>根据退出码与历史重启时刻给出决定（不修改 restarts，由调用方记录）。</summary>
    public GuardianDecision Decide(int exitCode, DateTimeOffset now, IReadOnlyList<DateTimeOffset> restarts)
    {
        if (exitCode == 0)
            return new GuardianDecision(false, false, "正常退出，不拉起");

        var recent = restarts.Where(t => now - t < Window).ToArray();
        if (recent.Length >= MaxRestartsPerHour)
            return new GuardianDecision(false, false, $"{Window.TotalMinutes:0} 分钟内已重启 {recent.Length} 次，停止自动拉起");

        // 第 2 次拉起（已有 1 次记录）进入安全模式
        var safeMode = recent.Length == 1;
        return new GuardianDecision(true, safeMode, safeMode ? "第 2 次拉起：使用安全模式" : "异常退出，准备拉起");
    }

    /// <summary>两次重启的最小间隔是否已满足。</summary>
    public bool DelayElapsed(DateTimeOffset lastRestartOrExit, DateTimeOffset now)
        => now - lastRestartOrExit >= RestartDelay;
}
