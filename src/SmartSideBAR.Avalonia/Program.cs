// 服务装配 (方案 §4.2)。无 IPC, UI 与服务同进程直调类型安全接口。
using Avalonia;
using Avalonia.Win32;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SmartSideBAR.Avalonia.Diagnostics;
using SmartSideBAR.Avalonia.Logging;
using SmartSideBAR.Avalonia.Ui;
using SmartSideBAR.Avalonia.Updater;
using SmartSideBAR.Core.Configuration;
using SmartSideBAR.Core.Diagnostics;
using SmartSideBAR.Core.Ink;
using SmartSideBAR.Core.Links;
using SmartSideBAR.Core.Messaging;
using SmartSideBAR.Core.Policy;
using SmartSideBAR.Core.Scheduling;
using SmartSideBAR.Core.Telemetry;
using SmartSideBAR.Windows.AppBar;
using SmartSideBAR.Windows.Audio;
using SmartSideBAR.Windows.Capture;
using SmartSideBAR.Windows.Devices;
using SmartSideBAR.Windows.Input;
using SmartSideBAR.Windows.Native;
using SmartSideBAR.Windows.Recording;
using SmartSideBAR.Windows.Shell;
using SmartSideBAR.Windows.Presentation;
using SmartSideBAR.Core.Presentation;

