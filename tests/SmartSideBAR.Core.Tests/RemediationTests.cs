// v1.8.0 修补方案（P1-C / P1-D / P2-A / P2-C / P0-A）的核心逻辑回归。
using SmartSideBAR.Core.Configuration;
using SmartSideBAR.Core.Devices;
using SmartSideBAR.Core.Diagnostics;
using SmartSideBAR.Core.FloatBall;
using SmartSideBAR.Core.Ink;

namespace SmartSideBAR.Core.Tests;

public sealed class DragThrottleTests
{
    [Fact]
    public void 十六毫秒内的重复移动被丢弃()
    {
        var throttle = new DragThrottle(16);
        Assert.True(throttle.ShouldApply(1000));
        Assert.False(throttle.ShouldApply(1005));
        Assert.False(throttle.ShouldApply(1015));
        Assert.True(throttle.ShouldApply(1016));
    }

    [Fact]
    public void Reset_后下一帧必达()
    {
        var throttle = new DragThrottle(16);
        Assert.True(throttle.ShouldApply(1000));
        Assert.False(throttle.ShouldApply(1001));
        throttle.Reset();
        Assert.True(throttle.ShouldApply(1002));
    }

    [Fact]
    public void 零间隔不丢弃任何帧()
    {
        var throttle = new DragThrottle(0);
        Assert.True(throttle.ShouldApply(10));
        Assert.True(throttle.ShouldApply(10));
    }
}

public sealed class InkStrokeLimiterTests
{
    private static List<InkPoint> Line(int n) =>
        [.. Enumerable.Range(0, n).Select(i => new InkPoint(i, i * 0.5))];

    [Fact]
    public void 未超限时保留全部下标()
    {
        var keep = InkStrokeLimiter.SimplifyIndexes(Line(100), 2000);
        Assert.Equal(100, keep.Count);
        Assert.Equal(0, keep[0]);
        Assert.Equal(99, keep[^1]);
    }

    [Fact]
    public void 直线被大幅抽稀且保留首尾()
    {
        var keep = InkStrokeLimiter.SimplifyIndexes(Line(5000), 2000);
        Assert.True(keep.Count <= 2000);
        Assert.True(keep.Count < 20, $"直线应被抽稀到很少的点，实际 {keep.Count}");
        Assert.Equal(0, keep[0]);
        Assert.Equal(4999, keep[^1]);
    }

    [Fact]
    public void 拐点必须保留()
    {
        var pts = new List<InkPoint>
        {
            new(0, 0), new(50, 0), new(100, 0), new(100, 50), new(100, 100),
        };
        var keep = InkStrokeLimiter.SimplifyIndexes(pts, 3, tolerance: 0.5);
        Assert.Contains(2, keep); // 拐点 (100,0)
        Assert.Contains(4, keep);
    }

    [Fact]
    public void 下标严格升序且不重复()
    {
        var keep = InkStrokeLimiter.SimplifyIndexes(Line(3000), 500);
        for (var i = 1; i < keep.Count; i++) Assert.True(keep[i] > keep[i - 1]);
    }
}

public sealed class PrinterPollPolicyTests
{
    [Fact]
    public void 无打印机时进入低频发现()
    {
        Assert.Equal(TimeSpan.FromSeconds(PrinterPollPolicy.IdleDiscoverySeconds),
            PrinterPollPolicy.NextDelay(0, 5));
        Assert.False(PrinterPollPolicy.ShouldPublish(0));
    }

    [Fact]
    public void 有打印机时使用配置间隔且不低于3秒()
    {
        Assert.Equal(TimeSpan.FromSeconds(5), PrinterPollPolicy.NextDelay(2, 5));
        Assert.Equal(TimeSpan.FromSeconds(3), PrinterPollPolicy.NextDelay(1, 1));
        Assert.True(PrinterPollPolicy.ShouldPublish(1));
    }
}

