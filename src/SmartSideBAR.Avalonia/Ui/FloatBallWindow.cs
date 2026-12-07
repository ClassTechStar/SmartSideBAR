// 悬浮球 (§6.14, 对齐 v1.1): floatball-icon 图元圆球 + 拖拽吸附 + 点击展开玻璃扇形菜单
// (白色 SVG 图标) + 双击开合侧栏。布局算法 = Core.FloatBallLayout (v1.1 逐函数移植)。
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Styling;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using SmartSideBAR.Core.Configuration;
using SmartSideBAR.Core.Design;
using SmartSideBAR.Core.FloatBall;
using SmartSideBAR.Windows.Native;

namespace SmartSideBAR.Avalonia.Ui;

public sealed class FloatBallWindow : Window
{
    private readonly ConfigService _config;
    private readonly string[] _actions;
    private readonly Action<string> _dispatch;
    private readonly Action _toggleSidebar;
    private readonly int _sizeDip;
    // B1: 跨屏 DPI 会变，_scale/_sizePx 不能构造时定死
    private int _sizePx;
    private double _scale;
    private readonly int _snapThreshold;

    private readonly Border _orb;
    private readonly Canvas _root = new();
    private readonly RectLike _workPx;      // 工作区 (物理像素)
    private bool _dragging;
    private bool _moved;
    private bool _expanded;
    private Point _pressPos;
    private PixelPoint _pressWindowPos;
    private PixelPoint _grabOffsetPx;
    private PixelPoint _restPosition;        // 收起态窗口位置 (物理像素) —— 展开/收起不得漂移
    private DateTime _lastTap = DateTime.MinValue;
    private readonly DispatcherTimer? _idleTimer;   // 闲时变暗 (config.floatBall.idleDelayMs/idleOpacity 首次接入)
    private readonly double _idleOpacity;
    private DragSample _lastScreenSample;   // P1-1: 上一次指针屏幕采样 (物理像素)
    private readonly DragThrottle _dragThrottle = new(16); // P1-C: 60fps 节流拖拽写窗口位置

    // P1-2: 扇形菜单的角度判定（死区 + 迟滞），替代"必须精确点中按钮"
    private readonly List<Button> _fanButtons = new();
    private readonly List<IBrush?> _fanBorders = new();
    private Point _fanCenter;               // 扇形原点（DIP，窗口内坐标）
    private (double X, double Y) _fanDir = (1, 1); // 扇形展开方向 (自由空间决定, 角度判定必须镜像)
    private int _selectedFan = FanArcSelector.None;
    // 注: 按钮命中路径的双触发防护由两道既有机制承担 —— Button 把 PointerReleased
    // 标记为已处理 (窗口级 OnRelease 不会收到) + OnRelease 的 IsPointerOver 守卫。

