// 课堂设置锁（方案 §8）。PIN 只存盐 + 哈希，绝不落明文。
namespace SmartSideBAR.Core.Configuration;

public sealed record SecurityConfig
{
    /// <summary>设置锁是否启用（用户自己开或管理员策略强制开）。</summary>
    public bool SettingsLockEnabled { get; init; }

    /// <summary>管理员策略强制启用（策略层优先于用户 PIN 设置）。</summary>
    public bool ForceEnabled { get; init; }

    /// <summary>连续失败多少次后锁定。</summary>
    public int MaxAttempts { get; init; } = 5;

    /// <summary>锁定时长 (秒)。</summary>
    public int LockoutSeconds { get; init; } = 60;

    /// <summary>解锁后无操作多少分钟自动回落锁定。</summary>
    public int IdleRelockMinutes { get; init; } = 10;

    /// <summary>PBKDF2 迭代次数（10 万次）。</summary>
    public int Pbkdf2Iterations { get; init; } = 100_000;
}
