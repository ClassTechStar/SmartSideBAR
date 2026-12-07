// 提醒窗重复选项: 选择"每周"后添加, 必须写入规则串与相位锚点。
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SmartSideBAR.Avalonia.Ui;
using SmartSideBAR.Avalonia.Ui.Panels.ViewModels;
using SmartSideBAR.Core.Configuration;
using SmartSideBAR.Core.Messaging;
using SmartSideBAR.Core.Scheduling;

namespace SmartSideBAR.Avalonia.Tests;

public sealed class ReminderWindowTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ssb-reminder-ui-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private static void Pump() => Dispatcher.UIThread.RunJobs();

    [AvaloniaFact]
    public void 选择每周重复后添加_写入规则与锚点()
    {
        Directory.CreateDirectory(_dir);
        var config = new ConfigService(new ConfigPaths(
            UserConfigPath: Path.Combine(_dir, "user.json"),
            ProgramDataConfigPath: Path.Combine(_dir, "pd", "policy.json"),
            LegacyUserConfigPath: null,
            LegacyProgramDataConfigPath: null));
        config.Load();
        var scheduler = new SchedulerService(config, new EventBus(), TimeProvider.System);

        var window = new ReminderWindow(scheduler);
        window.Show();
        Pump();

        var combos = window.GetVisualDescendants().OfType<ComboBox>().ToArray();
        var repeat = Assert.Single(combos, c => c.ItemCount == 4);   // 不重复/每天/每周/每两周
        var weekday = Assert.Single(combos, c => c.ItemCount == 7);  // 周日..周六
        repeat.SelectedIndex = 2;   // 每周
        weekday.SelectedIndex = 1;  // 周一
        Pump();

        var add = window.GetVisualDescendants().OfType<Button>()
            .Single(b => (b.Content as string) == "添加");
        add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Pump();

        var reminder = Assert.Single(scheduler.ListReminders());
        Assert.NotNull(reminder.Recurrence);
        Assert.StartsWith("weekly|1|1|", reminder.Recurrence);
        Assert.NotNull(reminder.AnchorAt);
        Assert.Equal(reminder.At, reminder.AnchorAt);
    }

    [Fact]
    public void 提醒列表文案优先显示重复规则()
    {
        var at = new DateTimeOffset(2026, 12, 8, 8, 0, 0, TimeSpan.FromHours(8)).ToUnixTimeMilliseconds();
        var recurring = new Reminder { Id = "a", Kind = ReminderKind.Once, At = at, Recurrence = "weekly|1|1|480" };
        Assert.Contains("每周一 08:00", ReminderPanelViewModel.WhenText(recurring));

        var once = new Reminder { Id = "b", Kind = ReminderKind.Once, At = at };
        Assert.Contains("一次性", ReminderPanelViewModel.WhenText(once));
    }

    [AvaloniaFact]
    public void 默认不重复时添加_不写重复规则()
    {
        Directory.CreateDirectory(_dir);
        var config = new ConfigService(new ConfigPaths(
            UserConfigPath: Path.Combine(_dir, "user.json"),
            ProgramDataConfigPath: Path.Combine(_dir, "pd", "policy.json"),
            LegacyUserConfigPath: null,
            LegacyProgramDataConfigPath: null));
        config.Load();
        var scheduler = new SchedulerService(config, new EventBus(), TimeProvider.System);

        var window = new ReminderWindow(scheduler);
        window.Show();
        Pump();

        var add = window.GetVisualDescendants().OfType<Button>()
            .Single(b => (b.Content as string) == "添加");
        add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Pump();

        var reminder = Assert.Single(scheduler.ListReminders());
        Assert.Null(reminder.Recurrence);
        Assert.Null(reminder.AnchorAt);
    }
}
