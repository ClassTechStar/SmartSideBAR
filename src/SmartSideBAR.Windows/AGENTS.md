# SmartSideBAR.Windows —— 子树知识库

> 子树范围：`src/SmartSideBAR.Windows/`。**Win32 / COM / WMI 只能出现在这一层**。
> 上级约定见仓库根 [`AGENTS.md`](../../AGENTS.md)；分层边界见 [`docs/namespaces.md`](../../docs/namespaces.md)。

## WHERE TO LOOK

| 要做的事 | 去这个文件 |
|---|---|
| 探测放映窗口（进程名 / 窗口类判定） | `Presentation/PresentationWindowDetector.cs`（枚举顶层窗口）+ Core `Presentation/PresentationCatalog.cs`（判定规则） |
| 放映服务编排（探测 → 状态机 → 控制器 → 令牌桶） | `Presentation/PresentationService.cs` |
| 驱动 PowerPoint / WPS 放映（翻页 / 跳页 / 黑屏 / 白屏） | `Office/OfficePresentationController.cs` |
| 找到「正在放映的那一个」演示实例 | `Office/RunningObjectTable.cs`（遍历 ROT，按 ProgID 匹配） |
| 导出幻灯片缩略图 | `Office/OfficeThumbnailExporter.cs` + Core `Presentation/ThumbnailCache.cs` |
| 黑屏 / 白屏按键投递 | `Office/OfficeKeyInjector.cs`（向放映窗口 `PostMessage`） |
| 放映键盘路由（PgUp / PgDn / 空格 / ← / →） | `Input/PresentationKeyboardHook.cs` |
| 固定程序启动（`.lnk` 解析 + 路径白名单） | `Shell/PinnedItemLauncher.cs` + Core `Actions/PinnedItemPolicy.cs` |
| `smartsidebar://` 协议注册（HKCU，幂等） | `Shell/UrlProtocolRegistrar.cs` + Core `Actions/SmartSidebarUriPolicy.cs` |
| 侧栏停靠 / 全屏探测 | `AppBar/AppBarService.cs`、`AppBar/AppBarApi.cs`、`AppBar/AppBarNative.cs` |
| 截图 / 长截图 / 录屏 | `Capture/GdiCapture.cs`、`Capture/LongshotService.cs`、`Recording/GraphicsCaptureRecorder.cs` |
| USB / 打印机 / 亮度 | `Devices/UsbDeviceWatcher.cs`、`Devices/PrinterMonitor.cs`、`Devices/BrightnessService.cs` |
| 全局热键 / IME 状态 | `Input/HotkeyService.cs`、`Input/ImeService.cs` |
| 其它平台能力 | `Audio/`（音量）、`Clipboard/`（剪贴板监控）、`Security/`（策略信任评估）、`DesktopEnhance/`、`Ink/`（转文字）、`System/`（系统指标）、`Native/`（窄 P/Invoke 工具） |

## CONVENTIONS

1. **Win32 / COM / WMI 只在本层**。Core 不得反向依赖本层；跨平台能力先在 Core 定义窄接口，本层实现。
2. **能力类用接口暴露**（`IPresentationService`、`IPinnedItemLauncher`、`IUrlProtocolRegistrar`、`ICaptureApi` 等），便于单测替身；窄 P/Invoke 工具类集中在 `Native/`。
3. **判定逻辑住 Core**：状态跃迁在 `Core/Presentation/PresentationMonitor.cs`，翻页限流在 `Core/Presentation/PageTurnGate.cs`，路径白名单在 `Core/Actions/PinnedItemPolicy.cs`。本层只负责探测与执行。
4. **失败不外抛**：对外返回 `bool` 或三段式结果（现象 / 原因 / 建议），COM 与 Win32 异常在边界内转成 `PresentationFailure` 之类，不往 UI 抛。
5. **不引 Office Interop**：COM 一律 `dynamic` + `Microsoft.CSharp.RuntimeBinder`，靠 ROT 拿实例，不装 `Microsoft.Office.Interop.*`。
6. **不抢焦点**：放映相关动作不得调用 `SetForegroundWindow`；按键投递只用 `PostMessage`。
7. **敏感信息不进日志**：路径、用户名、文档名一律不写日志，只记属性（扩展名、大小、进程名）。
8. **单文件 ≤ 400 行**；已在 `file-size-baseline.json` 登记的文件只许缩小。

## ANTI-PATTERNS

| 别这么写 | 为什么 |
|---|---|
| 在 `SmartSideBAR.Core` 里写 COM 调用 | Core 必须不依赖 Windows、100% 可单测；COM 边界只允许存在于 `Office/`。 |
| 用 `Marshal.GetActiveObject("PowerPoint.Application")` | 它只给「最后一个注册」的实例，放映中的那个未必是它，会连到用户正在编辑的窗口。应改用 `Office/RunningObjectTable.cs` 遍历 ROT 按 ProgID 匹配。 |
| 引入 `Microsoft.Office.Interop.PowerPoint` 之类程序集 | 会拖进强类型引用，程序集绑定 / 版本问题会直接让放映面板打不开；本项目用 `dynamic` 绕开。 |
| 低级键盘钩子无差别接管按键 | `Input/PresentationKeyboardHook.cs` 只在放映窗口是前台窗口时接管、其余透传；全局接管会抢走用户在别的软件里的输入。 |
| 在钩子回调里抛异常 | 低级钩子回调抛异常会拖垮系统输入链；`HookProc` 已用 try/catch 全包并吞掉异常。 |
| 直接 `Process.Start` 一个 `.lnk` | 快捷方式本身不是被打开的东西。必须先 `ResolveShortcutTarget` 解析真实目标，再走 `PinnedItemPolicy.Validate` 校验，否则等于放行任意脚本。 |
| 在本层自己判断「能不能翻页 / 该不该降级」 | 限流与降级判定在 Core（`PageTurnGate`、`PresentationCapabilityTracker`）；本层复制一份必然与单测版本漂移。 |
| 在钩子 / 定时器回调里做阻塞 COM 调用 | COM 调用可能长时间挂起；放映探测是 500ms 轮询，COM 异常统一转成 `PresentationFailure`，绝不让探测线程抛出。 |

## 热点文件

行数为 2026-12-22 快照（仓库正被并行改动，实际值以 `python scripts/verify_file_size.py` 为准）。

| 文件 | 行数 | 说明 |
|---|---|---|
| `Recording/GraphicsCaptureRecorder.cs` | 633 | 录屏；基线 633 —— 只许缩小 |
| `Devices/UsbDeviceWatcher.cs` | 424 | USB / WMI 轮询；基线 424 —— 只许缩小 |
| `AppBar/AppBarService.cs` | 356 | 应用栏停靠 + 全屏探测，改动最易引发多屏回归 |
| `Capture/LongshotService.cs` | 330 | 长截图拼接 |
| `Office/OfficePresentationController.cs` | 309 | COM 控制主路径，异常分支最多 |
| `Presentation/PresentationService.cs` | 200 | 探测 → 状态机 → 控制器 → 令牌桶 的编排中枢 |
| `Input/PresentationKeyboardHook.cs` | 151 | 低级键盘钩子；卸载路径（`UnhookWindowsHookEx`）最易漏 |

> 本层公开入口若要新增能力，先在 Core 定接口（对应 `Core/Presentation/`、`Core/Actions/`、`Core/Security/` 等），再在本层实现。