public sealed class PolicyTrustTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ssb-trust-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private ConfigService Make(IPolicyTrustEvaluator? trust)
    {
        Directory.CreateDirectory(Path.Combine(_dir, "pd"));
        File.WriteAllText(Path.Combine(_dir, "pd", "policy.json"),
            """{"policy":{"disabledModules":["usb","recorder"]}}""");
        var paths = new ConfigPaths(
            UserConfigPath: Path.Combine(_dir, "user", "config.json"),
            ProgramDataConfigPath: Path.Combine(_dir, "pd", "policy.json"),
            LegacyUserConfigPath: null,
            LegacyProgramDataConfigPath: null);
        return new ConfigService(paths, policyTrust: trust);
    }

    private sealed class Deny : IPolicyTrustEvaluator
    {
        public bool IsTrusted(string policyPath) => false;
    }

    [Fact]
    public void 可信策略层正常生效()
    {
        var svc = Make(new AlwaysTrustedPolicyEvaluator());
        svc.Load();
        Assert.Contains("usb", svc.Current.Policy.DisabledModules);
        Assert.False(svc.LastPolicyUntrusted);
    }

    [Fact]
    public void 不可信策略层被整层忽略并标记()
    {
        var svc = Make(new Deny());
        svc.Load();
        Assert.DoesNotContain("usb", svc.Current.Policy.DisabledModules);
        Assert.True(svc.LastPolicyUntrusted);
    }
}

public sealed class ConfigAsyncPersistTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ssb-async-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private ConfigService Make(bool async)
    {
        var paths = new ConfigPaths(
            UserConfigPath: Path.Combine(_dir, "user", "config.json"),
            ProgramDataConfigPath: Path.Combine(_dir, "pd", "policy.json"),
            LegacyUserConfigPath: null,
            LegacyProgramDataConfigPath: null);
        return new ConfigService(paths, asyncPersist: async, asyncPersistDelayMs: 5000);
    }

    private string FilePath => Path.Combine(_dir, "user", "config.json");

    [Fact]
    public void 异步模式先广播后落盘_Flush后写入()
    {
        using var svc = Make(async: true);
        svc.Load();
        var before = File.ReadAllText(FilePath);

        Assert.True(svc.Set("capture.format", "JPG"));
        // 防抖窗口内不写盘（5000ms 足够测试读完文件）
        Assert.Equal(before, File.ReadAllText(FilePath));

        svc.FlushPending();
        Assert.Contains("JPG", File.ReadAllText(FilePath));
    }

    [Fact]
    public void 同步模式仍然立即落盘()
    {
        using var svc = Make(async: false);
        svc.Load();
        Assert.True(svc.Set("capture.format", "JPG"));
        Assert.Contains("JPG", File.ReadAllText(FilePath));
    }

    [Fact]
    public void 连续写入合并为最终状态()
    {
        using var svc = Make(async: true);
        svc.Load();
        Assert.True(svc.Set("capture.format", "JPG"));
        Assert.True(svc.Set("capture.format", "PNG"));
        svc.FlushPending();
        Assert.Contains("PNG", File.ReadAllText(FilePath));
    }
}

public sealed class CrashRetentionTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ssb-crash-" + Guid.NewGuid().ToString("N")[..8]);

    public CrashRetentionTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    [Fact]
    public void 只保留最近指定份数()
    {
        var now = new DateTime(2026, 12, 6);
        for (var i = 0; i < 35; i++)
        {
            var path = Path.Combine(_dir, $"crash-20261206{i:00}00-App.json");
            File.WriteAllText(path, "{}");
            File.SetLastWriteTime(path, now.AddMinutes(-i));
        }

        var removed = LogRotation.PruneNewest(_dir, "crash-*.json", 30, now);

        Assert.Equal(5, removed);
        Assert.Equal(30, Directory.GetFiles(_dir, "crash-*.json").Length);
        Assert.True(File.Exists(Path.Combine(_dir, "crash-202612060000-App.json")));
    }

    [Fact]
    public void 文件不足时不做删除()
    {
        File.WriteAllText(Path.Combine(_dir, "crash-a.json"), "{}");
        Assert.Equal(0, LogRotation.PruneNewest(_dir, "crash-*.json", 30, DateTime.Now));
        Assert.True(File.Exists(Path.Combine(_dir, "crash-a.json")));
    }
}
