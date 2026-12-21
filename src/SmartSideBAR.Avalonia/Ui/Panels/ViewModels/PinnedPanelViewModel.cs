// 固定面板 VM（方案 §7）：列出配置里的固定项，一键打开 / 移除。
// 打开走 Windows 层的 IPinnedItemLauncher（.lnk 解析 + 路径白名单 + 工作目录）。
using System.Collections.ObjectModel;
using SmartSideBAR.Avalonia.ViewModels;
using SmartSideBAR.Core.Actions;
using SmartSideBAR.Windows.Shell;

namespace SmartSideBAR.Avalonia.Ui.Panels.ViewModels;

internal sealed record PinnedRow(
    PinnedItemDefinition Item,
    string Name,
    string MetaText,
    string KindText,
    RelayCommand Open,
    RelayCommand Remove);

internal sealed class PinnedPanelViewModel : PanelViewModel
{
    private readonly IPinnedItemLauncher _launcher;

    public PinnedPanelViewModel(SidebarServices services, Palette palette) : base(services, palette)
    {
        _launcher = services.Launcher;
        OpenCommand = new RelayCommand(p =>
        {
            if (p is PinnedRow row) Launch(row.Item);
        });
        RemoveCommand = new RelayCommand(p =>
        {
            if (p is PinnedRow row) RemoveItem(row.Item);
        });
    }

    public ObservableCollection<PinnedRow> Items { get; } = [];
    public bool IsEmpty { get; private set; } = true;
    public string EmptyHint { get; private set; } = "在设置里添加要固定的程序、文件夹或媒体文件。";
    public RelayCommand OpenCommand { get; }
    public RelayCommand RemoveCommand { get; }

    public override void Reload()
    {
        var cfg = Services.Config.Current.Pinned;
        Items.Clear();
        if (cfg.Enabled)
        {
            foreach (var item in cfg.Items.OrderBy(i => i.Order))
            {
                Items.Add(new PinnedRow(
                    item,
                    item.Name,
                    item.Path,
                    KindText(item.Kind),
                    new RelayCommand(_ => Launch(item)),
                    new RelayCommand(_ => RemoveItem(item))));
            }
        }
        IsEmpty = Items.Count == 0;
        EmptyHint = cfg.Enabled
            ? "在设置里添加要固定的程序、文件夹或媒体文件。"
            : "固定功能已被管理员策略关闭。";
        Raise(nameof(IsEmpty));
        Raise(nameof(EmptyHint));
    }

    private void Launch(PinnedItemDefinition item)
    {
        var result = _launcher.Launch(item);
        if (!result.Ok) ToastService.Instance.Show(result.ToDisplayString(), "error");
    }

    /// <summary>移除一个固定项（写回配置并刷新列表）。</summary>
    public void RemoveItem(PinnedItemDefinition item)
    {
        var cfg = Services.Config.Current.Pinned;
        var remaining = cfg.Items.Where(i => !string.Equals(i.Id, item.Id, StringComparison.OrdinalIgnoreCase)).ToList();
        if (Services.Config.Set("pinned.items", remaining)) Reload();
    }

    private static string KindText(PinnedItemKind kind) => kind switch
    {
        PinnedItemKind.Program => "程序",
        PinnedItemKind.Folder => "文件夹",
        PinnedItemKind.Media => "媒体",
        _ => "项目",
    };
}
