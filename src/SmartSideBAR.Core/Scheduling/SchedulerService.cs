// TimeProvider 可测调度 (方案 §6.10)
// 行为基线 = v1.2.0 scheduler.ts: once 触发即移除 / interval 顺延 / hourly 对齐整点 / 贪睡 /
// C1 变更检测落盘。启动时过期周期提醒不补触发, 直接推进到未来槽位 (方案要求)。
using Microsoft.Extensions.Logging;
using SmartSideBAR.Core.Configuration;
using SmartSideBAR.Core.Messaging;

namespace SmartSideBAR.Core.Scheduling;

public sealed record ReminderDue(string Id, ReminderKind Kind, string? Note, long DueAtEpochMs);

public sealed class SchedulerService(
    ConfigService config,
    IEventBus bus,
    TimeProvider time,
    ILogger<SchedulerService>? log = null) : IDisposable
{
    private const long OnceExpireGraceMs = 3_600_000; // 与 v1.2.0 一致: 过期 >1h 的 once 启动时清理

    private readonly Lock _gate = new();
    private ITimer? _timer;
    private List<Reminder> _reminders = [];
    // 导入/外部写入 reminders 后由配置通知置位, 下一次 tick 以配置为准重载。
    // 不在通知回调里直接取锁: ConfigService.Set 持有自己的锁回调进来,
    // 而调度线程持有 _gate 时又会去取配置锁, 直接同步重载会形成反向锁序。
    private volatile bool _reloadPending;

    public void Start()
    {
        lock (_gate)
        {
            if (_timer is not null) return;
            _reminders = [.. config.Current.Reminders];

            var now = NowMs();
            var changed = false;

            // once 过期 >1h → 清理不触发 (v1.2.0 语义); ≤1h → 保留, 由 tick 补触发一次。
            // 带重复规则的一次性提醒不能清: 它应按 Recurrence 顺延到下一次。
            var expired = _reminders
                .Where(r => r.Kind == ReminderKind.Once && r.SnoozedUntil is null
                    && Recurrence.Parse(r.Recurrence) is null
                    && now - r.At > OnceExpireGraceMs)
                .ToList();
            if (expired.Count > 0)
            {
                _reminders.RemoveAll(expired.Contains);
                changed = true;
                log?.LogInformation("[Scheduler] 清理 {Count} 条过期 once 提醒", expired.Count);
            }

            // 方案 §6.10: 过期提醒启动时不补触发, 直接推进到下一个未来槽位
            foreach (var r in _reminders.ToArray()) // 快照遍历: 循环体内会原位替换元素
            {
                if (EffectiveAt(r) > now) continue;
                if (r.Kind == ReminderKind.Once)
                {
                    // 重复日程: 顺延到下一次；普通 once 交给 tick 补触发/清理
                    if (TryAdvanceRecurring(r, now, out var recurring))
                    {
                        var idx = _reminders.IndexOf(r);
                        _reminders[idx] = recurring;
                        changed = true;
                        log?.LogInformation("[Scheduler] 重复提醒启动追赶: {Id} → {At}", r.Id, recurring.At);
                    }
                    continue;
                }
                var advanced = r with { At = NextSlotAfter(r, now), SnoozedUntil = null };
                var index = _reminders.IndexOf(r);
                _reminders[index] = advanced;
                changed = true;
                log?.LogInformation("[Scheduler] 启动追赶: {Id} 推进到未来槽位(不补触发)", r.Id);
            }

            if (changed) PersistIfChanged();

            // 配置导入/外部编辑写 reminders 时, 私有列表必须跟随, 否则下一次落盘
            // 会用旧列表把导入结果覆盖掉 (面板也看不到新提醒)。
            config.Subscriptions.Subscribe("reminders", OnRemindersConfigChanged);
            _timer = time.CreateTimer(OnTick, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
            log?.LogInformation("[Scheduler] 已启动, {Count} 条提醒", _reminders.Count);
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            _timer?.Dispose();
            _timer = null;
            config.Subscriptions.Unsubscribe("reminders", OnRemindersConfigChanged);
            log?.LogInformation("[Scheduler] 已停止");
        }
    }

    private void OnRemindersConfigChanged() => _reloadPending = true;

    private void ApplyPendingReloadNoLock()
    {
        if (!_reloadPending) return;
        _reloadPending = false;
        _reminders = [.. config.Current.Reminders];
        log?.LogInformation("[Scheduler] reminders 已从配置重载 ({Count} 条)", _reminders.Count);
    }

    public IReadOnlyList<Reminder> ListReminders()
    {
        lock (_gate)
        {
            ApplyPendingReloadNoLock();
            return _reminders.ToArray();
        }
    }

    public Reminder AddReminder(ReminderKind kind, long atEpochMs, string? note = null, int? repeatMin = null,
        string? recurrence = null, long? anchorAt = null)
    {
        var rule = Recurrence.Parse(recurrence);
        var reminder = new Reminder
        {
            Id = $"r{Guid.NewGuid().ToString("N")[..10]}",
            Kind = kind,
            At = atEpochMs,
            Note = note,
            RepeatMin = kind == ReminderKind.Interval ? Math.Max(1, repeatMin ?? 5) : repeatMin,
            // 只保存可解析的规则; 锚点缺省取首次时间, 保证周/双周相位稳定
            Recurrence = rule is null ? null : recurrence,
            AnchorAt = rule is null ? null : anchorAt ?? atEpochMs,
        };
        lock (_gate)
        {
            _reminders.Add(reminder);
            PersistIfChanged();
        }
        return reminder;
    }

    public bool RemoveReminder(string id)
    {
        lock (_gate)
        {
            var removed = _reminders.RemoveAll(r => r.Id == id) > 0;
            if (removed) PersistIfChanged();
            return removed;
        }
    }

    public bool Snooze(string id, int minutes)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minutes, 1);
        lock (_gate)
        {
            var idx = _reminders.FindIndex(r => r.Id == id);
            if (idx < 0) return false;
            var r = _reminders[idx];
            _reminders[idx] = r with { SnoozedUntil = NowMs() + minutes * 60_000L };
            PersistIfChanged();
            return true;
        }
    }

    private void OnTick(object? state)
    {
        var dueEvents = new List<ReminderDue>();
        lock (_gate)
        {
            ApplyPendingReloadNoLock();
            var now = NowMs();
            var changed = false;
            var toRemove = new List<string>();

            foreach (var original in _reminders.ToArray())
            {
                var r = original;
                // 贪睡中 — 跳过; 贪睡已过期 — 清除标记
                if (r.SnoozedUntil is { } snoozed)
                {
                    if (now < snoozed) continue;
                    var idx = _reminders.IndexOf(original);
                    r = r with { SnoozedUntil = null };
                    _reminders[idx] = r;
                    changed = true;
                }

                if (EffectiveAt(r) > now) continue;

                dueEvents.Add(new ReminderDue(r.Id, r.Kind, r.Note, r.At));
                switch (r.Kind)
                {
                    case ReminderKind.Once:
                        // 带 Recurrence 的 once 触发后顺延, 而不是移除
                        if (TryAdvanceRecurring(r, now, out var recurring))
                        {
                            Replace(r, recurring);
                            changed = true;
                        }
                        else
                        {
                            toRemove.Add(r.Id); // 触发即移除 (v1.2.0: firedOnceIds + auto-remove)
                        }
                        break;
                    case ReminderKind.Interval:
                        Replace(r, r with { At = NextSlotAfter(r, now) });
                        changed = true;
                        break;
                    case ReminderKind.Hourly:
                        Replace(r, r with { At = NextFullHour() });
                        changed = true;
                        break;
                }
            }

            if (toRemove.Count > 0)
            {
                _reminders.RemoveAll(r => toRemove.Contains(r.Id));
                changed = true;
                log?.LogInformation("[Scheduler] 自动移除 {Count} 条已触发 once 提醒", toRemove.Count);
            }
            if (changed) PersistIfChanged();
        }

        foreach (var evt in dueEvents) bus.Publish(evt); // 锁外广播

        void Replace(Reminder old, Reminder @new)
        {
            var idx = _reminders.IndexOf(old);
            if (idx >= 0) _reminders[idx] = @new;
        }
    }

    private void PersistIfChanged()
    {
        // C1: 仅 reminders 实际变化时写盘 (落盘走 Set 的白名单+ConfigChanged 广播路径)
        if (config.SetRemindersIfChanged(_reminders))
        {
            log?.LogDebug("[Scheduler] reminders 变更已落盘 ({Count} 条)", _reminders.Count);
        }
    }

    private static long EffectiveAt(Reminder r) => Math.Max(r.At, r.SnoozedUntil ?? long.MinValue);

    /// <summary>
    /// 重复规则顺延: 仅处理 once + 可解析 Recurrence。
    /// AnchorAt 首次写入后保持不变 —— 周/双周的 interval 相位依赖原始锚点。
    /// </summary>
    private bool TryAdvanceRecurring(Reminder reminder, long now, out Reminder advanced)
    {
        advanced = reminder;
        if (reminder.Kind != ReminderKind.Once) return false;
        if (Recurrence.Parse(reminder.Recurrence) is not { } rule) return false;

        var anchorMs = reminder.AnchorAt ?? reminder.At;
        var anchor = TimeZoneInfo.ConvertTime(
            DateTimeOffset.FromUnixTimeMilliseconds(anchorMs), TimeZoneInfo.Local);
        var after = TimeZoneInfo.ConvertTime(
            DateTimeOffset.FromUnixTimeMilliseconds(now), TimeZoneInfo.Local);
        if (Recurrence.NextOccurrence(rule, anchor, after) is not { } next) return false;

        advanced = reminder with
        {
            At = next.ToUnixTimeMilliseconds(),
            AnchorAt = anchorMs,
            SnoozedUntil = null,
        };
        return true;
    }

    private static long NextSlotAfter(Reminder r, long now)
    {
        var step = r.Kind == ReminderKind.Hourly
            ? 3_600_000
            : Math.Max(1, r.RepeatMin ?? 5) * 60_000L;
        // 算术推进: 手工导入的提醒 At 可能是 0 (1970) 级别的古董值,
        // 线性 while 自旋会空转千万次卡死启动
        var missed = (now - r.At) / step + 1;
        return r.At + missed * step;
    }

    /// <summary>下一个本地整点 (v1.2.0: setHours(+1,0,0,0) 本地时间语义)</summary>
    private long NextFullHour()
    {
        var localNow = time.GetLocalNow();
        var nextHour = new DateTime(localNow.Year, localNow.Month, localNow.Day, localNow.Hour, 0, 0)
            .AddHours(1);
        return new DateTimeOffset(nextHour, localNow.Offset).ToUnixTimeMilliseconds();
    }

    private long NowMs() => time.GetUtcNow().ToUnixTimeMilliseconds();

    public void Dispose() => Stop();
}
