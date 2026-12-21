// 放映键盘路由（Windows 层，方案 §5.5）。
//
// 关键设计：低级键盘钩子**只在放映窗口拥有焦点时接管按键**，其余一律透传。
//   · 这样既满足「不抢焦点」（不调用 SetForegroundWindow），也不会影响用户在别的软件里打字；
//   · 接管后吞掉按键（返回 1），避免 PowerPoint 自己也翻一页 → 一次按键只翻一页；
//   · 放映没开始时钩子根本不会被安装。
//
// 卸载：Dispose 时必须 UnhookWindowsHookEx；钩子回调里绝不能抛异常。
using System.Runtime.InteropServices;

namespace SmartSideBAR.Windows.Input;

public interface IPresentationKeyboardHook : IDisposable
{
    /// <summary>安装钩子。仅在检测到放映窗口后调用。</summary>
    bool Install(nint slideshowWindow);

    /// <summary>卸载钩子（放映结束 / 程序退出）。</summary>
    void Uninstall();

    /// <summary>注册按键处理回调：参数 1 表示下一页，-1 表示上一页。</summary>
    void SetHandler(Action<int>? handler);

    bool IsInstalled { get; }
}

public sealed class PresentationKeyboardHook : IPresentationKeyboardHook
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int VK_PRIOR = 0x21;   // PgUp
    private const int VK_NEXT = 0x22;    // PgDn
    private const int VK_SPACE = 0x20;
    private const int VK_LEFT = 0x25;
    private const int VK_RIGHT = 0x27;
    private const int VK_SHIFT = 0x10;
    private const int VK_CONTROL = 0x11;
    private const int VK_MENU = 0x12;

    private delegate nint LowLevelKeyboardProc(int nCode, nint wParam, nint lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, nint hMod, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(nint hhk);

    [DllImport("user32.dll")]
    private static extern nint CallNextHookEx(nint hhk, int nCode, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern nint GetModuleHandle(string? moduleName);

    private LowLevelKeyboardProc? _proc;
    private nint _hook;
    private nint _target;
    private Action<int>? _onKey; // 1=下一页, -1=上一页

    public bool IsInstalled => _hook != 0;

    public bool Install(nint slideshowWindow)
    {
        if (slideshowWindow == 0) return false;
        if (_hook != 0)
        {
            _target = slideshowWindow;
            return true;
        }
        try
        {
            _proc = HookProc;
            _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);
            if (_hook == 0)
            {
                _proc = null;
                return false;
            }
            _target = slideshowWindow;
            return true;
        }
        catch (Exception)
        {
            _proc = null;
            _hook = 0;
            return false;
        }
    }

    /// <inheritdoc />
    public void SetHandler(Action<int>? handler) => _onKey = handler;

    public void Uninstall()
    {
        if (_hook != 0)
        {
            try { UnhookWindowsHookEx(_hook); }
            catch (Exception) { }
            _hook = 0;
        }
        _proc = null;
        _target = 0;
    }

    private nint HookProc(int nCode, nint wParam, nint lParam)
    {
        try
        {
            if (nCode >= 0 && (wParam == WM_KEYDOWN || wParam == WM_SYSKEYDOWN))
            {
                // 只有放映窗口在前台时才接管 —— 其余一律透传
                if (_target != 0 && GetForegroundWindow() == _target)
                {
                    var vk = (int)lParam;
                    var direction = DirectionOf(vk);
                    if (direction != 0 && !ModifierHeld())
                    {
                        _onKey?.Invoke(direction);
                        return 1; // 吞掉：不让演示软件再翻一次
                    }
                }
            }
        }
        catch (Exception)
        {
            // 钩子回调里抛异常会拖垮整个系统输入链 —— 一律吞掉
        }
        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private static int DirectionOf(int vk) => vk switch
    {
        VK_NEXT or VK_SPACE or VK_RIGHT => 1,
        VK_PRIOR or VK_LEFT => -1,
        _ => 0,
    };

    /// <summary>按住 Ctrl / Alt / Shift 时不接管（保留用户快捷键语义）。</summary>
    private static bool ModifierHeld()
        => (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0
           || (GetAsyncKeyState(VK_MENU) & 0x8000) != 0
           || (GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0;

    public void Dispose() => Uninstall();
}
