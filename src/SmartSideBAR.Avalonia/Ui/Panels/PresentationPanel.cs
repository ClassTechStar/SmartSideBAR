// PresentationPanel（方案 §5）：放映控制面板。
// code-behind 只做「定时刷新 + XAML 载入」；状态与命令都在 VM 里。
using Avalonia.Threading;
using SmartSideBAR.Avalonia.Ui.Panels.ViewModels;
using SmartSideBAR.Avalonia.ViewModels;

namespace SmartSideBAR.Avalonia.Ui.Panels;

internal sealed partial class PresentationPanel : SidebarPanel
{
    private DispatcherTimer? _timer;

    public PresentationPanel(SidebarServices services, Palette palette) : base(services, palette)
    {
        PanelTheme.Apply(Resources, palette);
        InitializeComponent();
        Vm = new PresentationPanelViewModel(services, palette) { RefreshRequested = Refresh };
        DataContext = Vm;
    }

    internal PresentationPanelViewModel Vm { get; }

    protected override void OnBuilt()
    {
        base.OnBuilt();
        if (_timer is not null) return;
        // 150ms 一拍：状态刷新够快，缩略图每拍最多生成 batchSize 张
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        _timer.Tick += (_, _) => Vm.Reload();
        _timer.Start();
    }

    protected override void OnDetachedFromVisualTree(global::Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer?.Stop();
        _timer = null;
    }

    protected override void RefreshCore()
    {
        Vm.Reload();
        OnBuilt();
    }
}
