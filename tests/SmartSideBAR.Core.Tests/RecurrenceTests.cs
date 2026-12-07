// 重复规则与临时调整 (P2-3)。
using SmartSideBAR.Core.Scheduling;

namespace SmartSideBAR.Core.Tests;

public class RecurrenceTests
{
    private static readonly DateTimeOffset Anchor =
        new(2026, 10, 5, 0, 0, 0, TimeSpan.Zero); // 周一

    [Fact]
    public void 每周一命中()
    {
        var rule = new RecurrenceRule(RecurrenceMode.Weekly, 1, WeekDay: 1);
        var monday = Anchor.AddDays(7);
        var tuesday = Anchor.AddDays(8);
        Assert.True(Recurrence.Matches(rule, monday, Anchor));
        Assert.False(Recurrence.Matches(rule, tuesday, Anchor));
    }

    [Fact]
    public void 双周只在隔周命中()
    {
        var rule = new RecurrenceRule(RecurrenceMode.BiWeekly, 1, WeekDay: 1);
        Assert.False(Recurrence.Matches(rule, Anchor.AddDays(7), Anchor));
        Assert.True(Recurrence.Matches(rule, Anchor.AddDays(14), Anchor));
    }

    [Fact]
    public void 展开区间内的命中时刻()
    {
        var rule = new RecurrenceRule(RecurrenceMode.Weekly, 1, WeekDay: 1, StartMinute: 8 * 60);
        var from = Anchor;
        var to = Anchor.AddDays(22);
        var hits = Recurrence.Expand(rule, Anchor, from, to);

        // 10/5、10/12、10/19、10/26 四个周一, 末次时刻 08:00 早于 to(10/27 00:00)
        Assert.Equal(4, hits.Count);
        var first = DateTimeOffset.FromUnixTimeMilliseconds(hits[0]);
        Assert.Equal(8, first.Hour);
    }

    [Fact]
    public void 临时调整取当天最后一条()
    {
        var day = Anchor.AddDays(7);
        var epochDay = Recurrence.ToEpochDay(day);
        var overrides = new[]
        {
            new ScheduleOverride("a", epochDay, Skip: true),
            new ScheduleOverride("b", epochDay, MoveToMinute: 600),
        };
        var found = Recurrence.FindOverride(overrides, day);
        Assert.Equal("b", found!.Id);
    }

    [Fact]
    public void 跨天清理丢弃过期调整()
    {
        var yesterday = Recurrence.ToEpochDay(Anchor.AddDays(-1));
        var today = Recurrence.ToEpochDay(Anchor);
        var overrides = new[]
        {
            new ScheduleOverride("old", yesterday),
            new ScheduleOverride("new", today),
        };
        var kept = Recurrence.Prune(overrides, Anchor);
        Assert.Single(kept);
        Assert.Equal("new", kept[0].Id);
    }

    [Fact]
    public void 解析重复规则编码串()
    {
        var daily = Recurrence.Parse("daily|2||420");
        Assert.NotNull(daily);
        Assert.Equal(RecurrenceMode.Daily, daily!.Mode);
        Assert.Equal(2, daily.Interval);
        Assert.Null(daily.WeekDay);
        Assert.Equal(420, daily.StartMinute);

        var weekly = Recurrence.Parse("Weekly|1|1|480");
        Assert.Equal(RecurrenceMode.Weekly, weekly!.Mode);
        Assert.Equal(1, weekly.WeekDay);
        Assert.Equal(480, weekly.StartMinute);

        Assert.Null(Recurrence.Parse(null));
        Assert.Null(Recurrence.Parse("none|1||0"));
        Assert.Null(Recurrence.Parse("每两周"));
        Assert.Null(Recurrence.Parse("bogus|1|1|60"));
    }

    [Fact]
    public void 编码与界面描述可往返()
    {
        Assert.Equal("daily|1||420", Recurrence.Encode(RecurrenceMode.Daily, 1, null, 420));
        Assert.Equal("weekly|2|1|480", Recurrence.Encode(RecurrenceMode.Weekly, 2, 1, 480));
        Assert.Equal("biweekly|1|5|", Recurrence.Encode(RecurrenceMode.BiWeekly, 1, 5));

        Assert.Equal("每天 07:00", Recurrence.Describe("daily|1||420"));
        Assert.Equal("每周一 08:00", Recurrence.Describe("weekly|1|1|480"));
        Assert.Equal("隔周三 09:30", Recurrence.Describe("biweekly|1|3|570"));
        Assert.Equal("每 2 天 07:00", Recurrence.Describe("daily|2||420"));
        // 规则没写时刻时回落到提醒自身的触发时刻
        Assert.Equal("每周五 16:05", Recurrence.Describe("weekly|1|5|", 16 * 60 + 5));
        Assert.Null(Recurrence.Describe(null));
        Assert.Null(Recurrence.Describe("none|1||0"));
    }

    [Fact]
    public void 下一次命中严格晚于当前时刻()
    {
        var anchor = new DateTimeOffset(2026, 10, 5, 7, 0, 0, TimeSpan.Zero); // 周一 07:00
        var daily = new RecurrenceRule(RecurrenceMode.Daily, 1, StartMinute: 7 * 60);
        Assert.Equal(anchor.AddDays(1), Recurrence.NextOccurrence(daily, anchor, anchor));

        // 双周相位: 锚点当周命中, 下周跳过, 两周后再命中
        var biweekly = new RecurrenceRule(RecurrenceMode.BiWeekly, 1, WeekDay: 1, StartMinute: 7 * 60);
        Assert.Equal(anchor.AddDays(14), Recurrence.NextOccurrence(biweekly, anchor, anchor));
    }

    [Fact]
    public void 不重复模式不命中()
    {
        var rule = new RecurrenceRule(RecurrenceMode.None);
        Assert.False(Recurrence.Matches(rule, Anchor, Anchor));
        Assert.Empty(Recurrence.Expand(rule, Anchor, Anchor, Anchor.AddDays(30)));
    }
}
