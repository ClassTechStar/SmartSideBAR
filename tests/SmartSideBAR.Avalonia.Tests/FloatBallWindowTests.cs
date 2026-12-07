// 悬浮球定位与扇形展开回归:
// 1) 旧配置把未设置位置写成 (0,0)，球被钉在左上角 —— placed 未置位必须回默认位;
// 2) 扇形入场动画直接对 ScaleTransform 做属性动画会抛 InvalidCastException 结束进程。
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using SmartSideBAR.Avalonia.Ui;
using SmartSideBAR.Core.Configuration;
using SmartSideBAR.Core.FloatBall;

namespace SmartSideBAR.Avalonia.Tests;

public sealed class FloatBallWindowTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ssb-floatball-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private ConfigService NewConfig()
    {
        Directory.CreateDirectory(_dir);
        var config = new ConfigService(new ConfigPaths(
            UserConfigPath: Path.Combine(_dir, "user.json"),
            ProgramDataConfigPath: Path.Combine(_dir, "pd", "policy.json"),
            LegacyUserConfigPath: null,
            LegacyProgramDataConfigPath: null));
        config.Load();
        return config;
    }

    private static FloatBallWindow NewWindow(ConfigService config, FloatBallConfig cfg, double scale = 1.0) =>
        new(config, cfg, new RectLike(0, 0, 1920, 1040), scale, _ => { }, () => { });

    private static void Pump() => Dispatcher.UIThread.RunJobs();

    [AvaloniaFact]
    public void 旧配置的零坐标不再把球钉在左上角()
    {
        var window = NewWindow(NewConfig(), new FloatBallConfig { X = 0, Y = 0 });
        window.Show();
        Pump();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Pump();

        Assert.True(window.Position.X > 1920 - 200, $"应落在右侧默认位, 实际 x={window.Position.X}");
        Assert.True(window.Position.Y > 400, $"应在屏幕下半部默认位, 实际 y={window.Position.Y}");
        window.Close();
    }

    [AvaloniaFact]
    public void 已摆放位置按配置恢复()
    {
        var cfg = new FloatBallConfig { X = 300, Y = 200, Placed = true };
        var window = NewWindow(NewConfig(), cfg);
        window.Show();
        Pump();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Pump();

        Assert.Equal(300, window.Position.X);
        Assert.Equal(200, window.Position.Y);
        window.Close();
    }

    [AvaloniaFact]
    public void 展开扇形不抛异常且按钮数与动作数一致()
    {
        var config = NewConfig();
        var window = NewWindow(config, config.Current.FloatBall);
        window.Show();
        Pump();

        // 入场动画会异步跑；只要动效实现不兼容，这里就会抛 InvalidCastException
        window.ExpandFanForTest();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Pump();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();

        Assert.Equal(config.Current.FloatBall.Actions.Count, window.FanButtonCountForTest);
        window.CollapseFanForTest();
        window.Close();
    }
}
