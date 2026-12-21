// 课堂计时面板 VM（S1）：共享 TimerHost，面板只做显示与指令转发。
// 到点、暂停恢复等状态由 TimerHost/ClassroomTimer 统一持有，独立计时窗读同一份。
using SmartSideBAR.Avalonia.ViewModels;

namespace SmartSideBAR.Avalonia.Ui.Panels.ViewModels;

internal sealed class TimerPanelViewModel : PanelViewModel
{
    private string _timeText = "05:00";
    private string _stateText = "就绪";
    private string _startPauseLabel = "开始";
    private double _progress;
    private bool _isRunning;

    public TimerPanelViewModel(SidebarServices services, Palette palette) : base(services, palette)
    {
        StartPauseCommand = new RelayCommand(_ => ToggleStartPause());
        ResetCommand = new RelayCommand(_ => { TimerHost.Reset(); Refresh(); });
        PresetCommand = new RelayCommand(p =>
        {
            if (p is string s && int.TryParse(s, out var seconds) && seconds > 0)
            {
                TimerHost.Configure(TimeSpan.FromSeconds(seconds), TimerHost.Mode);
                Refresh();
            }
        });
        ModeCommand = new RelayCommand(p =>
        {
            var mode = p?.ToString() == "countup" ? Core.Timers.TimerMode.CountUp : Core.Timers.TimerMode.Countdown;
            var target = TimerHost.Target == TimeSpan.Zero ? TimeSpan.FromMinutes(5) : TimerHost.Target;
            TimerHost.Configure(target, mode);
            Refresh();
        });
        Refresh();
    }

    public string TimeText { get => _timeText; private set { _timeText = value; Raise(); } }
    public string StateText { get => _stateText; private set { _stateText = value; Raise(); } }
    public string StartPauseLabel { get => _startPauseLabel; private set { _startPauseLabel = value; Raise(); } }
    public double Progress { get => _progress; private set { _progress = value; Raise(); } }
    public bool IsRunning { get => _isRunning; private set { _isRunning = value; Raise(); } }

    public RelayCommand StartPauseCommand { get; }
    public RelayCommand ResetCommand { get; }
    public RelayCommand PresetCommand { get; }
    public RelayCommand ModeCommand { get; }

    public override void Reload() => Refresh();

    public void Refresh()
    {
        var snap = TimerHost.Snapshot();
        TimeText = Format(snap);
        StateText = snap.State switch
        {
            Core.Timers.TimerState.Running => "计时中",
            Core.Timers.TimerState.Paused => "已暂停",
            Core.Timers.TimerState.Finished => "已结束",
            _ => "就绪",
        };
        StartPauseLabel = snap.State switch
        {
            Core.Timers.TimerState.Running => "暂停",
            Core.Timers.TimerState.Paused => "继续",
            _ => "开始",
        };
        IsRunning = snap.State == Core.Timers.TimerState.Running;
        Progress = snap.Progress;
    }

    private static string Format(Core.Timers.TimerSnapshot snap)
    {
        var t = snap.Mode == Core.Timers.TimerMode.Countdown ? snap.Remaining : snap.Elapsed;
        var total = (int)Math.Floor(t.TotalSeconds);
        return $"{total / 60:00}:{total % 60:00}";
    }

    private void ToggleStartPause()
    {
        var state = TimerHost.Timer.State;
        if (state == Core.Timers.TimerState.Running) TimerHost.Pause();
        else if (state == Core.Timers.TimerState.Finished) { TimerHost.Reset(); }
        else TimerHost.Start();
        Refresh();
    }
}