    /// <param name="workPx">侧栏所在显示器的工作区 (物理像素)。</param>
    /// <param name="scale">窗口 DPI 缩放 (物理 = DIP × scale)。</param>
    public FloatBallWindow(ConfigService config, FloatBallConfig cfg, RectLike workPx, double scale,
        Action<string> dispatch, Action toggleSidebar)
    {
        _config = config;
        _actions = [.. cfg.Actions];
        _dispatch = dispatch;
        _toggleSidebar = toggleSidebar;
        _sizeDip = cfg.Size;
        _scale = scale > 0 ? scale : 1.0;
        _sizePx = (int)Math.Round(_sizeDip * _scale);
        _snapThreshold = cfg.SnapThreshold;
        _workPx = workPx;

        // Avalonia 的 Width/Height 是 DIP, Position 是物理像素, 两者不可混用 (B3)。
        Width = _sizeDip;
        Height = _sizeDip;
        SystemDecorations = SystemDecorations.None;
        ShowInTaskbar = false;
        Topmost = true;
        Background = Brushes.Transparent;
        TransparencyLevelHint = [];
        ShowActivated = false;

        _orb = BuildOrb();
        _root.Children.Add(_orb);
        Content = _root;

        // 旧版本未设置位置时把 (0,0) 写进配置 → 球被钉在左上角。placed 未置位一律走默认位。
        var pos = FloatBallLayout.ResolveInitialPosition(
            cfg.Placed, (cfg.X, cfg.Y), _workPx, _sizePx, "right");
        // P0-1: 记录位置是否仍完整落在工作区内（拔屏/改分辨率/休眠唤醒后可能已越界）
        var restored = FloatBallPositionPolicy.Restore(
            pos.X, pos.Y, _sizePx, _sizePx,
            new WorkAreaRect(_workPx.X, _workPx.Y, _workPx.X + _workPx.Width, _workPx.Y + _workPx.Height),
            PrimaryWorkArea());
        Position = new PixelPoint(restored.X, restored.Y);
        if (restored.Reset)
        {
            // 越界: 用修正后的坐标回写配置, 下次启动不再漂
            var rel = FloatBallLayout.ToRelativePosition((restored.X, restored.Y), _workPx);
            _ = _config.Set("floatBall.x", rel.X);
            _ = _config.Set("floatBall.y", rel.Y);
            _ = _config.Set("floatBall.placed", true);
        }
        _restPosition = Position;

        PointerPressed += OnPress;
        PointerMoved += OnMove;
        PointerReleased += OnRelease;
        PointerEntered += (_, _) => Wake();
        PointerMoved += (_, _) => Wake();
        DoubleTapped += (_, _) =>
        {
            if (_expanded) CollapseFan(); // 双击的第一击可能已展开, 一并收起
            // floatBall.doubleClick 此前是无消费方的死配置
            switch (_config.Current.FloatBall.DoubleClick)
            {
                case "capture": _dispatch("capture"); break;
                case "none": break;
                default: _toggleSidebar(); break; // toggleSidebar
            }
        };

        // 闲时变暗: 指针停留超时后降到 idleOpacity, 交互即恢复
        _idleOpacity = cfg.IdleOpacity;
        if (cfg.IdleDelayMs > 0 && cfg.IdleOpacity < 1)
        {
            _idleTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(cfg.IdleDelayMs) };
            _idleTimer.Tick += (_, _) =>
            {
                if (_expanded || _dragging)
                {
                    Wake();
                    return;
                }
                AnimateOrbOpacity(_idleOpacity);
            };
            _idleTimer.Start();
        }

