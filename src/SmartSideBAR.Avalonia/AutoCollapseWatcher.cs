// 指定窗口自动收起（方案 §12.3）。
//
// 配置 display.autoCollapseFor = ["EasiNote.exe", "ClassIsland.exe"]：
// 这些进程的前台窗口出现时侧栏自动收起为底角方块，离开后恢复。
// 与「全屏应用自动收起」共用同一条路径（WindowManager.SetDocked）。
using Avalonia.Threading;
using SmartSideBAR.Core.Configuration;
using SmartSideBAR.Core.Display;
using SmartSideBAR.Windows.AppBar;

namespace SmartSideBAR.Avalonia;

internal sealed class AutoCollapseWatcher : IDisposable
{
    private readonly ConfigService _config;
    private readonly Action<bool> _setCollapsed;
    private readonly DispatcherTimer _timer;
    private AutoCollapsePolicy? _policy;
    private string _policyKey = "";
    private bool _collapsed;

    public AutoCollapseWatcher(ConfigService config, Action<bool> setCollapsed)
    {
        _config = config;
        _setCollapsed = setCollapsed;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _timer.Tick += (_, _) => Tick();
    }

    public void Start() => _timer.Start();

    private void Tick()
    {
        var names = _config.Current.Display.AutoCollapseFor;
        if (names.Count == 0)
        {
            if (_collapsed)
            {
                _collapsed = false;
                _setCollapsed(false);
            }
            return;
        }

        // §11.1: 默认名单并入 ICC 维护的 20 家白板 / 一体机进程；
        // 用户配置 display.autoCollapseFor 是「追加」而不是「替换」。
        var effective = names
            .Concat(SmartSideBAR.Core.Presentation.AutoCollapseCatalog.WhiteboardProcesses)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var key = string.Join('|', effective);
        if (_policy is null || _policyKey != key)
        {
            _policy = new AutoCollapsePolicy(effective);
            _policyKey = key;
        }

        var foreground = AppBarService.ForegroundProcessName();
        if (_policy.IsListed(foreground))
        {
            if (_collapsed) return;
            if (!_policy.ShouldCollapse(foreground, DateTimeOffset.UtcNow)) return;
            _collapsed = true;
            _setCollapsed(true);
            return;
        }

        if (_collapsed && _policy.ShouldRestore(foreground, DateTimeOffset.UtcNow))
        {
            _collapsed = false;
            _setCollapsed(false);
        }
    }

    public void Dispose() => _timer.Stop();
}
