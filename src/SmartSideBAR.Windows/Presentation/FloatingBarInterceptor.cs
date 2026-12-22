// 悬浮条 / 桌面画板拦截（方案 §11.2）。
// 纪律：只隐藏窗口（ShowWindow + SW_HIDE）—— 不结束进程、不改文件、不删配置。
// 默认关闭（方案 §5.3：拦截类能力一律可关）；名单可经配置追加（ExtraClasses）。
// WinEvent 回调跑在宿主线程里，回调内绝不抛异常（异常跨进程边界会拖垮宿主）。
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace SmartSideBAR.Windows.Presentation;

/// <summary>悬浮条 / 桌面画板拦截器（只隐藏，不杀进程）。</summary>
public interface IFloatingBarInterceptor : IDisposable
{
    /// <summary>是否启用拦截。默认 false —— 未启用时不安装任何钩子。</summary>
    bool IsEnabled { get; set; }

    /// <summary>启动监听（仅在 <see cref="IsEnabled"/> 为 true 时真正安装钩子）。</summary>
    void Start();

    /// <summary>停止监听并卸载钩子。</summary>
    void Stop();

    /// <summary>当前生效的拦截类名清单（默认名单 + 配置追加，去重、小写）。</summary>
    IReadOnlyList<string> BlockedWindowClasses { get; }

    /// <summary>配置追加的拦截类名（小写）。</summary>
    IReadOnlyList<string> ExtraClasses { get; set; }

    /// <summary>窗口被隐藏时触发，参数为窗口类名（通知中心记一条）。</summary>
    event Action<string>? WindowBlocked;
}

/// <summary>
/// 拦截类名目录 + 纯判定。判定不碰窗口，可单测。
/// </summary>
public static class FloatingBarCatalog
{
    /// <summary>
    /// 默认拦截的窗口类名（小写）。
    /// ⚠ 类名待真机确认：希沃白板 3/5 悬浮条与 Windows Ink 桌面画板的实际窗口类名各版本不一致，
    /// 下面列的是候选值；真机确认后据实收敛（确认结果见 README.compat.md）。
    /// </summary>
    public static readonly IReadOnlyList<string> DefaultBlockedClasses =
    [
        "easinotefloatingbar",           // 希沃白板 3 悬浮条（类名待真机确认）
        "easinotetoolbar",               // 希沃白板 3/5 悬浮工具条（类名待真机确认）
        "easinote5floatingbar",          // 希沃白板 5 悬浮条（类名待真机确认）
        "seewofloatingbar",              // 希沃通用悬浮条（类名待真机确认）
        "microsoftwindowsinkworkspace",  // Windows Ink 桌面画板（类名待真机确认）
        "inkworkspace",                  // Windows Ink 桌面画板 窗口（类名待真机确认）
    ];

    /// <summary>
    /// 兜底拦截的进程名（小写、不含 .exe）。
    /// Windows Ink 桌面画板（InkWorkspace.exe）是 WinUI 应用，窗口类可能落在 ApplicationFrameWindow 这类
    /// 通用宿主类上 —— 那种类名太泛、不能拦，所以再按进程名兜一层。
    /// </summary>
    public static readonly IReadOnlyList<string> DefaultBlockedProcesses =
    [
        "inkworkspace",                  // Windows Ink 桌面画板 InkWorkspace.exe
        "microsoftwindowsinkworkspace",  // Windows Ink 桌面画板（包名 / 类名兜底）
    ];

    private static readonly HashSet<string> ClassSet =
        new(DefaultBlockedClasses, StringComparer.Ordinal);

    private static readonly HashSet<string> ProcessSet =
        new(DefaultBlockedProcesses, StringComparer.Ordinal);

    /// <summary>窗口类名规范化：去空白、转小写。</summary>
    public static string NormalizeClass(string? windowClass)
        => string.IsNullOrWhiteSpace(windowClass) ? string.Empty : windowClass.Trim().ToLowerInvariant();

