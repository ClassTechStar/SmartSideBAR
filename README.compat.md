# SmartSideBAR 兼容矩阵

> **本表依据静态代码审读与单元测试生成，未经真机验证；真机验证后请更新本表。**
>
> 换句话说：表里出现的「预期可用」只代表**代码路径存在且有单测覆盖**，
> 不代表已经在真实 PowerPoint / WPS / 永中 机器上跑通过。
> 本轮（深度优化第二轮）的放映控制**没有**在真实演示软件上验证过，因此本表**没有任何一格标「已验证」**。

## 支持等级说明

| 等级 | 含义 |
|---|---|
| **已验证** | 在真实机器 + 真实演示软件上跑通并留有记录 |
| **预期可用（未在真机验证）** | 代码路径完整、有单元测试覆盖，但未在真机跑过 |
| **能力降级（仅翻页）** | 可以连上并翻页，但跳页 / 黑屏 / 白屏 / 缩略图等高级能力不可用 |
| **不支持** | 当前无法工作，需要补配置或补代码 |

## 主矩阵：操作系统 × 演示软件

| 演示软件 | Windows 10 1809+ | Windows 11 | 走哪条路径 / 说明 |
|---|---|---|---|
| Microsoft PowerPoint 2010+（含 2013 / 2016 / 2019） | 预期可用（未在真机验证） | 预期可用（未在真机验证） | COM 主路径，ProgID `PowerPoint.Application`；放映窗口类名 `screenClass` 已在内置清单里 |
| Microsoft 365（PowerPoint for Microsoft 365） | 预期可用（未在真机验证） | 预期可用（未在真机验证） | 与上同路径，ProgID 同为 `PowerPoint.Application`；云文档需先落地到本地才能被 COM 打开 |
| WPS 演示 2019+（进程名 `wpp`） | 预期可用（未在真机验证） | 预期可用（未在真机验证） | COM 兼容路径，ProgID 依次尝试 `KWPP.Application` / `WPP.Application`；**能力探测失败时降级为仅翻页** |
| WPS 365（进程名 `kwpp`） | 预期可用（未在真机验证） | 预期可用（未在真机验证） | 同上，**能力探测失败时降级为仅翻页** |
| 永中 Office | 不支持 | 不支持 | 进程名与放映窗口类名**尚未在真机确认**，需先补配置项（见下） |

### 永中的补法

当前内置的放映软件清单只认 PowerPoint 与 WPS：

- 进程名清单：`Core/Presentation/PresentationCatalog.cs` 的 `DefaultProcessNames`（`powerpnt` / `wpp` / `kwpp`）
- 放映窗口类名清单：同文件 `DefaultWindowClasses`（`screenclass`）

补永中**不需要改代码**，在用户层配置里追加即可：

| 配置键 | 填什么 | 例 |
|---|---|---|
| `presentation.processNames` | 追加的演示软件进程名（小写、不含 `.exe`） | `["yongzhong"]`（**占位示例，进程名待真机确认**） |
| `presentation.windowClasses` | 追加的放映窗口类名（小写） | `["yongzhongslideshow"]`（**占位示例，窗口类待真机确认**） |

两个键都在 `Core/Configuration/PresentationConfig.cs`；写入走 `ConfigService.Set("presentation.processNames", …)`，
不要直接改 JSON 文件。

> 补完之后永中**仍然不会**自动变成「预期可用」—— COM 路径是 PowerPoint / WPS 的对象模型，
> 永中能否走 COM 需要单独确认。在确认之前应当按「能力降级（仅翻页）」对待。

## 放映功能能力矩阵

