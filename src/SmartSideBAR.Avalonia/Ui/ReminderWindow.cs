// 定时提醒窗 (补 B7: rail 铃铛原来路由到不存在的 "reminder" 动作, 点了没反应)。
// 快速添加一次性/重复提醒: 首次按倒计时触发, 重复规则从首次触发时刻取"日/星期/时刻"。
// 周期/整点类提醒仍由配置驱动, 本窗不承担复杂编辑职责。
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SmartSideBAR.Core.Configuration;
using SmartSideBAR.Core.Scheduling;

namespace SmartSideBAR.Avalonia.Ui;

public sealed class ReminderWindow : Window
{
    private static readonly string[] RepeatOptions = ["不重复", "每天", "每周", "每两周"];
    private static readonly string[] WeekNames = ["周日", "周一", "周二", "周三", "周四", "周五", "周六"];

    private readonly SchedulerService _scheduler;
    private readonly NumericUpDown _minutes = new() { Value = 10, Minimum = 1, Maximum = 720, Increment = 5 };
    private readonly TextBox _note = new() { Watermark = "提醒内容 (可留空)" };
    private readonly ComboBox _repeat = new() { ItemsSource = RepeatOptions, SelectedIndex = 0, MinWidth = 150 };
    private readonly ComboBox _weekday = new() { ItemsSource = WeekNames, MinWidth = 110 };
    private readonly TextBlock _hint = new()
    {
        FontSize = 11.5,
        TextWrapping = TextWrapping.Wrap,
        Opacity = 0.75,
        Margin = new Thickness(0, 2, 0, 0),
    };
    private readonly StackPanel _weekdayRow;

    public ReminderWindow(SchedulerService scheduler)
    {
        _scheduler = scheduler;
        Title = "添加定时提醒";
        Width = 400;
        Height = 340;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;

        _weekday.SelectedIndex = (int)DateTimeOffset.Now.DayOfWeek;
        _weekdayRow = Row("重复日", _weekday);
        _weekdayRow.IsVisible = false;
        _repeat.SelectionChanged += (_, _) => UpdateHint();
        _minutes.ValueChanged += (_, _) => UpdateHint();

        Content = BuildUi();
        UpdateHint();
    }

    private Control BuildUi()
    {
        var add = new Button
        {
            Content = "添加",
            Padding = new Thickness(20, 8),
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        add.Click += (_, _) => Add();

        var cancel = new Button { Content = "取消", Padding = new Thickness(20, 8) };
        cancel.Click += (_, _) => Close();

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 16, 0, 0),
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(add);

        var panel = new StackPanel
        {
            Margin = new Thickness(20),
            Children =
            {
                new TextBlock { Text = "提醒时间与重复", FontSize = 15, FontWeight = FontWeight.SemiBold },
                Row("倒计时 (分钟)", _minutes),
                Row("内容", _note),
                Row("重复", _repeat),
                _weekdayRow,
                _hint,
                buttons,
            },
        };
        return panel;
    }

    private static StackPanel Row(string label, Control control)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 6) };
        sp.Children.Add(new TextBlock { Text = label, Width = 84, VerticalAlignment = VerticalAlignment.Center });
        sp.Children.Add(control);
        return sp;
    }

    /// <summary>按当前选择生成重复规则；不重复返回 null。</summary>
    internal string? BuildRecurrence(DateTimeOffset first)
    {
        var index = _repeat.SelectedIndex;
        if (index <= 0) return null;
        var minute = first.Hour * 60 + first.Minute;
        var weekday = _weekday.SelectedIndex is >= 0 and <= 6
            ? _weekday.SelectedIndex
            : (int)first.DayOfWeek;
        return index switch
        {
            1 => Recurrence.Encode(RecurrenceMode.Daily, 1, null, minute),
            2 => Recurrence.Encode(RecurrenceMode.Weekly, 1, weekday, minute),
            _ => Recurrence.Encode(RecurrenceMode.BiWeekly, 1, weekday, minute),
        };
    }

    private void UpdateHint()
    {
        var minutes = (int)Math.Clamp(_minutes.Value ?? 10, 1, 720);
        var first = DateTimeOffset.Now.AddMinutes(minutes);
        _weekdayRow.IsVisible = _repeat.SelectedIndex >= 2;
        var rule = BuildRecurrence(first);
        var desc = Recurrence.Describe(rule, first.Hour * 60 + first.Minute);
        _hint.Text = desc is null
            ? $"仅提醒一次（约 {first:HH:mm}）"
            : $"首次 {minutes} 分钟后触发；之后按「{desc}」重复";
    }

    private void Add()
    {
        var minutes = (int)Math.Clamp(_minutes.Value ?? 10, 1, 720);
        var first = DateTimeOffset.Now.AddMinutes(minutes);
        var note = string.IsNullOrWhiteSpace(_note.Text) ? $"{minutes} 分钟到了" : _note.Text.Trim();
        var recurrence = BuildRecurrence(first);
        var at = first.ToUnixTimeMilliseconds();

        _scheduler.AddReminder(ReminderKind.Once, at, note,
            recurrence: recurrence, anchorAt: recurrence is null ? null : at);

        var repeatText = Recurrence.Describe(recurrence, first.Hour * 60 + first.Minute);
        var suffix = repeatText is null ? "" : $" · {repeatText}";
        ToastService.Instance.Show($"已添加提醒: {minutes} 分钟后{suffix} · {note}", "success");
        Close();
    }
}
