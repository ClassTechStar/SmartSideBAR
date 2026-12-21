// 聚光灯 / 放大镜覆盖层（方案 §6.1 / §6.2 / §6.3）。
//
// 设计：
//   · 底层放一张屏幕快照作底图（与 OverlayWindow 同思路：分层透明在大面积窗口下不可靠）；
//   · 聚光：区域外压暗（默认 #C000000），区域内保持原样；「透明聚光」只描边不压暗；
//   · 放大镜：把「光孔中心 / 倍数」那一小块屏幕重新抓一次放大画进光孔 —— 真放大，不是拉伸整屏；
//   · 焦点引导：聚光到目标窗口 800ms 后自动淡出（reduceMotion 下直接显示不动画）。
//
// 交互：光孔内拖动 = 移动；右下角手柄 = 缩放；Esc 关闭；Enter 确认。
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using SmartSideBAR.Core.Overlay;
using SmartSideBAR.Windows.AppBar;
using SmartSideBAR.Windows.Capture;
using SmartSideBAR.Windows.Native;

namespace SmartSideBAR.Avalonia.Ui;

public enum SpotlightMode
{
    Dim,
    Magnify,
}

public sealed class SpotlightWindow : Window
{
    private const double HandleSizeDip = 20;

    private readonly ICaptureApi _capture;
    private readonly SpotlightMode _mode;
    private readonly double _dimAlpha;
    private readonly bool _transparent;
    private readonly double _factor;
    private readonly TimeSpan? _autoClose;

    private Canvas _canvas = null!;
    private Border _hole = null!;
    private readonly List<Border> _bands = [];
    private Image? _zoomImage;
    /// <summary>底图快照：只在打开时抓一次（每次拖动重抓整屏会卡到无法拖动）。</summary>
    private global::Avalonia.Media.Imaging.Bitmap? _snapshot;
    /// <summary>上一次重绘时刻（30fps 上限）。</summary>
    private DateTimeOffset _lastRebuild = DateTimeOffset.MinValue;

    private SpotlightRegion _region;
    private Point _dragStart;
    private SpotlightRegion _dragOrigin;
    private bool _moving;
    private bool _resizing;

    public SpotlightWindow(
        ICaptureApi capture,
        SpotlightMode mode,
        SpotlightRegion region,
        double dimAlpha = 0.75,
        bool transparent = false,
        double factor = 2.0,
        TimeSpan? autoCloseAfter = null)
    {
        _capture = capture;
        _mode = mode;
        _dimAlpha = Math.Clamp(dimAlpha, 0, 1);
        _transparent = transparent;
        _factor = Math.Max(1, factor);
        _autoClose = autoCloseAfter;
        _region = region;

        OverlayGate.Enter();
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        SystemDecorations = SystemDecorations.None;
        ShowInTaskbar = false;
        CanResize = false;
        Background = Brushes.Transparent;
        TransparencyLevelHint = [];

        _canvas = new Canvas();
        Content = _canvas;

        KeyDown += (_, args) =>
        {
            if (args.Key == Key.Escape) Close();
            else if (args.Key == Key.Enter) Close();
        };
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        FillPrimaryMonitor();
        _snapshot = TrySnapshot();
        Rebuild();
    }

    protected override void OnClosed(EventArgs e)
    {
        OverlayGate.Exit();
        base.OnClosed(e);
    }

    /// <summary>铺满主屏（物理像素 → DIP）。</summary>
    private void FillPrimaryMonitor()
    {
        var (x, y, w, h) = Win32Display.PrimaryMonitorRectPx();
        var scale = Win32Display.GetScaling(TryGetPlatformHandle()?.Handle ?? 0);
        if (scale <= 0) scale = 1.0;
        Position = new PixelPoint(x, y);
        Width = w / scale;
        Height = h / scale;
    }

    /// <summary>空区域 → 屏幕中央的默认光孔（约屏宽/屏高的三分之一）。</summary>
    private SpotlightRegion ResolveRegion()
    {
        if (!_region.IsEmpty) return _region;
        var w = Width * 0.34;
        var h = Height * 0.34;
        return new SpotlightRegion((Width - w) / 2, (Height - h) / 2, w, h);
    }

