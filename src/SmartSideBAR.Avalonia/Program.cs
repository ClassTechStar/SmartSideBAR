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
        config.Load();
        var log = sp.GetRequiredService<ILoggerFactory>().CreateLogger("Bootstrap");
        log.LogInformation(
            "SmartSideBAR (Avalonia Wave B) 启动 — config v{Version}, 侧栏 {Side} 侧, 链接 {Links} 条, 提醒 {Reminders} 条",
            config.Current.Version, config.Current.Display.SidebarSide,
            config.Current.Links.Count, config.Current.Reminders.Count);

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
