// 放映模式核心逻辑测试（方案 §5.1 / §5.2 / §5.3 / §5.4 / §5.5）。
// 覆盖：翻页令牌桶、放映状态机、能力集降级、演示软件目录、缩略图缓存。
// 文件操作落在自建临时目录, 不触碰真实 LOCALAPPDATA。
using SmartSideBAR.Core.Presentation;
using SmartSideBAR.Core.Tests.TestDoubles;

namespace SmartSideBAR.Core.Tests;

public sealed class PresentationTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), "ssb-presentation-" + Guid.NewGuid().ToString("N")[..8]);

    public PresentationTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    // ---- 翻页令牌桶（§5.3）----

    [Fact]
    public void 一秒内连点三次只翻一页()
    {
        var clock = new FakeTimeProvider();
        var gate = new PageTurnGate(clock);

        Assert.True(gate.TryConsume());   // 第一次：放行
        Assert.False(gate.TryConsume());  // 连点：被窗口挡住
        Assert.False(gate.TryConsume());
    }

    [Fact]
    public void 窗口过期后可以再翻一页()
    {
        var clock = new FakeTimeProvider();
        var gate = new PageTurnGate(clock);

        Assert.True(gate.TryConsume());
        clock.Advance(TimeSpan.FromMilliseconds(999));
        Assert.False(gate.TryConsume());
        clock.Advance(TimeSpan.FromMilliseconds(2));
        Assert.True(gate.TryConsume());
    }

    [Fact]
    public void 冷却剩余时间随时间递减()
    {
        var clock = new FakeTimeProvider();
        var gate = new PageTurnGate(clock);

        Assert.Null(gate.CooldownRemaining()); // 还没翻过
        gate.TryConsume();
        var remaining = gate.CooldownRemaining();
        Assert.NotNull(remaining);
        Assert.True(remaining > TimeSpan.Zero);
        clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Null(gate.CooldownRemaining());
    }

    [Fact]
    public void 重置后立即可以再翻()
    {
        var clock = new FakeTimeProvider();
        var gate = new PageTurnGate(clock);
        Assert.True(gate.TryConsume());
        gate.Reset();
        Assert.True(gate.TryConsume());
    }

    // ---- 放映状态机（§5.1）----

    [Fact]
    public void 检测到放映跃迁到已检测()
    {
        var monitor = new PresentationMonitor();
        Assert.Equal(PresentationState.Idle, monitor.State);

        var changed = monitor.Observe(new PresentationObservation(true, "powerpnt", T0));
        Assert.True(changed);
        Assert.Equal(PresentationState.SlideshowDetected, monitor.State);
        Assert.Equal("powerpnt", monitor.ProcessName);
    }

    [Fact]
    public void 控制器就绪后跃迁到控制器已就绪()
    {
        var monitor = new PresentationMonitor();
        monitor.Observe(new PresentationObservation(true, "powerpnt", T0));

        var changed = monitor.AttachController(
            PresentationCapabilities.Next | PresentationCapabilities.Previous);
        Assert.True(changed);
        Assert.Equal(PresentationState.ControllerReady, monitor.State);
        Assert.True(monitor.Capabilities.Has(PresentationCapabilities.Next));
    }

    [Fact]
    public void 放映窗口消失半秒内不判结束()
    {
        var monitor = new PresentationMonitor(debounceMs: 500);
        monitor.Observe(new PresentationObservation(true, "powerpnt", T0));
        monitor.AttachController(PresentationCapabilities.Next);

        // 闪断（切换幻灯片时放映窗可能短暂不可见）不应立刻判结束
        var changed = monitor.Observe(new PresentationObservation(false, null, T0.AddMilliseconds(200)));
        Assert.False(changed);
        Assert.Equal(PresentationState.ControllerReady, monitor.State);
    }

    [Fact]
    public void 连续不可见超过去抖窗口判结束()
    {
        var monitor = new PresentationMonitor(debounceMs: 500);
        monitor.Observe(new PresentationObservation(true, "powerpnt", T0));
        monitor.AttachController(PresentationCapabilities.Next);

        monitor.Observe(new PresentationObservation(false, null, T0.AddMilliseconds(100)));
        var changed = monitor.Observe(new PresentationObservation(false, null, T0.AddMilliseconds(700)));
        Assert.True(changed);
        Assert.Equal(PresentationState.Ended, monitor.State);
    }

    [Fact]
    public void 重新检测到放映可再次进入已检测()
    {
        var monitor = new PresentationMonitor(debounceMs: 0);
        monitor.Observe(new PresentationObservation(true, "powerpnt", T0));
        monitor.Observe(new PresentationObservation(false, null, T0.AddSeconds(1)));
        Assert.Equal(PresentationState.Ended, monitor.State);

        monitor.Observe(new PresentationObservation(true, "powerpnt", T0.AddSeconds(2)));
        Assert.Equal(PresentationState.SlideshowDetected, monitor.State);
    }

    [Fact]
    public void 控制器失效退回已检测()
    {
        var monitor = new PresentationMonitor();
        monitor.Observe(new PresentationObservation(true, "powerpnt", T0));
        monitor.AttachController(PresentationCapabilities.Next);
        monitor.DetachController();

        Assert.Equal(PresentationState.SlideshowDetected, monitor.State);
        Assert.Equal(PresentationCapabilities.None, monitor.Capabilities);
    }

    // ---- 能力集降级（§5.2）----

    [Fact]
    public void 连续失败三次降级为仅翻页()
    {
        var tracker = new PresentationCapabilityTracker { FailureThreshold = 3 };
        tracker.SetCapabilities(PresentationCapabilities.Goto | PresentationCapabilities.Thumbnails);

        Assert.False(tracker.RecordFailure());
        Assert.False(tracker.RecordFailure());
        Assert.True(tracker.RecordFailure());   // 第三次触发降级
        Assert.True(tracker.IsDegraded);
        Assert.True(tracker.Capabilities.Has(PresentationCapabilities.Next));
        Assert.True(tracker.Capabilities.Has(PresentationCapabilities.Previous));
        Assert.False(tracker.Capabilities.Has(PresentationCapabilities.Goto));
    }

    [Fact]
    public void 成功后失败计数清零()
    {
        var tracker = new PresentationCapabilityTracker { FailureThreshold = 3 };
        tracker.SetCapabilities(PresentationCapabilities.Goto);
        tracker.RecordFailure();
        tracker.RecordFailure();
        tracker.RecordSuccess();
        Assert.Equal(0, tracker.ConsecutiveFailures);
        Assert.False(tracker.RecordFailure());
        Assert.False(tracker.IsDegraded);
    }

    // ---- 演示软件目录（§5.1）----

    [Theory]
    [InlineData("POWERPNT.EXE", true)]
    [InlineData("powerpnt", true)]
    [InlineData("wpp.exe", true)]
    [InlineData("kwpp.EXE", true)]
    [InlineData("explorer.exe", false)]
    [InlineData("", false)]
    public void 进程名识别(string processName, bool expected)
        => Assert.Equal(expected, PresentationCatalog.IsPresentationProcess(processName));

    [Fact]
    public void 编辑窗口不算放映窗口()
    {
        // PowerPoint 的编辑窗口类（PPTFrameClass）在放映期间也存在 ——
        // 只按进程名兜底会把「打开着的 PowerPoint」误判成「正在放映」。
        Assert.False(PresentationCatalog.IsSlideshowWindow("PPTFrameClass", "powerpnt"));
        Assert.False(PresentationCatalog.IsSlideshowWindow("PPTFrameClass", "POWERPNT.EXE"));
        // 放映窗口类仍然命中
        Assert.True(PresentationCatalog.IsSlideshowWindow("screenClass", "powerpnt"));
    }

    [Fact]
    public void 窗口类识别与进程兜底()
    {
        Assert.True(PresentationCatalog.IsSlideshowWindowClass("screenClass"));
        Assert.True(PresentationCatalog.IsSlideshowWindowClass("SCREENCLASS"));
        Assert.False(PresentationCatalog.IsSlideshowWindowClass("Shell_TrayWnd"));

        // 窗口类未知时用进程名兜底（WPS 放映窗口类各版本不一致）
        Assert.True(PresentationCatalog.IsSlideshowWindow("未知类", "wpp.exe"));
        Assert.False(PresentationCatalog.IsSlideshowWindow("未知类", "explorer.exe"));
    }

    [Fact]
    public void 配置可追加进程名与窗口类()
    {
        Assert.True(PresentationCatalog.IsPresentationProcess("YongzhongOffice", ["yongzhongoffice"]));
        Assert.True(PresentationCatalog.IsSlideshowWindowClass("WpsShow", ["wpsshow"]));
    }

    // ---- 缩略图缓存（§5.4）----

    [Fact]
    public void 缩略图写入读取与清理()
    {
        var cache = new ThumbnailCache(_dir);
        var key = @"C:\Users\teacher\演示文稿.pptx";

        Assert.False(cache.TryRead(key, 0, out _));
        Assert.True(cache.Write(key, 0, [1, 2, 3]));

        Assert.True(cache.TryRead(key, 0, out var png));
        Assert.Equal(new byte[] { 1, 2, 3 }, png);

        // 不同文档互不干扰
        Assert.False(cache.TryRead("other", 0, out _));

        // 文档关闭 → 清理
        Assert.True(cache.Clear(key));
        Assert.False(cache.TryRead(key, 0, out _));
    }

    [Fact]
    public void 缓存目录名不泄露文档路径()
    {
        var cache = new ThumbnailCache(_dir);
        var folder = Path.GetFileName(cache.DirectoryFor(@"C:\Users\teacher\机密方案.pptx"));
        Assert.DoesNotContain("机密", folder, StringComparison.Ordinal);
        Assert.DoesNotContain("teacher", folder, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void 非法缩略图索引不写缓存()
    {
        var cache = new ThumbnailCache(_dir);
        Assert.False(cache.Write("k", -1, [1]));
        Assert.False(cache.Write("k", 0, []));
    }
}
