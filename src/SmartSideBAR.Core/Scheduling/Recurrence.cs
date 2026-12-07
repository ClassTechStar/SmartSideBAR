// 轻量重复规则与临时调整。
// 借鉴 Class-Widgets-2: 用 icalendar/recurring 表达重复日程、用 overrides 表达临时换课并跨天清理。
// 这里不引入外部依赖, 只实现教学场景够用的子集: 按周重复(可单/双周)与按天重复。
namespace SmartSideBAR.Core.Scheduling;

public enum RecurrenceMode
{
    None = 0,
    Daily = 1,
    Weekly = 2,
    BiWeekly = 3, // 单双周中的"双周"
}

/// <summary>
/// 重复规则。WeekDay 取值 0=周日 … 6=周六(与 DayOfWeek 一致)。
/// </summary>
public sealed record RecurrenceRule(
    RecurrenceMode Mode,
    int Interval = 1,
    int? WeekDay = null,
    int? StartMinute = null);

/// <summary>
/// 临时调整(暂停某天/改到某时刻)。借鉴 Class-Widgets-2 的 overrides。
/// </summary>
public sealed record ScheduleOverride(
    string Id,
    long DateEpochDay,
    bool? Skip = null,
    int? MoveToMinute = null,
    string? Note = null);

public static class Recurrence
{
    private const long SecondsPerDay = 86_400;

    /// <summary>
    /// 解析 "mode|interval|weekday|minute" 编码串（空段用默认值）。
    /// mode 非法或 none 返回 null = 不重复。
    /// </summary>
    public static RecurrenceRule? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var parts = text.Split('|');
        var mode = parts[0].Trim().ToLowerInvariant() switch
        {
            "daily" => RecurrenceMode.Daily,
            "weekly" => RecurrenceMode.Weekly,
            "biweekly" => RecurrenceMode.BiWeekly,
            _ => (RecurrenceMode?)null,
        };
        if (mode is null) return null;