    /// <summary>进程名规范化：去空白、去 .exe 后缀、转小写。</summary>
    public static string NormalizeProcess(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return string.Empty;
        var name = processName.Trim().ToLowerInvariant();
        return name.EndsWith(".exe", StringComparison.Ordinal) ? name[..^4] : name;
    }

    /// <summary>窗口类名是否在拦截名单内（默认名单 + extra）。</summary>
    public static bool IsBlockedClass(string? windowClass, IEnumerable<string>? extra = null)
    {
        var key = NormalizeClass(windowClass);
        if (key.Length == 0) return false;
        if (ClassSet.Contains(key)) return true;
        if (extra is null) return false;
        foreach (var candidate in extra)
        {
            var normalized = NormalizeClass(candidate);
            if (normalized.Length > 0 && string.Equals(normalized, key, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    /// <summary>进程名是否在兜底名单内。</summary>
    public static bool IsBlockedProcess(string? processName)
    {
        var key = NormalizeProcess(processName);
        return key.Length > 0 && ProcessSet.Contains(key);
    }

    /// <summary>
    /// 纯判定：是否应当隐藏这个窗口。
    /// 命中窗口类名（默认名单 + extra）即可；类名落进通用宿主类时按进程名兜底。
    /// </summary>
    public static bool ShouldHide(string? className, string? processName, IReadOnlyList<string>? extra = null)
        => IsBlockedClass(className, extra) || IsBlockedProcess(processName);
}

/// <summary>
/// 悬浮条 / 桌面画板拦截器：WinEvent(EVENT_OBJECT_SHOW) → 命中类名 → ShowWindow(SW_HIDE)。
/// 不结束进程、不改文件 —— 隐藏可撤销（<see cref="RestoreHidden"/>）。
/// </summary>
public sealed class FloatingBarInterceptor : IFloatingBarInterceptor
{
    private const uint EventObjectShow = 0x8002;      // 窗口显示
    private const uint WineventOutOfContext = 0x0000; // 回调投递到安装钩子的线程
    private const uint WineventSkipOwnProcess = 0x0002;
    private const int ObjIdWindow = -4;               // 窗口本身（非子控件）
    private const int ChildIdSelf = 0;
    private const int SwHide = 0;
    private const int SwShow = 5;

    private delegate void WinEventProc(nint hWinEventHook, uint eventType, nint hwnd,
        int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

    private readonly WinEventProc _callback; // 必须持有引用，否则会被 GC 回收
    private readonly object _gate = new();
    private readonly HashSet<nint> _hidden = [];
    private readonly int _selfPid = Environment.ProcessId;

    private nint _hook;
    private bool _started;
    private bool _disposed;
    private bool _enabled;
    private List<string> _extraClasses = [];

    public FloatingBarInterceptor()
    {
        _callback = OnWinEvent;
    }

    public bool IsEnabled
    {
        get => _enabled;
        set
        {
            lock (_gate)
            {
                if (_enabled == value) return;
                _enabled = value;
                if (_disposed) return;
                if (value)
                {
                    if (_started) Install();
                }
                else
                {
                    Uninstall();
                }
            }
        }
    }

    public IReadOnlyList<string> BlockedWindowClasses
    {
        get
        {
            lock (_gate)
            {
                var list = new List<string>(FloatingBarCatalog.DefaultBlockedClasses);
                foreach (var extra in _extraClasses)
                    if (!list.Contains(extra, StringComparer.Ordinal)) list.Add(extra);
                return list;
            }
        }
    }

    public IReadOnlyList<string> ExtraClasses
    {
        get { lock (_gate) return [.. _extraClasses]; }
        set
        {
            lock (_gate)
            {
                var list = new List<string>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var raw in value ?? [])
                {
                    var normalized = FloatingBarCatalog.NormalizeClass(raw);
                    if (normalized.Length > 0 && seen.Add(normalized)) list.Add(normalized);
                }
                _extraClasses = list;
            }
        }
    }

    public event Action<string>? WindowBlocked;

    public void Start()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _started = true;
            if (_enabled) Install();
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            _started = false;
            Uninstall();
        }
    }

    /// <summary>把被隐藏的窗口重新显示出来（撤销手段）。返回恢复的窗口数。</summary>
    public int RestoreHidden()
    {
        lock (_gate)
        {
            var count = 0;
            foreach (var hwnd in _hidden)
            {
                try
                {
                    if (IsWindow(hwnd)) ShowWindow(hwnd, SwShow);
                    count++;
                }
                catch
                {
                    // 恢复失败（窗口已销毁）不影响其余窗口
                }
            }
            _hidden.Clear();
            return count;
        }
    }

    /// <summary>纯判定转发（供上层与单测使用）。</summary>
    public static bool ShouldHide(string? className, string? processName, IReadOnlyList<string>? extra = null)
        => FloatingBarCatalog.ShouldHide(className, processName, extra);

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _started = false;
            Uninstall();
            RestoreHidden();
        }
        GC.SuppressFinalize(this);
    }

