// 课件面板 VM（S4）：列出配置目录里最近的课件，一键用默认程序打开。
using System.Collections.ObjectModel;
using Avalonia.Media;
using SmartSideBAR.Avalonia.ViewModels;
using SmartSideBAR.Core.Teaching;

namespace SmartSideBAR.Avalonia.Ui.Panels.ViewModels;

internal sealed record CoursewareRow(string Name, string Path, string MetaText, IBrush IconBrush);

internal sealed class CoursewarePanelViewModel : PanelViewModel
{
    public CoursewarePanelViewModel(SidebarServices services, Palette palette) : base(services, palette)
    {
        RefreshCommand = new RelayCommand(_ => Reload());
        OpenCommand = new RelayCommand(p =>
        {
            if (p is string path && !string.IsNullOrWhiteSpace(path)) Services.Shell.OpenPath(path);
        });
        Reload();
    }

    public ObservableCollection<CoursewareRow> Files { get; } = [];
    public bool IsEmpty { get; private set; } = true;
    public string EmptyHint { get; private set; } = "把 PPT / PDF 放到桌面，或到设置里指定课件文件夹。";
    public string CountText => IsEmpty ? "最近课件" : $"最近课件（{Files.Count}）";
    public RelayCommand RefreshCommand { get; }
    public RelayCommand OpenCommand { get; }

    public override void Reload()
    {
        var cfg = Services.Config.Current.Teaching;
        var dir = string.IsNullOrWhiteSpace(cfg.CoursewareDir)
            ? CoursewareScanner.DefaultDirectory()
            : Environment.ExpandEnvironmentVariables(cfg.CoursewareDir);
        var files = CoursewareScanner.Scan(dir, cfg.CoursewareMaxCount);

        Files.Clear();
        foreach (var f in files)
        {
            var meta = $"{f.Modified:MM-dd HH:mm} · {FormatSize(f.Size)}";
            Files.Add(new CoursewareRow(f.Name, f.Path, meta, Brush(Palette.Accent)));
        }
        IsEmpty = Files.Count == 0;
        EmptyHint = $"在 {dir} 里未找到 PPT / PDF / 文档";
        Raise(nameof(IsEmpty));
        Raise(nameof(EmptyHint));
        Raise(nameof(CountText));
    }

    private static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:0.#} KB",
        _ => $"{bytes / 1024.0 / 1024.0:0.#} MB",
    };
}
