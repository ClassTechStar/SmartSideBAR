// TimerPanel（S1）：面板只做显示/指令转发；计时状态在共享 TimerHost，
// 面板收起后计时继续（独立 TimerWindow 也读同一份）。
using Avalonia.Threading;
using SmartSideBAR.Avalonia.Ui.Panels.ViewModels;
using SmartSideBAR.Avalonia.ViewModels;

namespace SmartSideBAR.Avalonia.Ui.Panels;

internal sealed partial class TimerPanel : SidebarPanel
{
    private DispatcherTimer? _timer;
    private TimerWindow? _window;

    public TimerPanel(SidebarServices services, Palette palette) : base(services, palette)
    {
        PanelTheme.Apply(Resources, palette);
        InitializeComponent();
        Vm = new TimerPanelViewModel(services, palette) { RefreshRequested = Refresh };
        DataContext = Vm;
    }

    internal TimerPanelViewModel Vm { get; }

    protected override void OnBuilt()
    {
        base.OnBuilt();
        if (_timer is not null) return;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) =>
        {
            TimerHost.Tick();
            Vm.Refresh();
        };
        _timer.Start();
    }

    protected override void OnDetachedFromVisualTree(global::Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer?.Stop();
        _timer = null;
    }

    private void OpenWindow_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (_window is not null)
        {
            _window.Activate();
            return;
        }
        _window = new TimerWindow();
        _window.Closed += (_, _) => _window = null;
        _window.Show();
    }
}
