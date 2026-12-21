# SmartSideBAR.Avalonia —— 子树知识库

> 子树范围：`src/SmartSideBAR.Avalonia/`。窗口、面板、视图模型与进程装配都在这里。
> 上级约定见仓库根 [`AGENTS.md`](../../AGENTS.md)；分层边界见 [`docs/namespaces.md`](../../docs/namespaces.md)。

## WHERE TO LOOK

| 要做的事 | 去这个文件 |
|---|---|
| 侧栏窗口（rail + 面板容器） | `Views/SidebarWindow.axaml.cs`（603 行） |
| rail 拖放落点（打印 / 批注 / 板中板 / 固定程序 / 课件） | `Views/SidebarWindow.DragDrop.cs`（216 行）+ Core `Actions/DragDropRouter.cs` |
| 面板注册表与工厂（新增面板的唯一切入口） | `Ui/Panels/PanelCatalog.cs` |
| 放映控制面板 | `Ui/Panels/PresentationPanel.axaml` + `PresentationPanel.axaml.cs` + `Ui/Panels/ViewModels/PresentationPanelViewModel.cs` |
| 放映键盘路由（钩子必须在 UI 线程安装） | `PresentationKeyboardRouter.cs` + Windows `Input/PresentationKeyboardHook.cs` |
| 固定程序面板 | `Ui/Panels/PinnedPanel.axaml` + `PinnedPanel.axaml.cs` + `Ui/Panels/ViewModels/PinnedPanelViewModel.cs` |
| 设置锁（课堂 PIN） | `Ui/Settings/PinPromptWindow.cs`、`Ui/Settings/SettingsLockService.cs`、`Ui/Settings/SettingsLockHost.cs` |
| 聚光灯 / 放大镜覆盖层 | `Ui/SpotlightWindow.cs`（314 行）+ Core `Overlay/SpotlightGeometry.cs` |
| 悬浮球 / 墨迹画布 | `Ui/FloatBallWindow.cs`（588 行）、`Ui/Ink/InkCanvas.cs`（618 行） |
| M3 组件工厂 / 主题 / 设计令牌 | `Ui/M3.cs`（430 行）、`Ui/Theme.cs`、`Ui/ThemeResources.cs` + Core `Design/DesignTokens.cs` |
| 视图模型层（服务容器 / rail 条目 / `PanelKind` 枚举） | `ViewModels/SidebarServices.cs`、`ViewModels/RailItem.cs`、`ViewModels/SidebarViewModel.cs` |
| 窗口生命周期 / 动作分发 / 更新 / 日志 / 运行期守护 | `WindowManager.cs`、`Updater/UpdateService.cs`、`Logging/FileLoggerProvider.cs`、`Diagnostics/MemoryWatchDogHost.cs`、`Diagnostics/StartupTimelineHost.cs` |

## CONVENTIONS

1. **面板必须经 `PanelCatalog` 注册**：一条 `PanelDefinition`（id / 名称 / 图标 / 顺序）+ 一个工厂。禁止在窗口里写 `switch (PanelKind)`。
2. **设计令牌是唯一色彩 / 尺寸来源**：颜色、圆角、间距、动效时长取 `design-tokens.json`（Core `Design/DesignTokens` → `Ui/M3.cs` 工厂与 `AppTheme.M3Palette`），不写死字面量。
3. **服务不新建**：可复用服务统一从 `ViewModels/SidebarServices.cs` 取（Config / AppBar / Ime / Shell / Usb / Printer / Recorder / Sound / Links / Stats / Presentation / Launcher），避免多处各建一份导致状态不一致。
4. **不在事件处理器里同步重建面板**：统一走 `Refresh()` / `RefreshCore()`（这是原生崩溃来源之一）。
5. **面板 code-behind 只做三件事**：载入 XAML、定时刷新、转发命令；状态与判定放 `Ui/Panels/ViewModels/`。
6. **拖放用 Avalonia 11.3 新 API**：`e.DataTransfer.Contains(DataFormat.File)`、`e.DataTransfer.TryGetFiles()`；旧的 `DataFormats.Files` 已过时。
7. **配置读写一律 `Services.Config.Set("点分路径", value)` / `SetIfChanged`**，不直接改 JSON；`policy.` 前缀的键由策略层锁定。
8. **单文件 ≤ 400 行**；已在 `file-size-baseline.json` 登记的文件只许缩小。

## ANTI-PATTERNS

| 别这么写 | 为什么 |
|---|---|
| 在 `SidebarWindow.ShowPanel` 里加 `switch (PanelKind)` 分支 | 面板是注册表驱动的。写 switch 会绕过 `PanelCatalog.Create` 的策略禁用检查（`policy.disabledModules`），被禁模块仍能被磁贴直达打开。 |
| 在页面 / 面板里写死颜色、圆角、动效时长 | 违反设计令牌单一真源；改令牌一次全应用生效，并由 `DesignTokensTests` 盯着，改坏会直接红。 |
| 在控件事件处理器里同步重建面板 | 这是原生崩溃来源之一；统一走 `Refresh()`。 |
| 继续用 `DataFormats.Files` | Avalonia 11.3 已过时；DragOver / Drop 判定要改用 `e.DataTransfer.Contains(DataFormat.File)`，否则文件拖放不生效。 |
| 在 UI 层自己写路径校验 / 扩展名黑名单 | 安全判定属 Core `Actions/DragDropRouter` 与 `Actions/PinnedItemPolicy`；UI 复制一份必然与被测版本漂移。 |
| 把被拒原因拼上文件路径再提示 | 敏感文件名会进日志与通知。Core 已保证 `Reason` 不含路径，UI 不要补。 |
| 在 UI 层直接 `new` 可复用服务 | 会出现多份状态（例如两套 `PresentationService`，探测窗口与翻页令牌桶对不上）。 |
| 在 Avalonia 层直接写 Win32 / COM 调用 | 一律走 `SmartSideBAR.Windows`；Core 也不得反向依赖本层。 |

## 热点文件

行数为 2026-12-22 快照（仓库正被并行改动，实际值以 `python scripts/verify_file_size.py` 为准）。

| 文件 | 行数 | 说明 |
|---|---|---|
| `Ui/Ink/InkCanvas.cs` | 618 | 墨迹画布；基线 618 —— 只许缩小 |
| `Views/SidebarWindow.axaml.cs` | 603 | 侧栏主窗口；基线 603 —— 只许缩小 |
| `Ui/FloatBallWindow.cs` | 588 | 悬浮球；基线 588 —— 只许缩小 |
| `Ui/M3.cs` | 430 | M3 组件工厂；基线 430 —— 只许缩小 |
| `WindowManager.cs` | 628 | 窗口生命周期 / 动作分发；基线 628 —— 只许缩小 |
| `Updater/UpdateService.cs` | 372 | 应用内更新（检查 / 下载 / 校验） |
| `ViewModels/SidebarViewModel.cs` | 344 | rail 与工作区状态 |
| `Ui/SpotlightWindow.cs` | 314 | 聚光灯 / 放大镜覆盖层 |
| `Ui/Panels/PanelCatalog.cs` | 117 | 面板注册表 —— 新增面板必改 |

> 行数在并行改动期间会漂移；改动后请跑一次 `python scripts/verify_file_size.py` 确认棘轮仍绿。
