// 第二轮新增面板的 headless 冒烟（方案 §5 / §7）。
// 真实控件 + 假服务：验证面板能打开、文案正确、固定项能列出并移除。
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SmartSideBAR.Avalonia.Ui.Panels;
using SmartSideBAR.Avalonia.Ui.Panels.ViewModels;
using SmartSideBAR.Avalonia.ViewModels;
using SmartSideBAR.Avalonia.Views;
using SmartSideBAR.Core.Actions;
using SmartSideBAR.Core.Configuration;
using SmartSideBAR.Core.Links;
using SmartSideBAR.Core.Messaging;
using SmartSideBAR.Core.Scheduling;
using SmartSideBAR.Core.Telemetry;
using SmartSideBAR.Windows.AppBar;

namespace SmartSideBAR.Avalonia.Tests;

public sealed class Round2PanelsTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), "ssb-round2-ui-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly EventBus _bus = new();
    private readonly ConfigService _config;

    public Round2PanelsTests()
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

    private static void Pump() => global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();

    private SidebarWindow BuildWindow()
    {
        var appBar = new AppBarService(new FakeAppBarApi(), new FakeHook(), _bus);
        var services = new SidebarServices(
            _config, appBar, new FakeIme(), new FakeShell(), new FakeUsb(), new FakePrinter(),
            new SchedulerService(_config, _bus, TimeProvider.System),
            new FakeRecorder(), new FakeSound(), new LinksService(_config),
            new LessonStatsService(_bus, _dir),
            _ => { },
            new FakePresentationService(),
            new FakePinnedItemLauncher());
        return new SidebarWindow(AppBarEdge.Right, services);
    }

    private static string ExtractText(Control root) =>
        string.Join('\n', root.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text));

    [AvaloniaFact]
    public void 两个新面板已注册()
    {
        var ids = PanelCatalog.Visible(null).Select(p => p.Id).ToArray();
        Assert.Contains("presentation", ids);
        Assert.Contains("pinned", ids);
    }

    [AvaloniaFact]
    public void 放映面板可打开并显示未检测状态()
    {
        var win = BuildWindow();
        win.Show();
        Pump();
        var vm = (SidebarViewModel)win.DataContext!;

        vm.OpenPanel(PanelKind.Presentation);
        Pump();

        var text = ExtractText(win);
        Assert.Contains("放映控制", text);
        Assert.Contains("未检测到放映", text);
    }

    [AvaloniaFact]
    public void 放映面板在控制器就绪时显示页码()
    {
        var win = BuildWindow();
        win.Show();
        Pump();
        var vm = (SidebarViewModel)win.DataContext!;
        var presentation = (FakePresentationService)vm.Services.Presentation;
        presentation.State = SmartSideBAR.Core.Presentation.PresentationState.ControllerReady;
        presentation.Capabilities = SmartSideBAR.Core.Presentation.PresentationCapabilities.Next
            | SmartSideBAR.Core.Presentation.PresentationCapabilities.Previous
            | SmartSideBAR.Core.Presentation.PresentationCapabilities.Goto;
        presentation.SlideCount = 12;
        presentation.CurrentIndex = 3;

        vm.OpenPanel(PanelKind.Presentation);
        Pump();

        var text = ExtractText(win);
        Assert.Contains("4 / 12", text);
    }

    [AvaloniaFact]
    public void 固定面板显示空态()
    {
        var win = BuildWindow();
        win.Show();
        Pump();
        var vm = (SidebarViewModel)win.DataContext!;

        vm.OpenPanel(PanelKind.Pinned);
        Pump();

        var text = ExtractText(win);
        Assert.Contains("还没有固定项", text);
    }

    [AvaloniaFact]
    public void 固定面板列出配置项()
    {
        Assert.True(_config.Set("pinned.items", new List<PinnedItemDefinition>
        {
            new("p1", "几何画板", @"C:\Users\teacher\geo.exe", PinnedItemKind.Program),
        }));

        var win = BuildWindow();
        win.Show();
        Pump();
        var vm = (SidebarViewModel)win.DataContext!;

        vm.OpenPanel(PanelKind.Pinned);
        Pump();

        Assert.Contains("几何画板", ExtractText(win));
    }

    [AvaloniaFact]
    public void 固定项移除后从配置消失()
    {
        Assert.True(_config.Set("pinned.items", new List<PinnedItemDefinition>
        {
            new("p1", "几何画板", @"C:\Users\teacher\geo.exe", PinnedItemKind.Program),
        }));

        var win = BuildWindow();
        win.Show();
        Pump();
        var vm = (SidebarViewModel)win.DataContext!;
        vm.OpenPanel(PanelKind.Pinned);
        Pump();

        var panel = win.GetVisualDescendants()
            .OfType<SmartSideBAR.Avalonia.Ui.Panels.PinnedPanel>()
            .FirstOrDefault();
        Assert.NotNull(panel);

        // 直接走 VM 的移除方法（headless 里点击按钮代价更高）
        panel!.Vm.RemoveItem(_config.Current.Pinned.Items[0]);
        Pump();

        Assert.Empty(_config.Current.Pinned.Items);
    }
}
