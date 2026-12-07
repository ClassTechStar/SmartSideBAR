// B1: 悬浮球跨屏 DPI 变化后，像素尺寸与换算必须同步更新。
using Avalonia.Headless.XUnit;
using SmartSideBAR.Avalonia.Ui;
using SmartSideBAR.Core.Configuration;
using SmartSideBAR.Core.FloatBall;

namespace SmartSideBAR.Avalonia.Tests;

public sealed class FloatBallDpiTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ssb-dpi-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    [AvaloniaFact]
    public void 缩放变化后尺寸按新DPI重算()
    {
        Directory.CreateDirectory(_dir);
        var paths = new ConfigPaths(
            UserConfigPath: Path.Combine(_dir, "user.json"),
            ProgramDataConfigPath: Path.Combine(_dir, "pd", "policy.json"),
            LegacyUserConfigPath: null,
            LegacyProgramDataConfigPath: null);
        var config = new ConfigService(paths);
        config.Load();

        var window = new FloatBallWindow(
            config, new FloatBallConfig { Size = 56 },
            new RectLike(0, 0, 1920, 1080), 1.0, _ => { }, () => { });

        Assert.Equal(56, window.SizePxForTest);
        Assert.Equal(1.0, window.ScaleForTest);

        window.ApplyScale(1.5);
        Assert.Equal(84, window.SizePxForTest);
        Assert.Equal(1.5, window.ScaleForTest);

        window.ApplyScale(2.0);
        Assert.Equal(112, window.SizePxForTest);
        window.Close();
    }
}
