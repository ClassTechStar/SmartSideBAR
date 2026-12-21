// 第二轮优化新增配置键的登记与往返测试（AGENTS 规则 4/7）。
// 覆盖：放映、固定项、设置锁、聚光、语言、指定窗口自动收起。
using SmartSideBAR.Core.Actions;
using SmartSideBAR.Core.Configuration;

namespace SmartSideBAR.Core.Tests;

public sealed class Round2ConfigTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), "ssb-round2-cfg-" + Guid.NewGuid().ToString("N")[..8]);

    public Round2ConfigTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private ConfigService MakeService()
    {
        var paths = new ConfigPaths(
            UserConfigPath: Path.Combine(_dir, "user", "config.json"),
            ProgramDataConfigPath: Path.Combine(_dir, "pd", "policy.json"),
            LegacyUserConfigPath: null,
            LegacyProgramDataConfigPath: null);
        var svc = new ConfigService(paths);
        svc.Load();
        return svc;
    }

    [Fact]
    public void 新增配置段默认值符合预期()
    {
        var svc = MakeService();
        var cfg = svc.Current;

        Assert.True(cfg.Presentation.Enabled);
        Assert.Equal(1000, cfg.Presentation.PageTurnCooldownMs);
        Assert.Equal(160, cfg.Presentation.ThumbnailWidthPx);
        Assert.Equal(90, cfg.Presentation.ThumbnailHeightPx);
        Assert.Equal(2, cfg.Presentation.ThumbnailBatchSize);

        Assert.True(cfg.Pinned.Enabled);
        Assert.Empty(cfg.Pinned.Items);

        Assert.False(cfg.Security.SettingsLockEnabled);
        Assert.Equal(5, cfg.Security.MaxAttempts);
        Assert.Equal(60, cfg.Security.LockoutSeconds);
        Assert.Equal(10, cfg.Security.IdleRelockMinutes);
        Assert.Equal(100_000, cfg.Security.Pbkdf2Iterations);

        Assert.True(cfg.Spotlight.Enabled);
        Assert.Equal(0.75, cfg.Spotlight.DimAlpha, 3);
        Assert.Equal(800, cfg.Spotlight.FocusGuideDurationMs);

        Assert.Equal("", cfg.Localization.Language);
        Assert.Empty(cfg.Display.AutoCollapseFor);
    }

    [Fact]
    public void 放映配置可写可读()
    {
        var svc = MakeService();
        Assert.True(svc.Set("presentation.pageTurnCooldownMs", 500));
        Assert.True(svc.Set("presentation.autoSwitchWorkspace", false));
        Assert.Equal(500, svc.Current.Presentation.PageTurnCooldownMs);
        Assert.False(svc.Current.Presentation.AutoSwitchWorkspace);
    }

    [Fact]
    public void 固定项集合可写可读()
    {
        var svc = MakeService();
        var items = new List<PinnedItemDefinition>
        {
            new("p1", "几何画板", @"C:\Users\teacher\geo.exe", PinnedItemKind.Program),
        };
        Assert.True(svc.Set("pinned.items", items));
        Assert.Single(svc.Current.Pinned.Items);
        Assert.Equal("几何画板", svc.Current.Pinned.Items[0].Name);
        Assert.Equal(PinnedItemKind.Program, svc.Current.Pinned.Items[0].Kind);
    }

    [Fact]
    public void 设置锁与聚光配置可写可读()
    {
        var svc = MakeService();
        Assert.True(svc.Set("security.maxAttempts", 3));
        Assert.True(svc.Set("security.lockoutSeconds", 30));
        Assert.True(svc.Set("spotlight.dimAlpha", 0.5));
        Assert.True(svc.Set("spotlight.transparentMode", true));
        Assert.True(svc.Set("localization.language", "en"));
        Assert.True(svc.Set("display.autoCollapseFor", new List<string> { "EasiNote.exe" }));

        Assert.Equal(3, svc.Current.Security.MaxAttempts);
        Assert.Equal(30, svc.Current.Security.LockoutSeconds);
        Assert.Equal(0.5, svc.Current.Spotlight.DimAlpha, 3);
        Assert.True(svc.Current.Spotlight.TransparentMode);
        Assert.Equal("en", svc.Current.Localization.Language);
        Assert.Equal("EasiNote.exe", svc.Current.Display.AutoCollapseFor[0]);
    }

    [Fact]
    public void 放映工作区预设存在()
    {
        var svc = MakeService();
        Assert.Contains(svc.Current.Workspace.Presets, p => p.Name == "放映");
    }
}