    // ---- 钩子 ----

    private void Install()
    {
        if (_hook != nint.Zero) return;
        _hook = SetWinEventHook(EventObjectShow, EventObjectShow, nint.Zero, _callback,
            0, 0, WineventOutOfContext | WineventSkipOwnProcess);
    }

    private void Uninstall()
    {
        if (_hook == nint.Zero) return;
        UnhookWinEvent(_hook);
        _hook = nint.Zero;
    }

    private void OnWinEvent(nint hWinEventHook, uint eventType, nint hwnd,
        int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        // 回调里绝不抛异常：异常会跨进程边界回到宿主，直接把宿主带崩。
        try
        {
            if (idObject != ObjIdWindow || idChild != ChildIdSelf) return;
            if (hwnd == nint.Zero) return;
            if (IsSelfWindow(hwnd)) return; // 绝不隐藏自己的窗口

            var className = ReadClassName(hwnd);
            if (className.Length == 0) return;

            var processName = ReadProcessName(hwnd);
            IReadOnlyList<string> extra;
            lock (_gate) extra = [.. _extraClasses];
            if (!FloatingBarCatalog.ShouldHide(className, processName, extra)) return;

            ShowWindow(hwnd, SwHide);
            lock (_gate) _hidden.Add(hwnd);
            RaiseBlocked(className);
        }
        catch
        {
            // 兜底：任何异常都吞掉，只记录在通知中心之外的地方
        }
    }

    private void RaiseBlocked(string className)
    {
        var handler = WindowBlocked;
        if (handler is null) return;
        foreach (var subscriber in handler.GetInvocationList())
        {
            try
            {
                ((Action<string>)subscriber)(className);
            }
            catch
            {
                // 单个订阅者异常不影响其它订阅者
            }
        }
    }

    private static string ReadClassName(nint hwnd)
    {
        var buffer = new StringBuilder(256);
        var length = GetClassName(hwnd, buffer, buffer.Capacity);
        return length > 0 ? buffer.ToString() : string.Empty;
    }

    private bool IsSelfWindow(nint hwnd)
    {
        try
        {
            GetWindowThreadProcessId(hwnd, out var pid);
            return pid != 0 && pid == (uint)_selfPid;
        }
        catch
        {
            return false;
        }
    }

    private static string ReadProcessName(nint hwnd)
    {
        try
        {
            GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == 0) return string.Empty;
            using var process = Process.GetProcessById((int)pid);
            return process.ProcessName;
        }
        catch (ArgumentException) { return string.Empty; }
        catch (InvalidOperationException) { return string.Empty; }
    }

    [DllImport("user32.dll")]
    private static extern nint SetWinEventHook(uint eventMin, uint eventMax, nint hmodWinEventProc,
        WinEventProc lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(nint hWinEventHook);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(nint hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(nint hWnd);
}
