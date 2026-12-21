// 独立计时窗（S1）：置顶小窗大字显示，与 TimerPanel 共用 TimerHost.Timer。
// 关闭窗口不会重置计时（计时继续走，到点通知由 TimerHost.Tick 统一触发）。
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using SmartSideBAR.Core.Timers;

namespace SmartSideBAR.Avalonia.Ui;

internal sealed class TimerWindow : Window
{
    private readonly Palette _p;
    private readonly TextBlock _time;
    private readonly TextBlock _state;
    private readonly Button _toggle;
    private readonly DispatcherTimer _timer;

    public TimerWindow()
    {
        _p = AppTheme.CurrentM3();
        RequestedThemeVariant = _p.Dark
            ? global::Avalonia.Styling.ThemeVariant.Dark
            : global::Avalonia.Styling.ThemeVariant.Light;

        Title = "课堂计时";
        Width = 340;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        ShowInTaskbar = false;
        Background = new SolidColorBrush(_p.PanelBg);

        _time = M3.Type(new TextBlock
        {
            Text = "05:00",
            HorizontalAlignment = HorizontalAlignment.Center,
            Foreground = new SolidColorBrush(_p.Text),
        }, M3TypeScale.HeadlineLarge);
        _time.FontSize = 56;

        _state = M3.Type(new TextBlock
        {
            Text = "就绪",
            HorizontalAlignment = HorizontalAlignment.Center,
            Foreground = new SolidColorBrush(_p.Muted),
        }, M3TypeScale.BodyMedium);

        _toggle = M3.Button("开始", _p, Toggle);
        _toggle.HorizontalAlignment = HorizontalAlignment.Center;
        var reset = M3.Button("重置", _p, () => { TimerHost.Reset(); Refresh(); }, M3ButtonKind.Outlined);
        reset.HorizontalAlignment = HorizontalAlignment.Center;
        var close = M3.Button("关闭", _p, Close, M3ButtonKind.Text);
        close.HorizontalAlignment = HorizontalAlignment.Center;

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children = { _toggle, reset, close },
        };

        Content = new Border
        {
            Padding = new Thickness(24),
            Child = new StackPanel { Spacing = 12, Children = { _time, _state, buttons } },
        };

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) =>
        {
            TimerHost.Tick();
            Refresh();
        };
        _timer.Start();
        Refresh();
    }

    protected override void OnClosed(EventArgs e)
    {
        _timer.Stop();
        base.OnClosed(e);
    }

    private void Toggle()
    {
        var state = TimerHost.Timer.State;
        if (state == TimerState.Running) TimerHost.Pause();
        else if (state == TimerState.Finished) TimerHost.Reset();
        else TimerHost.Start();
        Refresh();
    }

    private void Refresh()
    {
        var snap = TimerHost.Snapshot();
        var t = snap.Mode == TimerMode.Countdown ? snap.Remaining : snap.Elapsed;
        var total = (int)Math.Floor(t.TotalSeconds);
        _time.Text = $"{total / 60:00}:{total % 60:00}";
        _state.Text = snap.State switch
        {
            TimerState.Running => "计时中",
            TimerState.Paused => "已暂停",
            TimerState.Finished => "已结束",
            _ => "就绪",
        };
        _toggle.Content = snap.State switch
        {
            TimerState.Running => "暂停",
            TimerState.Paused => "继续",
            _ => "开始",
        };
    }
}
