// 放映键盘路由宿主（方案 §5.5）。
//
// 为什么放在 UI 层：低级键盘钩子（WH_KEYBOARD_LL）的回调在**安装它的线程**上触发，
// 该线程必须泵消息 —— 只有 UI 线程满足。因此安装/卸载都放在 UI 线程，
// Windows 层只提供钩子本身，不碰 UI。
//
// 作用域：只在放映窗口是前台窗口时接管按键，其余一律透传（不抢焦点、不抢输入）。
using Avalonia.Threading;
using SmartSideBAR.Core.Presentation;
using SmartSideBAR.Windows.Input;
using SmartSideBAR.Windows.Presentation;

namespace SmartSideBAR.Avalonia;

internal sealed class PresentationKeyboardRouter : IDisposable
{
    private readonly IPresentationService _presentation;
    private readonly IPresentationKeyboardHook _hook;
    private readonly bool _enabled;
    private bool _installed;

    public PresentationKeyboardRouter(
        IPresentationService presentation, IPresentationKeyboardHook hook, bool enabled)
    {
        _presentation = presentation;
        _hook = hook;
        _enabled = enabled;
        _presentation.StateChanged += OnStateChanged;
    }

    private void OnStateChanged(PresentationState state)
        => Dispatcher.UIThread.Post(() => Apply(state));

    private void Apply(PresentationState state)
    {
        if (state == PresentationState.ControllerReady && _enabled)
        {
            var hwnd = _presentation.ShowWindowHandle;
            if (hwnd != 0 && !_installed)
            {
                _hook.SetHandler(direction => Dispatcher.UIThread.Post(() =>
                {
                    if (direction > 0) _presentation.Next();
                    else _presentation.Previous();
                }));
                _installed = _hook.Install(hwnd);
            }
            return;
        }

        if (_installed)
        {
            _hook.Uninstall();
            _installed = false;
        }
    }

    public void Dispose()
    {
        _presentation.StateChanged -= OnStateChanged;
        _hook.Uninstall();
        _installed = false;
    }
}