namespace SmartSideBAR.Avalonia;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // 单实例: v1.2 用 app.requestSingleInstanceLock(), Avalonia 版也要有,
        // 双击两次图标会起两个进程（两个 AppBar 抢边缘、热键互抢、双托盘图标）。
        if (!SingleInstance.Acquire())
        {
            SingleInstance.Signal();
            return 0;
        }

        // 静默退出取证：任何一层未处理异常都落盘到 logs/crash.log
        CrashLog.InstallProcessWide();

        var services = new ServiceCollection();

        // Core 层 (100% 可单测)
        services.AddSingleton(ConfigPaths.CreateDefault());
        // P0-A: 策略层属主校验（普通用户可写的 ProgramData 策略不作为锁定依据）
        services.AddSingleton<SmartSideBAR.Core.Configuration.IPolicyTrustEvaluator,
            SmartSideBAR.Windows.Security.PolicyTrustEvaluator>();
        services.AddSingleton<IEventBus, EventBus>();
        // A1: 交互路径异步落盘（内存先生效 + 100ms 防抖合并），退出时由 DI 释放触发 FlushPending
        services.AddSingleton<ConfigService>(sp => new ConfigService(
            sp.GetRequiredService<ConfigPaths>(),
            sp.GetRequiredService<IEventBus>(),
            sp.GetService<ILogger<ConfigService>>(),
            sp.GetRequiredService<SmartSideBAR.Core.Configuration.IPolicyTrustEvaluator>(),
            asyncPersist: true));
        services.AddSingleton<PolicyService>();
        services.AddSingleton<LinksService>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<SchedulerService>();

        // Windows 互操作层 (接口 + 实现成对注册, 测试可替换)
        // D1: 重服务延迟加载, 录屏/长截图模块只在首次使用时构造
        services.AddSingleton<IWndProcHook, WndProcHook>();
        services.AddSingleton<IAppBarApi, AppBarApi>();
        services.AddSingleton<AppBarService>();
        services.AddSingleton<IImeService, ImeService>();
        services.AddSingleton<HotkeyService>();
        services.AddSingleton<IHotkeyService>(sp => sp.GetRequiredService<HotkeyService>());
        services.AddSingleton<IUsbWatcher, UsbDeviceWatcher>();
        services.AddSingleton<IPrinterMonitor, PrinterMonitor>();
        services.AddSingleton<IShellService, ShellService>();
        services.AddSingleton<ISoundService, SoundService>();
        services.AddSingleton<ICaptureApi, GdiCapture>();
        // D1: 录屏与长截图延迟初始化 (首次调用时才构造 WinRT COM 对象)
        services.AddSingleton<ILongshotService>(sp => ActivatorUtilities.CreateInstance<LongshotService>(sp));
        services.AddSingleton<IRecorderApi>(sp => ActivatorUtilities.CreateInstance<GraphicsCaptureRecorder>(sp));
        services.AddSingleton<IDiagnosticsService, DiagnosticsService>();
        // 课堂设置锁（方案 §8）: PIN 校验 + 限速 + 空闲回落锁定
        services.AddSingleton<SmartSideBAR.Avalonia.Ui.Settings.SettingsLockService>(sp =>
        {
            var security = sp.GetRequiredService<ConfigService>().Current.Security;
            return new SmartSideBAR.Avalonia.Ui.Settings.SettingsLockService(
                new SmartSideBAR.Core.Security.PinStore(null, security.Pbkdf2Iterations));
        });
        // smartsidebar:// 协议注册（方案 §12.5）: HKCU 幂等注册
        services.AddSingleton<IUrlProtocolRegistrar, UrlProtocolRegistrar>();
        // 固定程序启动器（方案 §7）: .lnk 解析 + 路径白名单 + 工作目录
        services.AddSingleton<IPinnedItemLauncher, PinnedItemLauncher>();
        // 放映服务（方案 §5）: 探测放映窗口 → COM 控制器 → 令牌桶限流
        services.AddSingleton<IPresentationService>(sp =>
        {
            var cfg = sp.GetRequiredService<ConfigService>().Current.Presentation;
            return new PresentationService(
                processNames: cfg.ProcessNames,
                windowClasses: cfg.WindowClasses,
                pageTurnCooldownMs: cfg.PageTurnCooldownMs,
                thumbnailWidthPx: cfg.ThumbnailWidthPx,
                thumbnailHeightPx: cfg.ThumbnailHeightPx,
                log: sp.GetService<ILogger<PresentationService>>());
        });
        // 竞赛包: 课堂统计 (EventBus 埋点 → stats.json → 成果包)。缺失 = WindowManager
        // 无法解析, 启动即崩 —— 此前注册被后续迭代覆盖丢失 (第三路审计 P0)
        services.AddSingleton<LessonStatsService>(sp => new LessonStatsService(
            sp.GetRequiredService<IEventBus>(),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "SmartSideBAR", "stats")));

        // UI 层
        services.AddSingleton<WindowManager>();

        services.AddLogging(b =>
        {
            b.SetMinimumLevel(LogLevel.Information);
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            b.AddProvider(new FileLoggerProvider(Path.Combine(appData, "SmartSideBAR", "logs")));
        });

        using var sp = services.BuildServiceProvider();

        // 与 v1.2.0 main.ts bootstrap 顺序同构: 配置迁移 → 日志 → 服务 → 窗口
        var config = sp.GetRequiredService<ConfigService>();
        // 冷启动分步计时（方案 §11）: 配置 → 策略 → 窗口 → 钩子 → 放映探测 → 更新检查
        using (StartupTimelineHost.Timeline.Begin(StartupStage.Config)) config.Load();
        var log = sp.GetRequiredService<ILoggerFactory>().CreateLogger("Bootstrap");
        log.LogInformation(
            "SmartSideBAR (Avalonia Wave B) 启动 — config v{Version}, 侧栏 {Side} 侧, 链接 {Links} 条, 提醒 {Reminders} 条",
            config.Current.Version, config.Current.Display.SidebarSide,
            config.Current.Links.Count, config.Current.Reminders.Count);

        // 墨迹引擎默认参数（方案 §6.3 / §10.1 / §10.4）: 设备画像 + 机型预设 + 笔锋
        var inkCfg = config.Current.Ink;
        InkCanvas.DefaultNib = inkCfg.NibMode switch
        {
            "off" => NibMode.Off,
            "pressure" => NibMode.Pressure,
            _ => NibMode.Speed,
        };
        var profile = inkCfg.DeviceProfile switch
        {
            "mouse" => InputProfiles.Mouse,
            "touch" => InputProfiles.Touch,
            "stylus" => InputProfiles.Stylus,
            "tablet" => InputProfiles.Tablet,
            _ => InputProfiles.Stylus,
        };
        var preset = inkCfg.BoardModel switch
        {
            "seewo3" => DevicePresets.SeewoGen3,
            "seewo5" => DevicePresets.SeewoGen5,
            "seewo6" => DevicePresets.SeewoGen6,
            "hite" => DevicePresets.HiteVision,
            "maxhub" => DevicePresets.MaxHub,
            _ => DevicePresets.Generic,
        };
        var effectiveProfile = (preset.Apply(profile)) with
        {
            EnablePalmErase = inkCfg.EnablePalmErase,
            EnablePenBarrelErase = inkCfg.EnablePenBarrelErase,
        };
        // 预测时长只对「本来就会预测」的设备（笔 / 数位板）生效，鼠标与触控保持 0
        if (effectiveProfile.PredictionMs > 0)
        {
            effectiveProfile = effectiveProfile with
            {
                PredictionMs = Math.Clamp(inkCfg.PredictionMs, 0, 16),
            };
        }
        InkCanvas.DefaultProfile = effectiveProfile;
        InkPointerInput.RealPressureEnabled = inkCfg.RealPressure;

        // 智能课堂宿主: 状态机时钟在此启动 (须在配置加载后)
        LessonModeHost.Init(config);

        // 应用内更新: 每日自动检查 (此前接线被后续迭代覆盖丢失 —— 设置里的开关曾是死键)
        Updater.UpdateAutoChecker.Init(config,
            typeof(Program).Assembly
                .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
                .OfType<System.Reflection.AssemblyInformationalVersionAttribute>()
                .FirstOrDefault()?.InformationalVersion ?? "0.0.0");

        if (DemoMode.Enabled)
        {
            log.LogInformation("演示模式 (SSB_DEMO=1): 自动重启类守护已豁免");
            ToastService.Instance.Show("演示模式已启用 —— 自动重启守护已豁免", "success");
        }

        // 第二次启动时唤醒已有实例：提示 + 展开侧栏
        var manager = sp.GetRequiredService<WindowManager>();
        SingleInstance.Listen(manager.NotifyAlreadyRunning);

        // 放映模式（方案 §5.1）：检测到放映 → 通知中心留档 + 自动切到「放映」工作区。
        // 事件来自后台探测线程，必须切回 UI 线程再动 UI。
        var presentation = sp.GetRequiredService<IPresentationService>();
        presentation.StateChanged += state =>
        {
            if (state != PresentationState.ControllerReady) return;
            global::Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                var cfg = config.Current.Presentation;
                if (cfg.AutoSwitchWorkspace && config.Current.Workspace.Current != cfg.WorkspaceName)
                {
                    manager.Dispatch("workspace:" + cfg.WorkspaceName);
                }
                ToastService.Instance.Show("检测到放映，已切换到放映工作区", "info");
                NotificationCenter.Instance.Push("检测到放映，已切换到放映工作区", "info");
            });
        };
        if (config.Current.Presentation.Enabled) presentation.Start();

        // 放映键盘路由（方案 §5.5）: 低级钩子必须在有消息泵的 UI 线程安装, 故放 UI 层
        var keyboardRouter = new PresentationKeyboardRouter(
            presentation,
            new SmartSideBAR.Windows.Input.PresentationKeyboardHook(),
            config.Current.Presentation.KeyboardNavigation);

        // 指定窗口自动收起（方案 §12.3）: 名单里的进程在前台时侧栏收起
        var autoCollapseWatcher = new AutoCollapseWatcher(config, collapsed => manager.SetDocked(collapsed));
        autoCollapseWatcher.Start();

        // 设置锁服务写进静态宿主（设置窗由 WindowManager 直接 new 构造, 走宿主取同一实例）
        SmartSideBAR.Avalonia.Ui.Settings.SettingsLockHost.Use(
            sp.GetRequiredService<SmartSideBAR.Avalonia.Ui.Settings.SettingsLockService>());

        // smartsidebar:// 协议注册（方案 §12.5）: 失败不阻断启动, 只记日志
        try
        {
            var registrar = sp.GetRequiredService<IUrlProtocolRegistrar>();
            if (registrar.EnsureRegistered(out var protocolReason))
                log.LogInformation("[Startup] smartsidebar:// 协议已就绪");
            else
                log.LogWarning("[Startup] smartsidebar:// 协议注册失败: {Reason}", protocolReason);
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "[Startup] smartsidebar:// 协议注册异常");
        }

        // P2-6: 主循环退出后释放回环探测端口，保证下次能正常启动
        AppDomain.CurrentDomain.ProcessExit += (_, _) => SingleInstance.ReleaseProbe();

        // CI 启动冒烟: SSB_SMOKE_EXIT_MS=4000 → 全路径真实运行 N ms 后干净退出 (exit 0)。
        // 启动即崩的缺陷 (如 DI 注册丢失/STAThread 丢失) 会让退出码非 0, nightly 断言之。
        if (int.TryParse(Environment.GetEnvironmentVariable("SSB_SMOKE_EXIT_MS"), out var smokeMs) && smokeMs > 0)
        {
            log.LogInformation("启动冒烟模式: {Ms}ms 后自动退出", smokeMs);
            _ = Task.Run(async () =>
            {
                await Task.Delay(smokeMs).ConfigureAwait(false);
                Environment.Exit(0);
            });
        }

        return AppBuilder.Configure(() => new App(sp))
            .UsePlatformDetect()
            .With(new Win32PlatformOptions())
            .LogToTrace()
            .StartWithClassicDesktopLifetime(args);
    }
}
