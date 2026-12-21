// 课堂设置锁策略（方案 §8 / §14）：错误次数锁定 + 空闲自动回落锁定。
// 纯逻辑：所有时间点由调用方注入, Core 内不读系统时钟, 便于单测。
namespace SmartSideBAR.Core.Security;

/// <summary>一次失败登记的结果: 是否锁定、锁定到什么时候、可读原因。</summary>
public sealed record PinLockDecision(bool Locked, DateTimeOffset? LockUntil, string Reason);

/// <summary>
/// 课堂设置锁的锁定策略。
/// 默认: 连错 <see cref="MaxAttempts"/> 次锁定 <see cref="LockoutDuration"/>; 空闲 <see cref="IdleRelock"/> 后回落锁定。
/// </summary>
public sealed class PinLockPolicy
{
    /// <summary>触发锁定的连续失败次数上限 (默认 5)。</summary>
    public int MaxAttempts { get; init; } = 5;

    /// <summary>锁定时长 (默认 60 秒)。</summary>
    public TimeSpan LockoutDuration { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>空闲多久后需要重新输入 PIN (默认 10 分钟)。</summary>
    public TimeSpan IdleRelock { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// 登记一次失败。未达阈值返回未锁定; 达到阈值返回锁定与 LockUntil = now + LockoutDuration。
    /// 该方法不修改任何状态, 由调用方自己累计失败次数。
    /// </summary>
    public PinLockDecision RegisterFailure(int consecutiveFailures, DateTimeOffset now)
    {
        var threshold = MaxAttempts < 1 ? 1 : MaxAttempts;
        if (consecutiveFailures < threshold)
        {
            var remain = threshold - consecutiveFailures;
            return new PinLockDecision(false, null, $"PIN 错误，还可尝试 {remain} 次");
        }

        var lockUntil = now.Add(LockoutDuration);
        return new PinLockDecision(true, lockUntil,
            $"连续 {consecutiveFailures} 次 PIN 错误，锁定 {LockoutDuration.TotalSeconds:0} 秒");
    }

    /// <summary>超过 <see cref="IdleRelock"/> 未活动则应回落锁定。</summary>
    public bool ShouldRelock(DateTimeOffset lastActivity, DateTimeOffset now)
        => now - lastActivity >= IdleRelock;

    /// <summary>锁定未到期为 true; <paramref name="lockUntil"/> 为 null 表示未锁定。</summary>
    public bool IsLocked(DateTimeOffset now, DateTimeOffset? lockUntil)
        => lockUntil is not null && now < lockUntil.Value;
}