        var interval = 1;
        if (parts.Length > 1 && int.TryParse(parts[1].Trim(), out var value)) interval = value;
        int? weekday = null;
        if (parts.Length > 2 && int.TryParse(parts[2].Trim(), out var day) && day is >= 0 and <= 6)
            weekday = day;
        int? minute = null;
        if (parts.Length > 3 && int.TryParse(parts[3].Trim(), out var m) && m is >= 0 and <= 1439)
            minute = m;
        return new RecurrenceRule(mode.Value, Math.Clamp(interval, 1, 52), weekday, minute);
    }

    private static readonly string[] WeekDayNames = ["日", "一", "二", "三", "四", "五", "六"];

    /// <summary>把规则编码成存储串 "mode|interval|weekday|minute"。</summary>
    public static string Encode(RecurrenceMode mode, int interval = 1, int? weekday = null, int? minute = null)
    {
        var name = mode switch
        {
            RecurrenceMode.Daily => "daily",
            RecurrenceMode.Weekly => "weekly",
            RecurrenceMode.BiWeekly => "biweekly",
            _ => "none",
        };
        var day = weekday is >= 0 and <= 6 ? weekday.Value.ToString() : "";
        var at = minute is >= 0 and <= 1439 ? minute.Value.ToString() : "";
        return $"{name}|{Math.Clamp(interval, 1, 52)}|{day}|{at}";
    }

    /// <summary>
    /// 给界面用的中文描述；空串/不可解析返回 null。
    /// fallbackMinute 用于规则未写时刻时，回落到提醒自身的触发时刻。
    /// </summary>
    public static string? Describe(string? text, int? fallbackMinute = null)
    {
        if (Parse(text) is not { } rule) return null;
        var minute = rule.StartMinute ?? fallbackMinute;
        var time = minute is { } m ? $"{m / 60:00}:{m % 60:00}" : "";
        var day = rule.WeekDay is { } d ? WeekDayNames[d] : null;
        return (rule.Mode switch
        {
            RecurrenceMode.Daily => rule.Interval > 1 ? $"每 {rule.Interval} 天 {time}" : $"每天 {time}",
            RecurrenceMode.Weekly => day is null ? $"每周 {time}" : $"每周{day} {time}",
            RecurrenceMode.BiWeekly => day is null ? $"隔周 {time}" : $"隔周{day} {time}",
            _ => "",
        }).Trim();
    }

    /// <summary>
    /// 下一次命中时刻（严格晚于 after）。anchor 用于按周/双周的相位与默认时刻。
    /// 找不到（规则异常/超过两年）时返回 null。
    /// </summary>
    public static DateTimeOffset? NextOccurrence(
        RecurrenceRule rule, DateTimeOffset anchor, DateTimeOffset after)
    {
        if (rule.Mode == RecurrenceMode.None) return null;
        var minute = rule.StartMinute ?? (anchor.Hour * 60 + anchor.Minute);
        var day = new DateTimeOffset(after.Date, after.Offset);
        // 52 周 × 2（双周）≈ 728 天，留出余量覆盖合法上限
        for (var i = 0; i < 800; i++)
        {
            if (Matches(rule, day, anchor))
            {
                var candidate = day.AddMinutes(minute);
                if (candidate > after) return candidate;
            }
            day = day.AddDays(1);
        }
        return null;
    }

    /// <summary>判断某天是否命中规则。</summary>
    public static bool Matches(RecurrenceRule rule, DateTimeOffset day, DateTimeOffset anchor)
    {
        if (rule.Mode == RecurrenceMode.None) return false;
        if (rule.WeekDay.HasValue && (int)day.DayOfWeek != rule.WeekDay.Value) return false;

        var days = (long)Math.Floor((day.Date - anchor.Date).TotalDays);
        if (days < 0) return false;

        return rule.Mode switch
        {
            RecurrenceMode.Daily => days % Math.Max(1, rule.Interval) == 0,
            RecurrenceMode.Weekly => (days / 7) % Math.Max(1, rule.Interval) == 0,
            RecurrenceMode.BiWeekly => (days / 7) % (2 * Math.Max(1, rule.Interval)) == 0,
            _ => false,
        };
    }

    /// <summary>把重复规则展开成 [from, to) 区间内的具体时刻(UTC epoch ms)。</summary>
    public static IReadOnlyList<long> Expand(
        RecurrenceRule rule,
        DateTimeOffset anchor,
        DateTimeOffset from,
        DateTimeOffset to)
    {
        var result = new List<long>();
        if (rule.Mode == RecurrenceMode.None) return result;
        if (to <= from) return result;

        var cursor = new DateTimeOffset(from.Date, from.Offset);
        var end = new DateTimeOffset(to.Date, to.Offset);
        var guard = 0;
        while (cursor < end && guard++ < 4000)
        {
            if (Matches(rule, cursor, anchor))
            {
                var at = cursor.AddMinutes(rule.StartMinute ?? 0);
                if (at >= from && at < to) result.Add(at.ToUnixTimeMilliseconds());
            }
            cursor = cursor.AddDays(1);
        }
        return result;
    }

    /// <summary>取某天生效的临时调整(同天多条取最后一条)。</summary>
    public static ScheduleOverride? FindOverride(IEnumerable<ScheduleOverride> overrides, DateTimeOffset day)
    {
        var target = (long)Math.Floor((day.Date - DateTimeOffset.UnixEpoch.Date).TotalDays / 1.0);
        return overrides.LastOrDefault(o => o.DateEpochDay == target);
    }

    /// <summary>跨天清理: 丢弃早于今天的临时调整(借鉴 CW2 的跨天自动清理)。</summary>
    public static IReadOnlyList<ScheduleOverride> Prune(
        IEnumerable<ScheduleOverride> overrides, DateTimeOffset today)
    {
        var todayDay = (long)Math.Floor((today.Date - DateTimeOffset.UnixEpoch.Date).TotalDays / 1.0);
        return overrides.Where(o => o.DateEpochDay >= todayDay).ToArray();
    }

    public static long ToEpochDay(DateTimeOffset day)
        => (long)Math.Floor((day.Date - DateTimeOffset.UnixEpoch.Date).TotalDays / 1.0);

    public static long DayToMs(long epochDay) => epochDay * SecondsPerDay * 1000;
}
