// CoursewarePanel（S4）：课件列表 code-behind，内容在 XAML + VM。
using SmartSideBAR.Avalonia.Ui.Panels.ViewModels;
using SmartSideBAR.Avalonia.ViewModels;

namespace SmartSideBAR.Avalonia.Ui.Panels;

internal sealed partial class CoursewarePanel : SidebarPanel
{
    public CoursewarePanel(SidebarServices services, Palette palette) : base(services, palette)
    {
        PanelTheme.Apply(Resources, palette);
        InitializeComponent();
        Vm = new CoursewarePanelViewModel(services, palette) { RefreshRequested = Refresh };
        DataContext = Vm;
    }

    internal CoursewarePanelViewModel Vm { get; }

    protected override void RefreshCore()
    {
        Vm.Reload();
        OnBuilt();
    }
}
