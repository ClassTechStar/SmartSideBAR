// rail 拖放落点（方案 §9.1 / §14）。
//
// 手势互斥：文件拖放（DataFormat.File）优先于长按排序 —— 排序手势本来就没有
// 文件负载，两条路径互不干扰；命中 rail 图标才接管，其余区域一律不处理。
//
// 安全：可执行类扩展名与超 2GB 文件由 Core 的 DragDropRouter 拒绝；
// 拒绝原因不回显文件路径（避免敏感文件名进日志 / 通知）。
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using SmartSideBAR.Avalonia.Ui;
using SmartSideBAR.Avalonia.ViewModels;
using SmartSideBAR.Core.Actions;
using SmartSideBAR.Core.Teaching;

namespace SmartSideBAR.Avalonia.Views;

public partial class SidebarWindow
{
    private bool _dragDropBound;

    protected override void OnAttachedToVisualTree(global::Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (_dragDropBound) return;
        _dragDropBound = true;
        AddHandler(DragDrop.DragOverEvent, OnRailDragOver, RoutingStrategies.Bubble);
        AddHandler(DragDrop.DropEvent, OnRailDrop, RoutingStrategies.Bubble);
    }

    private void OnRailDragOver(object? sender, DragEventArgs e)
    {
        // 非文件负载 = 排序手势 → 不接管
        if (!e.DataTransfer.Contains(DataFormat.File)) return;
        if (FindRailModule(e) is null) return;
        e.DragEffects = DragDropEffects.Copy;
        e.Handled = true;
    }

    private void OnRailDrop(object? sender, DragEventArgs e)
    {
        if (!e.DataTransfer.Contains(DataFormat.File)) return;
        var module = FindRailModule(e);
        if (module is null) return;
        e.Handled = true;

        var files = e.DataTransfer.TryGetFiles() ?? Array.Empty<IStorageItem>();
        var paths = files
            .Select(item => item.TryGetLocalPath())
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => path!)
            .ToArray();
        if (paths.Length == 0) return;

        var decision = DragDropRouter.Route(
            new DropRequest(module, paths, FilesPayload: true),
            ProbeFileSize);
        ExecuteDrop(decision);
    }

    /// <summary>命中位置对应的 rail 模块 id（不是 rail 图标则返回 null）。</summary>
    private string? FindRailModule(DragEventArgs e)
    {
        var position = e.GetPosition(this);
        var hit = (this as IInputElement)?.InputHitTest(position) as Visual;
        if (hit is null) return null;
        var button = hit.FindAncestorOfType<Button>(includeSelf: true);
        return (button?.DataContext as RailItem)?.Module;
    }

    private static long ProbeFileSize(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists ? info.Length : 0;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    /// <summary>执行拖放路由给出的意图。</summary>
    private void ExecuteDrop(DropDecision decision)
    {
        if (decision.Intent == DropIntent.None) return;
        if (decision.Intent == DropIntent.Rejected || decision.AcceptedPaths.Count == 0)
        {
            ToastService.Instance.Show($"无法处理拖入的文件：{decision.Reason}", "error");
            return;
        }

        switch (decision.Intent)
        {
            case DropIntent.Print:
                PrintFiles(decision.AcceptedPaths);
                break;
            case DropIntent.CopyToCourseware:
                CopyToCourseware(decision.AcceptedPaths);
                break;
            case DropIntent.OpenWithPinned:
                OpenWithPinned(decision.AcceptedPaths);
                break;
            case DropIntent.Annotate:
                // 导入为批注底图：先落到截图目录（批注面板的最近文件能取到），再打开批注窗
                ImportToCapture(decision.AcceptedPaths);
                _services.Dispatch("annotate");
                break;
            case DropIntent.InsertToBoard:
                _services.Dispatch("miniboard");
                break;
        }
    }

    private void PrintFiles(IReadOnlyList<string> paths)
    {
        var failed = 0;
        foreach (var path in paths)
        {
            try
            {
                Process.Start(new ProcessStartInfo(path) { Verb = "print", UseShellExecute = true });
            }
            catch (Exception)
            {
                failed++;
            }
        }
        ToastService.Instance.Show(
            failed == 0 ? $"已用默认程序打印 {paths.Count} 个文件" : $"{paths.Count - failed} 个已送打印，{failed} 个失败",
            failed == 0 ? "success" : "warn");
    }

    private void CopyToCourseware(IReadOnlyList<string> paths)
    {
        var dir = _services.Config.Current.Teaching.CoursewareDir;
        if (string.IsNullOrWhiteSpace(dir)) dir = CoursewareScanner.DefaultDirectory();
        else dir = Environment.ExpandEnvironmentVariables(dir);
        try
        {
            Directory.CreateDirectory(dir);
            var copied = 0;
            foreach (var path in paths)
            {
                var target = Path.Combine(dir, Path.GetFileName(path));
                if (!string.Equals(target, path, StringComparison.OrdinalIgnoreCase))
                    File.Copy(path, target, overwrite: true);
                copied++;
            }
            ToastService.Instance.Show($"已复制 {copied} 个文件到课件文件夹", "success");
        }
        catch (Exception ex)
        {
            ToastService.Instance.Show($"复制到课件文件夹失败：{ex.Message}", "error");
        }
    }

    private void OpenWithPinned(IReadOnlyList<string> paths)
    {
        var pinned = _services.Config.Current.Pinned.Items
            .Where(i => i.Kind == PinnedItemKind.Program)
            .OrderBy(i => i.Order)
            .FirstOrDefault();
        if (pinned is null)
        {
            // 没有固定程序时退回默认程序打开
            foreach (var path in paths)
            {
                try { _services.Shell.OpenPath(path); }
                catch (Exception ex) { ToastService.Instance.Show($"打开失败：{ex.Message}", "error"); }
            }
            return;
        }
        foreach (var path in paths)
        {
            try
            {
                Process.Start(new ProcessStartInfo(pinned.Path)
                {
                    UseShellExecute = true,
                    Arguments = $"\"{path}\"",
                    WorkingDirectory = Path.GetDirectoryName(path) ?? string.Empty,
                });
            }
            catch (Exception ex)
            {
                ToastService.Instance.Show($"用固定程序打开失败：{ex.Message}", "error");
            }
        }
    }

    private void ImportToCapture(IReadOnlyList<string> paths)
    {
        var dir = _services.Config.Current.Capture.Dir;
        if (string.IsNullOrWhiteSpace(dir)) return;
        try
        {
            Directory.CreateDirectory(dir);
            foreach (var path in paths)
            {
                var target = Path.Combine(dir, Path.GetFileName(path));
                if (!string.Equals(target, path, StringComparison.OrdinalIgnoreCase))
                    File.Copy(path, target, overwrite: true);
            }
        }
        catch (Exception)
        {
            // 导入失败不阻断批注窗口打开
        }
    }
}
