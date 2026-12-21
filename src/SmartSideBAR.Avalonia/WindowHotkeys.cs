// 热键注册（从 WindowManager 拆出，便于 WindowManager 收缩到 400 行棘轮以下）。
// 规则不变：空热键 = 用户主动解绑，不算失败；失败项在设置保存后提示。
using SmartSideBAR.Avalonia.Ui;
using SmartSideBAR.Core.Configuration;
using SmartSideBAR.Windows.Input;

namespace SmartSideBAR.Avalonia;

internal static class WindowHotkeys
{
    /// <summary>按当前配置注册全局热键；返回注册失败的槽位（用于提示）。</summary>
    public static void Register(ConfigService config, HotkeyService hotkeys)
    {
        var cfg = config.Current;
        var disabled = cfg.Policy.DisabledModules;
        var failed = new List<string>();

        void Try(string slot, string label, string text)
        {
            // 空热键 = 用户主动解绑 (HotkeyService 会注销旧绑定), 不算失败
            if (string.IsNullOrWhiteSpace(text)) return;
            if (!hotkeys.Register(slot, text)) failed.Add(label);
        }

        if (!disabled.Contains("capture", StringComparer.OrdinalIgnoreCase))
            Try("capture", "截图", cfg.Capture.Hotkey);
        if (!disabled.Contains("annotate", StringComparer.OrdinalIgnoreCase))
            Try("annotate", "批注", cfg.Capture.AnnotateHotkey);
        if (!disabled.Contains("longshot", StringComparer.OrdinalIgnoreCase))
            Try("longshot", "长截图", cfg.Capture.LongshotHotkey);
        Try("floatball", "悬浮球", cfg.FloatBall.Hotkey);
        Try("ime", "输入法切换",
            string.IsNullOrWhiteSpace(cfg.Ime.Hotkey) ? "Ctrl+Shift+I" : cfg.Ime.Hotkey);
        // §3.1 呼出/隐藏侧栏热键 (空=不注册); 路由 WindowRouter 已有 sidebar-toggle 分支
        Try("sidebar-toggle", "侧栏开关", cfg.Display.SidebarHotkey);

        if (failed.Count > 0)
        {
            // 此前只在日志里记录, 用户改完热键点保存后完全不知道没生效
            ToastService.Instance.Show(
                $"热键未生效（可能被其他软件占用）：{string.Join("、", failed)}", "warn");
        }
    }
}
