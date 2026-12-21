// 设置锁的共享宿主（方案 §8）：设置窗与启动流程共用同一个设置锁服务。
// 沿用 TimerHost 的静态宿主模式 —— 设置窗由 WindowManager 直接 new 构造，
// 走构造注入会牵动窗口管理器的签名与基线行数。
using SmartSideBAR.Core.Configuration;
using SmartSideBAR.Core.Security;

namespace SmartSideBAR.Avalonia.Ui.Settings;

public static class SettingsLockHost
{
    private static SettingsLockService? _service;

    /// <summary>当前设置锁服务（未显式注入时按需创建）。</summary>
    public static SettingsLockService Service
    {
        get => _service ??= new SettingsLockService();
        set => _service = value;
    }

    /// <summary>启动期注入（Program.cs 从 DI 取出后写入）。</summary>
    public static void Use(SettingsLockService service) => _service = service;

    /// <summary>设置锁当前是否生效（用户开启或管理员策略强制开启 + 已设置 PIN）。</summary>
    public static bool IsLocked(SidekickConfig config) => Service.IsLocked(config);
}