    /// <summary>重建可视内容：底图 + 遮罩带 + 光孔（+ 放大内容）。</summary>
    private void Rebuild()
    {
        _canvas.Children.Clear();
        _bands.Clear();

        var screenW = Width;
        var screenH = Height;
        if (screenW <= 0 || screenH <= 0) return;
        _region = ResolveRegion();

        // 底图：整屏快照
        if (_snapshot is { } shot)
        {
            _canvas.Children.Add(new Image
            {
                Source = shot,
                Stretch = Stretch.Fill,
                Width = screenW,
                Height = screenH,
                IsHitTestVisible = false,
            });
        }

        // 遮罩带：区域外压暗（透明聚光 = 只描边不压暗）
        if (!_transparent)
        {
            var brush = new SolidColorBrush(Color.FromArgb((byte)Math.Round(_dimAlpha * 255), 0, 0, 0));
            foreach (var band in SpotlightGeometry.DimBands(_region, screenW, screenH))
            {
                var border = new Border
                {
                    Background = brush,
                    Width = band.Width,
                    Height = band.Height,
                    IsHitTestVisible = false,
                };
                Canvas.SetLeft(border, band.X);
                Canvas.SetTop(border, band.Y);
                _canvas.Children.Add(border);
                _bands.Add(border);
            }
        }

        // 光孔描边
        _hole = new Border
        {
            BorderBrush = new SolidColorBrush(M3.Role(M3ColorRole.Primary)),
            BorderThickness = new Thickness(2),
            Background = Brushes.Transparent,
            Width = _region.Width,
            Height = _region.Height,
        };
        Canvas.SetLeft(_hole, _region.X);
        Canvas.SetTop(_hole, _region.Y);
        _canvas.Children.Add(_hole);

        // 放大镜：重新抓中心小区域，画进光孔
        if (_mode == SpotlightMode.Magnify)
        {
            var zoom = CaptureZoom();
            if (zoom is not null)
            {
                _zoomImage = new Image
                {
                    Source = zoom,
                    Stretch = Stretch.Fill,
                    Width = _region.Width,
                    Height = _region.Height,
                    IsHitTestVisible = false,
                };
                Canvas.SetLeft(_zoomImage, _region.X);
                Canvas.SetTop(_zoomImage, _region.Y);
                _canvas.Children.Add(_zoomImage);
            }
        }

        // 右下角缩放手柄
        var handle = new Border
        {
            Background = new SolidColorBrush(M3.Role(M3ColorRole.Primary)),
            Width = HandleSizeDip,
            Height = HandleSizeDip,
            CornerRadius = new CornerRadius(4),
            Cursor = new Cursor(StandardCursorType.SizeAll),
        };
        Canvas.SetLeft(handle, _region.Right - HandleSizeDip);
        Canvas.SetTop(handle, _region.Bottom - HandleSizeDip);
        _canvas.Children.Add(handle);
    }

    private Bitmap? TrySnapshot()
    {
        try
        {
            using var bmp = _capture.CaptureMonitor(0);
            if (bmp is null) return null;
            using var ms = new MemoryStream();
            bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            ms.Position = 0;
            return new Bitmap(ms);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>抓取「光孔中心 / 倍数」那块屏幕，放大后画进光孔。</summary>
    private Bitmap? CaptureZoom()
    {
        try
        {
            var scaling = Win32Display.GetScaling(TryGetPlatformHandle()?.Handle ?? 0);
            if (scaling <= 0) scaling = 1.0;

            var srcW = Math.Max(8, _region.Width / _factor);
            var srcH = Math.Max(8, _region.Height / _factor);
            var centerX = (_region.X + _region.Width / 2) * scaling;
            var centerY = (_region.Y + _region.Height / 2) * scaling;
            var rect = new AppBarRect(
                (int)(centerX - srcW * scaling / 2),
                (int)(centerY - srcH * scaling / 2),
                (int)(srcW * scaling),
                (int)(srcH * scaling));

            using var bmp = _capture.CaptureRegion(rect);
            if (bmp is null) return null;
            using var ms = new MemoryStream();
            bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            ms.Position = 0;
            return new Bitmap(ms);
        }
        catch (Exception)
        {
            return null;
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        var p = e.GetCurrentPoint(this);
        if (!p.Properties.IsLeftButtonPressed) return;
        _dragStart = p.Position;
        _dragOrigin = _region;
        var local = new Point(p.Position.X - _region.X, p.Position.Y - _region.Y);
        _resizing = local.X >= _region.Width - HandleSizeDip && local.Y >= _region.Height - HandleSizeDip;
        _moving = !_resizing
            && local.X >= 0 && local.Y >= 0
            && local.X <= _region.Width && local.Y <= _region.Height;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (!_moving && !_resizing) return;
        if (e.Pointer.Captured != this) return;
        var p = e.GetCurrentPoint(this).Position;
        var dx = p.X - _dragStart.X;
        var dy = p.Y - _dragStart.Y;

        if (_resizing)
        {
            var width = Math.Max(80, _dragOrigin.Width + dx);
            var height = Math.Max(60, _dragOrigin.Height + dy);
            _region = _dragOrigin with { Width = width, Height = height };
        }
        else
        {
            _region = _dragOrigin with { X = _dragOrigin.X + dx, Y = _dragOrigin.Y + dy };
        }

        // 30fps 上限: 拖动时不必每帧重画（重画含一次区域截图）
        var now = DateTimeOffset.UtcNow;
        if (now - _lastRebuild < TimeSpan.FromMilliseconds(33)) return;
        _lastRebuild = now;
        Rebuild();
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (!_moving && !_resizing) return;
        _moving = false;
        _resizing = false;
        e.Pointer.Capture(null);
        e.Handled = true;
    }
}