        // P1-3: 置顶但不抢焦点 —— 点击悬浮球时焦点留在教师当前输入处（PPT 放映 / 白板书写）
        Opened += (_, _) =>
        {
            ApplyNoActivate();
            // 部分 Win32 后端会在 Show 时按系统记忆覆盖 Position，Show 后再落一次
            Position = _restPosition;
        };
    }

    /// <summary>给本窗口加上 WS_EX_NOACTIVATE。失败静默（不影响主流程）。</summary>
    private void ApplyNoActivate()
    {
        try
        {
            var handle = TryGetPlatformHandle()?.Handle ?? 0;
            if (handle != 0) global::SmartSideBAR.Windows.Native.Win32WindowStyle.SetNoActivate(handle);
        }
        catch
        {
            // 样式设置失败不影响悬浮球可用性
        }
    }

    /// <summary>任意交互后恢复不透明并重置闲时计时。</summary>
    private void Wake()
    {
        _idleTimer?.Stop();
        _idleTimer?.Start();
        if (_orb.Opacity < 1) AnimateOrbOpacity(1);
    }

    private void AnimateOrbOpacity(double target)
    {
        var appearance = _config.Current.Appearance;
        if (appearance.ReduceMotion)
        {
            _orb.Opacity = target;
            return;
        }
        var anim = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(DesignTokens.Current.Motion.AnimMs),
            Easing = new CubicEaseOut(),
            FillMode = FillMode.Forward,
            Children =
            {
                new KeyFrame { Cue = new Cue(0), Setters = { new Setter(Visual.OpacityProperty, _orb.Opacity) } },
                new KeyFrame { Cue = new Cue(1), Setters = { new Setter(Visual.OpacityProperty, target) } },
            },
        };
        _ = anim.RunAsync(_orb);
    }

    private Border BuildOrb()
    {
        // v1.1 v7: 悬浮球 = floatball-icon.png 铺满正圆 + 边光环
        var orbIcon = new Image
        {
            Source = new Bitmap(AssetLoader.Open(new Uri("avares://SmartSideBAR.Avalonia/Assets/floatball-icon.png"))),
            Stretch = Stretch.UniformToFill,
        };

        // 边光环: 1.5px 白色渐变环 (v1.1 v7 ::after rim light 近似)
        var rim = new Border
        {
            CornerRadius = new CornerRadius(_sizeDip / 2.0),
            BorderThickness = new Thickness(1.5),
            Child = orbIcon,
            ClipToBounds = true,
        };
        rim.BorderBrush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.Parse("#E6FFFFFF"), 0),
                new GradientStop(Color.Parse("#52FFFFFF"), 0.18),
                new GradientStop(Color.Parse("#1AFFFFFF"), 0.4),
                new GradientStop(Color.Parse("#33FFFFFF"), 0.62),
                new GradientStop(Color.Parse("#ADFFFFFF"), 1),
            },
        };

        var orb = new Border
        {
            Width = _sizeDip,
            Height = _sizeDip,
            CornerRadius = new CornerRadius(_sizeDip / 2.0),
            // v1.1 v7: 0 12px 40px 0.25 + 0 2px 8px 0.12
            BoxShadow = BoxShadows.Parse("0 12 40 #40000000, 0 2 8 #1F000000"),
            Child = rim,
            ClipToBounds = true,
        };
        // P1-E: 悬浮球是纯图标交互，补 UIA 名称供讲述人读出
        AutomationProperties.SetName(orb, "悬浮球：拖动移动，单击展开快捷菜单");
        return orb;
    }

    // ---- 拖拽 / 点击 ----

    private void OnPress(object? s, PointerPressedEventArgs e)
    {
        RefreshScaleIfNeeded();
        var p = e.GetCurrentPoint(this);
        if (!p.Properties.IsLeftButtonPressed) return;
        Wake();
        _dragging = true;
        _moved = false;
        _pressPos = p.Position;
        _pressWindowPos = Position;
        // 抓取点在窗口内的物理偏移, 拖动时窗口位置 = 光标屏幕坐标 - 该偏移
        _grabOffsetPx = new PixelPoint(
            (int)Math.Round(_pressPos.X * _scale),
            (int)Math.Round(_pressPos.Y * _scale));
        e.Pointer.Capture(this);
    }

    private void OnMove(object? s, PointerEventArgs e)
    {
        // P1-2: 展开态走角度判定 —— 朝某个方向移动即选中，不必精确点中按钮
        if (_expanded)
        {
            UpdateFanSelection(e.GetCurrentPoint(this).Position);
            return;
        }
        if (!_dragging) return;
        RefreshScaleIfNeeded();
        var p = e.GetCurrentPoint(this).Position;
        // B22: 不能用「相对窗口的指针位移」累加位置, 窗口本身又跟着指针移动,
        // 否则算出的只是相对按下点的差, 窗口会被反复拉回, 拖动只能走一小段。
        // 改用「指针屏幕坐标 - 抓取偏移」直接定位 (物理像素)。
        var screen = this.PointToScreen(p);
        // P1-1: 位移换算集中在边界做一次（上一窗口位置 + 两次屏幕采样 × 缩放）
        var target = PointerDrag.Target(
            new DragSample(Position.X, Position.Y),
            _lastScreenSample,
            new DragSample(screen.X, screen.Y),
            _scale);
        _lastScreenSample = new DragSample(screen.X, screen.Y);
        var dxPx = screen.X - _pressWindowPos.X - _grabOffsetPx.X;
        var dyPx = screen.Y - _pressWindowPos.Y - _grabOffsetPx.Y;
        // P1-1: 阈值判定沿用"按下点位移"，超过阈值才认为是在拖
        if (!_moved && PointerDrag.Exceeds(
                new DragSample(_pressWindowPos.X, _pressWindowPos.Y),
                new DragSample(screen.X, screen.Y),
                (int)Math.Round(6 * _scale))) _moved = true;
        if (_moved && !_expanded && _dragThrottle.ShouldApply(Environment.TickCount64))
        {
            Position = new PixelPoint(target.X - _grabOffsetPx.X, target.Y - _grabOffsetPx.Y);
        }
    }

    /// <summary>B1: 拖拽/按下时同步当前屏 DPI（Avalonia 的 RenderScaling 随窗口所在屏变化）。</summary>
    private void RefreshScaleIfNeeded()
    {
        var scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? _scale;
        if (scaling > 0 && Math.Abs(scaling - _scale) > 0.001) ApplyScale(scaling);
    }

    /// <summary>B1: 按新 DPI 更新像素尺寸与位移换算；展开态不缩放球体本身。</summary>
    internal void ApplyScale(double scaling)
    {
        if (scaling <= 0) return;
        _scale = scaling;
        _sizePx = (int)Math.Round(_sizeDip * _scale);
        if (!_expanded)
        {
            Width = _sizeDip;
            Height = _sizeDip;
        }
    }

    internal double ScaleForTest => _scale;

    internal int SizePxForTest => _sizePx;

    /// <summary>测试钩子：模拟点击球体展开扇形菜单（跳过指针交互）。</summary>
    internal void ExpandFanForTest() => ExpandFan();

    internal void CollapseFanForTest() => CollapseFan();

    internal int FanButtonCountForTest => _fanButtons.Count;

    /// <summary>
    /// 球当前所在显示器的工作区（物理像素）。多显示器下拖到副屏后，
    /// 吸附与扇形展开都必须以当前屏为边界，否则松手就被拉回侧栏所在屏。
    /// </summary>
    private RectLike CurrentWorkArea()
    {
        try
        {
            var (x, y, w, h) = Win32Display.WorkAreaFromPoint(
                Position.X + _sizePx / 2, Position.Y + _sizePx / 2);
            if (w > 0 && h > 0) return new RectLike(x, y, w, h);
        }
        catch
        {
            // 查询失败回退构造时的工作区
        }
        return _workPx;
    }

    /// <summary>P0-1: 主屏工作区（越界回中时的落点）。</summary>
    private static WorkAreaRect PrimaryWorkArea()
    {
        try
        {
            var (x, y, w, h) = global::SmartSideBAR.Windows.Native.Win32Display.PrimaryWorkAreaPx();
            return new WorkAreaRect(x, y, x + w, y + h);
        }
        catch
        {
            // 取不到时给一个保守的主屏左上角区域
            return new WorkAreaRect(0, 0, 1920, 1080);
        }
    }

    /// <summary>
    /// P1-2: 按指针相对扇形原点的角度选中一项（死区 + 迟滞），并更新高亮。
    /// 朝某个方向移动即选中，回到死区内即取消 —— 不必精确点中 46px 的按钮。
    /// </summary>
    private void UpdateFanSelection(Point p)
    {
        if (_fanButtons.Count == 0) return;
        // 关键: 按钮坐标已经过 Dir 镜像, 角度判定必须同样镜像 —— 否则默认摆位
        // (右缘中下, Dir=(-1,-1), 扇面朝左上) 下角度恒落在弧段之外, 选择完全失效
        var dx = (p.X - _fanCenter.X) * _fanDir.X;
        var dy = (p.Y - _fanCenter.Y) * _fanDir.Y;
        var index = FanArcSelector.Select(
            dx, dy, _fanButtons.Count,
            FloatBallLayout.FanStartDeg, FloatBallLayout.FanSweepDeg,
            _selectedFan, FloatBallLayout.FanDeadZoneDip);

        if (index == _selectedFan) return;

        // 复原上一项
        if (_selectedFan >= 0 && _selectedFan < _fanButtons.Count)
        {
            _fanButtons[_selectedFan].BorderBrush = _fanBorders[_selectedFan];
            _fanButtons[_selectedFan].BorderThickness = new Thickness(1.5);
        }
        _selectedFan = index;
        if (index >= 0 && index < _fanButtons.Count)
        {
            _fanButtons[index].BorderBrush = SelectedFanBorder;
            _fanButtons[index].BorderThickness = new Thickness(2.5);
        }
    }

    private static readonly IBrush SelectedFanBorder = new SolidColorBrush(Colors.White);

    private void OnRelease(object? s, PointerEventArgs e)
    {
        // P1-2: 展开态按角度结果派发；指针正落在某个扇项上时交给按钮 Click，避免重复触发
        if (_expanded)
        {
            _dragging = false;
            Wake();
            if (_fanButtons.Any(b => b.IsPointerOver)) return;
            var picked = _selectedFan >= 0 && _selectedFan < _actions.Length
                ? _actions[_selectedFan]
                : null;
            CollapseFan();
            if (picked is not null) _dispatch(picked);
            return;
        }

        if (!_dragging) return;
        _dragging = false;
        Wake();
        if (_moved && !_expanded)
        {
            // 吸附 (v1.1 SnapToEdges 语义, 物理像素); 以球当前所在屏为边界
            var area = CurrentWorkArea();
            var snapped = FloatBallLayout.SnapToEdges(
                (Position.X, Position.Y), (_sizePx, _sizePx), area, _snapThreshold);
            Position = new PixelPoint(snapped.X, snapped.Y);
            _restPosition = Position;
            // P1: 持久化位置到配置, 存「相对工作区偏移」, 与 ResolveBallPosition 的读法对称
            var rel = FloatBallLayout.ToRelativePosition((snapped.X, snapped.Y), area);
            _ = _config.Set("floatBall.x", rel.X);
            _ = _config.Set("floatBall.y", rel.Y);
            _ = _config.Set("floatBall.placed", true);
            return;
        }
        // 双击的第一击: 250ms 内第二击由 DoubleTapped 处理
        var sinceLast = DateTime.UtcNow - _lastTap;
        _lastTap = DateTime.UtcNow;
        if (sinceLast.TotalMilliseconds < 260) return;
        ToggleFan();
    }

    // ---- 扇形菜单 ----

    private void ToggleFan() { if (_expanded) CollapseFan(); else ExpandFan(); }

    private void ExpandFan()
    {
        var count = Math.Max(1, _actions.Length);
        // Core 已提供带 DPI 补偿的布局求解 (物理像素窗口 + DIP 球体偏移), 不再手算 (B3 修复)
        var (layout, win) = FanLayoutComputer.ComputeFanLayout(
            (Position.X, Position.Y), _sizeDip, CurrentWorkArea(), count, _scale);

        Width = win.Width / _scale;
        Height = win.Height / _scale;
        Position = new PixelPoint(win.X, win.Y);

        _root.Children.Clear();
        _root.Children.Add(_orb);
        Canvas.SetLeft(_orb, layout.BallOffset.X);
        Canvas.SetTop(_orb, layout.BallOffset.Y);

        var centerX = layout.BallOffset.X + _sizeDip / 2.0;
        var centerY = layout.BallOffset.Y + _sizeDip / 2.0;
        // P1-2: 记录扇形原点与项列表，供角度判定使用
        _fanCenter = new Point(centerX, centerY);
        _fanDir = layout.Dir;
        _fanButtons.Clear();
        _fanBorders.Clear();
        _selectedFan = FanArcSelector.None;

        for (var i = 0; i < count; i++)
        {
            var action = _actions[i];
            var (ox, oy) = FloatBallLayout.FanItemOffset(i, count, layout.Radius, layout.Dir);
            var backgroundColor = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse("#57FFFFFF"), 0),
                    new GradientStop(Color.Parse("#1FFFFFFF"), 0.42),
                    new GradientStop(Color.Parse("#0DFFFFFF"), 0.58),
                    new GradientStop(Color.Parse("#38FFFFFF"), 1),
                },
            };
            var button = new Button
            {
                Width = FloatBallLayout.FanItemSize,
                Height = FloatBallLayout.FanItemSize,
                CornerRadius = new CornerRadius(FloatBallLayout.FanItemSize / 2.0),
                Padding = new Thickness(0),
                Background = backgroundColor,
                BorderThickness = new Thickness(1.5),
                HorizontalContentAlignment = global::Avalonia.Layout.HorizontalAlignment.Center,
                // B4  图标在构造时直接赋值, 不依赖布局完成后的可视树遍历
                Content = new Image
                {
                    Width = 26,
                    Height = 26,
                    Source = SvgIcons.Load(action, white: true),
                    HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Center,
                    VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
                },
            };
            // v1.2 v7 边光环: 1.5px 白色渐变环 (Button 无 BoxShadow, 靠 BorderBrush 近似)
            button.BorderBrush = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse("#D9FFFFFF"), 0),
                    new GradientStop(Color.Parse("#47FFFFFF"), 0.18),
                    new GradientStop(Color.Parse("#14FFFFFF"), 0.4),
                    new GradientStop(Color.Parse("#29FFFFFF"), 0.62),
                    new GradientStop(Color.Parse("#99FFFFFF"), 1),
                },
            };
            // P1-E: 扇形项无文字标签，按动作 id 补可读名称
            AutomationProperties.SetName(button, ActionDisplayName(action));
            button.Click += (_, _) =>
            {
                // 精确点中按钮仍可触发（触屏直接点选）；置位避免释放判定再触发一次
                CollapseFan();
                _dispatch(action);
            };
            _fanButtons.Add(button);
            _fanBorders.Add(button.BorderBrush);
            Canvas.SetLeft(button, centerX + ox - FloatBallLayout.FanItemSize / 2.0);
            Canvas.SetTop(button, centerY + oy - FloatBallLayout.FanItemSize / 2.0);
            _root.Children.Add(button);
            PlayFanIn(button, i);
        }
        _expanded = true;
    }

    /// <summary>
    /// 扇形菜单逐项入场: 淡入, 每项交错 staggerMs (令牌驱动)。
    /// 注: 不再对 RenderTransform 做缩放动画 —— Avalonia 的 TransformAnimator 不对外开放，
    /// 直接动画 ScaleTransform 会抛 InvalidCastException 结束整个进程（v1.8.3 崩溃）。
    /// </summary>
    private void PlayFanIn(Button button, int index)
    {
        var motion = DesignTokens.Current.Motion;
        if (_config.Current.Appearance.ReduceMotion)
        {
            button.Opacity = 1;
            return;
        }
        button.Opacity = 0;
        var delay = TimeSpan.FromMilliseconds(motion.StaggerMs * index);
        var appear = new Animation
        {
            Delay = delay,
            Duration = TimeSpan.FromMilliseconds(motion.AnimMs),
            Easing = new CubicEaseOut(),
            FillMode = FillMode.Forward,
            Children =
            {
                new KeyFrame { Cue = new Cue(0), Setters = { new Setter(Visual.OpacityProperty, 0d) } },
                new KeyFrame { Cue = new Cue(1), Setters = { new Setter(Visual.OpacityProperty, 1d) } },
            },
        };
        _ = appear.RunAsync(button);
    }

    /// <summary>收起: 窗口缩回球体尺寸, 位置与 Canvas 偏移都必须复位,
    /// 否则球会被画在 (panel/2 - r, panel/2 - r) 而窗口只有球那么大 → 球不可见 (B2 修复)。</summary>
    private void CollapseFan()
    {
        _expanded = false;
        Width = _sizeDip;
        Height = _sizeDip;
        Position = _restPosition;
        _root.Children.Clear();
        _root.Children.Add(_orb);
        Canvas.SetLeft(_orb, 0);
        Canvas.SetTop(_orb, 0);
    }

    /// <summary>P1-E: 扇形动作 id → 讲述人可读名称。</summary>
    private static string ActionDisplayName(string action) => action switch
    {
        "capture" => "区域截图",
        "annotate" => "批注",
        "longshot" => "长截图",
        "record" => "录屏",
        "miniboard" => "板中板",
        "taskmgr" => "任务管理器",
        "settings" => "设置",
        // 实际路由: sidebar/floatball = 显示/隐藏悬浮球 (WindowRouter); 避免讲述人读出英文 id
        "sidebar" or "floatball" => "显示/隐藏悬浮球",
        "openSidebar" => "打开侧栏",
        _ => action,
    };
}