| 能力 | 实现方式 | 支持情况 | 降级 / 限制 |
|---|---|---|---|
| 翻页（下一页 / 上一页） | COM `SlideShowView.Next` / `.Previous` | 支持 | 受翻页令牌桶限流：**1 秒内只翻 1 页**（`Core/Presentation/PageTurnGate.cs`），触屏连点不会连翻 |
| 跳页（跳到指定页） | COM `SlideShowView.GotoSlide` | 支持 | 页码 0 基 / COM 1 基的换算在 Windows 层完成；需要能读到 `Slides.Count`；页码越界会返回三段式提示 |
| 黑屏 | 向放映窗口投递 `B` 键（`PostMessage`） | 支持（有前提） | **PowerPoint 没有黑屏 COM 接口**（`SlideShowView.State` 只读），靠投递按键实现，依赖放映窗口的键盘处理；拿不到放映窗口句柄时直接失败 |
| 白屏 | 向放映窗口投递 `W` 键（`PostMessage`） | 支持（有前提） | 同黑屏 |
| 缩略图（缩略图网格跳页） | COM `Slide.Export` 导出 PNG 后读回 | 支持（有前提） | 受保护视图 / 只读文档下导出失败，**该页显示为占位图**，其余页不受影响；导出会写临时文件，读取后即删 |
| 键盘路由（PgUp / PgDn / 空格 / ← / →） | 低级键盘钩子 `Input/PresentationKeyboardHook.cs` | 支持 | **只在放映窗口是前台窗口时接管**，其余一律透传；按住 Ctrl / Alt / Shift 时不接管；接管后吞掉按键，避免演示软件自己再翻一页 |

### 能力降级路径

COM 调用连续失败 3 次后（`Core/Presentation/PresentationCapabilities.cs` 的 `PresentationCapabilityTracker`），
能力集降级为 **仅翻页**（`PageTurnOnly`）——此时 UI 上跳页 / 黑屏 / 白屏 / 缩略图按钮会置灰，只留上一页 / 下一页。
WPS 走 COM 兼容路径，失败即触发这条降级；PowerPoint 正常不会触发。

## 限制与已知问题

1. **黑屏 / 白屏不是 COM 接口**，是通过向放映窗口投递按键实现的（PowerPoint 无对应 COM 接口），依赖放映窗口的键盘处理。
   放映窗口没有焦点、或演示软件屏蔽了按键时，这两个按钮会失败并给出提示。
2. **缩略图导出在受保护视图 / 只读文档下会失败**，该页显示为占位图。
3. **`Slide.Export` 需要演示软件允许导出**；部分文档保护策略会直接让导出失败。
4. **未在真实演示软件上验证过**：本轮的放映控制没有跑过真实的 PowerPoint / WPS / 永中，
   表里的「预期可用」是代码审读 + 单元测试得出的结论，不是真机结论。
5. **永中的进程名与放映窗口类名尚未在真机确认**，因此当前按「不支持」对待；补法见上文。
6. **放映动作不抢焦点**：所有操作走 `PostMessage` 或 COM 调用，不调用 `SetForegroundWindow`，
   不会把用户的输入焦点抢走。
7. **翻页有 1 秒冷却**：这是有意的课堂节奏保护（防止连点 / 回声按键连翻），
   不是缺陷；要改窗口大小请调 `presentation.pageTurnCooldownMs`。
8. **Windows 版本下限表述不一致**：本表按需求写 Windows 10 1809+，
   但程序集目标框架是 `net10.0-windows10.0.19041.0`（Windows 10 2004 / 19041），
   整机的最低要求以 [`README.md`](README.md) 的「系统要求」一节为准。

## 相关文件

| 内容 | 文件 |
|---|---|
| 演示软件清单（进程名 / 窗口类） | `src/SmartSideBAR.Core/Presentation/PresentationCatalog.cs` |
| 能力集与降级 | `src/SmartSideBAR.Core/Presentation/PresentationCapabilities.cs` |
| 翻页限流 | `src/SmartSideBAR.Core/Presentation/PageTurnGate.cs` |
| COM 控制器 | `src/SmartSideBAR.Windows/Office/OfficePresentationController.cs` |
| 放映窗口探测 | `src/SmartSideBAR.Windows/Presentation/PresentationWindowDetector.cs` |
| 放映服务编排 | `src/SmartSideBAR.Windows/Presentation/PresentationService.cs` |
| 配置项 | `src/SmartSideBAR.Core/Configuration/PresentationConfig.cs` |
| 子树知识库 | `src/SmartSideBAR.Windows/AGENTS.md`、`src/SmartSideBAR.Avalonia/AGENTS.md`、`src/SmartSideBAR.Guardian/AGENTS.md` |
