// 放映面板 VM（方案 §5.4 / §5.5）：翻页 + 黑屏/白屏 + 缩略图跳页。
// 面板只发命令、读状态；翻页限流在 PresentationService 内部（PageTurnGate），
// 缩略图分批生成（每批最多 N 张），避免 >80 页时卡住 UI。
using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SmartSideBAR.Avalonia.ViewModels;
using SmartSideBAR.Core.Overlay;
using SmartSideBAR.Core.Presentation;
using SmartSideBAR.Windows.Presentation;

namespace SmartSideBAR.Avalonia.Ui.Panels.ViewModels;

internal sealed record ThumbnailRow(
    int Index,
    string PageText,
    IImage? Image,
    bool IsCurrent,
    RelayCommand Goto);

internal sealed class PresentationPanelViewModel : PanelViewModel
{
    private readonly IPresentationService _presentation;
    private readonly int _batchSize;
    private readonly int _maxCount;
    private readonly Dictionary<int, byte[]> _thumbs = [];
    private int _thumbTotal = -1;
    private int _nextBatchStart;

    public PresentationPanelViewModel(SidebarServices services, Palette palette) : base(services, palette)
    {
        _presentation = services.Presentation;
        var cfg = services.Config.Current.Presentation;
        _batchSize = Math.Max(1, cfg.ThumbnailBatchSize);
        _maxCount = Math.Max(1, cfg.ThumbnailMaxCount);

        NextCommand = new RelayCommand(_ => Run(() => _presentation.Next()));
        PrevCommand = new RelayCommand(_ => Run(() => _presentation.Previous()));
        FirstCommand = new RelayCommand(_ => Run(() => _presentation.Goto(0)));
        LastCommand = new RelayCommand(_ => Run(() => _presentation.Goto(Math.Max(0, _presentation.SlideCount - 1))));
        BlackCommand = new RelayCommand(_ => Run(() => _presentation.Black()));
        WhiteCommand = new RelayCommand(_ => Run(() => _presentation.White()));
        GotoCommand = new RelayCommand(p =>
        {
            if (p is int index) Run(() => _presentation.Goto(index));
        });
    }

    public ObservableCollection<ThumbnailRow> Thumbnails { get; } = [];

    public string StatusText { get; private set; } = "未检测到放映";
    public string PositionText { get; private set; } = "";
    public bool IsActive { get; private set; }
    public bool CanGoto { get; private set; }
    public bool CanBlack { get; private set; }
    public bool CanWhite { get; private set; }
    public bool HasThumbnails => Thumbnails.Count > 0;

    public RelayCommand NextCommand { get; }
    public RelayCommand PrevCommand { get; }
    public RelayCommand FirstCommand { get; }
    public RelayCommand LastCommand { get; }
    public RelayCommand BlackCommand { get; }
    public RelayCommand WhiteCommand { get; }
    public RelayCommand GotoCommand { get; }

    public override void Reload()
    {
        var state = _presentation.State;
        var caps = _presentation.Capabilities;
        var count = _presentation.SlideCount;
        var index = _presentation.CurrentIndex;

        IsActive = state == PresentationState.ControllerReady;
        CanGoto = caps.Has(PresentationCapabilities.Goto) && count > 0;
        CanBlack = caps.Has(PresentationCapabilities.Black);
        CanWhite = caps.Has(PresentationCapabilities.White);

        StatusText = IsActive
            ? $"已接入放映 · {(_presentation.LastFailure is null ? "翻页就绪" : _presentation.LastFailure.Title)}"
            : state == PresentationState.SlideshowDetected
                ? "检测到放映窗口，正在接入演示软件…"
                : state == PresentationState.Ended
                    ? "放映已结束"
                    : "未检测到放映。请先在 PowerPoint / WPS 里按 F5 开始放映。";

        PositionText = count > 0 ? $"{index + 1} / {count}" : "";

        SyncThumbnails(count, index);
        Raise(nameof(StatusText));
        Raise(nameof(PositionText));
        Raise(nameof(IsActive));
        Raise(nameof(CanGoto));
        Raise(nameof(CanBlack));
        Raise(nameof(CanWhite));
    }

    /// <summary>按批生成缩略图：一批最多 batchSize 张，全部生成完就不再占 UI 线程。</summary>
    private void SyncThumbnails(int slideCount, int currentIndex)
    {
        var total = Math.Min(slideCount, _maxCount);
        if (total != _thumbTotal)
        {
            _thumbTotal = total;
            _nextBatchStart = 0;
            _thumbs.Clear();
            Thumbnails.Clear();
        }
        if (total <= 0)
        {
            if (Thumbnails.Count > 0) Thumbnails.Clear();
            Raise(nameof(HasThumbnails));
            return;
        }

        var batch = SpotlightGeometry.BatchWindow(total, _nextBatchStart, _maxCount, _batchSize);
        if (batch.Count == 0)
        {
            if (_thumbs.Count != Thumbnails.Count || !_thumbRowsMatch(currentIndex)) RebuildRows(currentIndex);
            return;
        }
        _nextBatchStart = batch[^1] + 1;

        // 缩略图导出 = COM + 文件 IO + PNG 编码, 放 UI 线程会卡住整个侧栏 →
        // 挪到后台线程, 回到 UI 线程再建 Bitmap（同一刻只跑一批）。
        if (_thumbBusy) return;
        _thumbBusy = true;
        var pending = batch.ToArray();
        _ = Task.Run(() =>
        {
            var fetched = new List<(int Index, byte[] Png)>();
            foreach (var index in pending)
            {
                if (_presentation.TryGetThumbnail(index, out var png)) fetched.Add((index, png));
            }
            return fetched;
        }).ContinueWith(task =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                _thumbBusy = false;
                if (task.Status == TaskStatus.RanToCompletion)
                {
                    foreach (var (index, png) in task.Result) _thumbs[index] = png;
                }
                RebuildRows(_presentation.CurrentIndex);
            });
        });
    }

    /// <summary>是否有一批缩略图正在后台生成。</summary>
    private bool _thumbBusy;

    private int _rowsCurrentIndex = -1;

    private bool _thumbRowsMatch(int currentIndex) => _rowsCurrentIndex == currentIndex;

    private void RebuildRows(int currentIndex)
    {
        Thumbnails.Clear();
        foreach (var index in _thumbs.Keys.OrderBy(i => i))
        {
            Thumbnails.Add(new ThumbnailRow(
                index,
                $"{index + 1}",
                CreateImage(_thumbs[index]),
                index == currentIndex,
                new RelayCommand(_ => Run(() => _presentation.Goto(index)))));
        }
        _rowsCurrentIndex = currentIndex;
        Raise(nameof(HasThumbnails));
    }

    private static IImage? CreateImage(byte[] png)
    {
        try
        {
            using var ms = new MemoryStream(png);
            return new Bitmap(ms);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>执行一个放映动作；失败用三段式提示（不抛到 UI）。</summary>
    private void Run(Func<bool> action)
    {
        var ok = action();
        if (!ok && _presentation.LastFailure is { } failure)
        {
            ToastService.Instance.Show(failure.ToDisplayString(), "error");
        }
        Reload();
    }
}
