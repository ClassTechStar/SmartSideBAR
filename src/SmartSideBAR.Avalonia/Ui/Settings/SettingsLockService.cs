// 设置锁宿主（UI 层，方案 §8）。
// 纯策略在 Core（PinStore / PinLockPolicy），这里只做「配置 → 策略」的装配与锁定态判定。
using SmartSideBAR.Core.Configuration;
using SmartSideBAR.Core.Security;

namespace SmartSideBAR.Avalonia.Ui.Settings;

public sealed class SettingsLockService
{
    private readonly PinStore _store;
    private readonly TimeProvider _time;
    private int _consecutiveFailures;
    private DateTimeOffset? _lockUntil;
    private DateTimeOffset _lastActivity;

    public SettingsLockService(PinStore? store = null, TimeProvider? time = null)
    {
        _store = store ?? new PinStore();
        _time = time ?? TimeProvider.System;
        _lastActivity = _time.GetUtcNow();
    }

    /// <summary>是否已经设置过课堂 PIN（未设置时设置锁无从谈起）。</summary>
    public bool IsConfigured => _store.IsConfigured;

    /// <summary>
    /// 设置锁当前是否生效。条件：用户开启或管理员策略强制开启 + 已设置 PIN
    /// + （仍在锁定期内 或 解锁后超过空闲回落时间）。
    /// </summary>
    public bool IsLocked(SidekickConfig config)
    {
        if (!config.Security.SettingsLockEnabled && !config.Security.ForceEnabled) return false;
        if (!_store.IsConfigured) return false;

        var now = _time.GetUtcNow();
        if (_lockUntil is { } until && now < until) return true;
        return PolicyFor(config).ShouldRelock(_lastActivity, now);
    }

    /// <summary>尝试解锁。失败时 error 给出可读原因（含剩余锁定时间）。</summary>
    public bool TryUnlock(SidekickConfig config, string pin, out string? error)
    {
        var now = _time.GetUtcNow();
        if (_lockUntil is { } until && now < until)
        {
            error = $"设置已锁定，请 {Math.Ceiling((until - now).TotalSeconds)} 秒后再试";
            return false;
        }

        if (!_store.TryVerify(pin, out var storeError))
        {
            _consecutiveFailures++;
            var decision = PolicyFor(config).RegisterFailure(_consecutiveFailures, now);
            if (decision.Locked) _lockUntil = decision.LockUntil;
            error = string.IsNullOrWhiteSpace(storeError) ? "PIN 不正确" : storeError;
            return false;
        }

        _consecutiveFailures = 0;
        _lockUntil = null;
        _lastActivity = now;
        error = null;
        return true;
    }

    /// <summary>记录一次活动（解锁后 10 分钟无操作会回落锁定）。</summary>
    public void Touch() => _lastActivity = _time.GetUtcNow();

    /// <summary>剩余锁定秒数（未锁定为 0）。</summary>
    public double RemainingLockSeconds
    {
        get
        {
            if (_lockUntil is not { } until) return 0;
            var remain = (until - _time.GetUtcNow()).TotalSeconds;
            return remain > 0 ? remain : 0;
        }
    }

    private static PinLockPolicy PolicyFor(SidekickConfig config) => new()
    {
        MaxAttempts = Math.Max(1, config.Security.MaxAttempts),
        LockoutDuration = TimeSpan.FromSeconds(Math.Max(1, config.Security.LockoutSeconds)),
        IdleRelock = TimeSpan.FromMinutes(Math.Max(1, config.Security.IdleRelockMinutes)),
    };
}
