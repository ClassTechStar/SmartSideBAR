// P1-F: 快捷面板与设置窗双入口必须读写同一份配置。
using Avalonia.Headless.XUnit;
using SmartSideBAR.Avalonia.Ui;
using SmartSideBAR.Avalonia.Ui.Panels.ViewModels;
using SmartSideBAR.Avalonia.Ui.Settings.ViewModels;
using SmartSideBAR.Avalonia.ViewModels;
using SmartSideBAR.Core.Configuration;
using SmartSideBAR.Core.Links;
using SmartSideBAR.Core.Messaging;
using SmartSideBAR.Core.Scheduling;
using SmartSideBAR.Core.Telemetry;
using SmartSideBAR.Windows.AppBar;

namespace SmartSideBAR.Avalonia.Tests;

public sealed class DualEntrySyncTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ssb-dual-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly EventBus _bus = new();
    private readonly ConfigService _config;

    public DualEntrySyncTests()
    {
        Directory.CreateDirectory(_dir);
        var paths = new ConfigPaths(
            UserConfigPath: Path.Combine(_dir, "user.json"),
            ProgramDataConfigPath: Path.Combine(_dir, "pd", "policy.json"),
            LegacyUserConfigPath: null,
            LegacyProgramDataConfigPath: null);
        _config = new ConfigService(paths);
        _config.Load();
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private SidebarServices BuildServices() => new(
        _config,
        new AppBarService(new FakeAppBarApi(), new FakeHook(), _bus),
        new FakeIme(), new FakeShell(), new FakeUsb(), new FakePrinter(),
        new SchedulerService(_config, _bus, TimeProvider.System),
        new FakeRecorder(), new FakeSound(), new LinksService(_config),
        new LessonStatsService(_bus, _dir),
        _ => { },
        new FakePresentationService(),
        new FakePinnedItemLauncher());

    private Palette Palette => AppTheme.From(_config.Current.Appearance);

    [AvaloniaFact]
    public void 快捷面板关闭录屏后设置页读到关闭()
    {
        _ = _config.Set("recorder.enabled", true);
        var quick = new QuickSettingsPanelViewModel(BuildServices(), Palette);
        quick.Reload();

        var toggle = quick.Toggles.First(t => t.Label == "录屏");
        Assert.True(toggle.On);
        toggle.Command.Execute(null);

        var settings = new RecorderSettingsViewModel();
        settings.LoadFrom(_config.Current);
        Assert.False(settings.Enabled);
    }

    [AvaloniaFact]
    public void 设置页写入后快捷面板重建读到新值()
    {
        _ = _config.Set("recorder.enabled", false);
        var settings = new RecorderSettingsViewModel();
        settings.LoadFrom(_config.Current);
        Assert.False(settings.Enabled);

        settings.Enabled = true;
        foreach (var change in settings.CollectChanges())
        {
            if (change.Path == "recorder.enabled") _ = _config.Set(change.Path, true);
        }

        var quick = new QuickSettingsPanelViewModel(BuildServices(), Palette);
        quick.Reload();
        Assert.True(quick.Toggles.First(t => t.Label == "录屏").On);
    }
}
