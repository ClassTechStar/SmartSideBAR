// PinnedPanel（方案 §7）：固定本地程序 / 文件夹 / 媒体。
using SmartSideBAR.Avalonia.Ui.Panels.ViewModels;
using SmartSideBAR.Avalonia.ViewModels;

namespace SmartSideBAR.Avalonia.Ui.Panels;

internal sealed partial class PinnedPanel : SidebarPanel
{
    public PinnedPanel(SidebarServices services, Palette palette) : base(services, palette)
    {
        PanelTheme.Apply(Resources, palette);
        InitializeComponent();
        Vm = new PinnedPanelViewModel(services, palette) { RefreshRequested = Refresh };
        DataContext = Vm;
    }

    internal PinnedPanelViewModel Vm { get; }

    protected override void RefreshCore()
    {
        Vm.Reload();
        OnBuilt();
    }
}
