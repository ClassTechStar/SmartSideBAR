# AGENTS.md — SmartSideBAR

本文件是给 AI 与协作者的**稳定工作约定**，不是进度记录。特性/状态以代码与 `CHANGELOG.md` 为准，
本文件只写「怎么做才对」。改动行为时**同一次提交**同步更新本文档或 `docs/`；不确定的写进「待确认」。

## 栈

- C# / .NET 10（`net10.0-windows10.0.19041.0`），Avalonia 11.3
- 三层：`SmartSideBAR.Core`（纯逻辑，无 UI/Win32）→ `SmartSideBAR.Windows`（Win32/COM/WMI）→ `SmartSideBAR.Avalonia`（窗口/面板）
- 配置：`design-tokens.json` 嵌入 Core；三层配置（默认 → ProgramData 策略 → APPDATA 用户）
- 平台入口：`Program.cs` 的 `Main`，不引宋/不建 WebView

## 必须遵守

1. **不改技术栈与目录结构**；不引入无关依赖。修改约定：单文件 ≤ 400 行（见下「行数棘轮」）。
2. **先读后改**：`docs/project_rules.md`、`docs/namespaces.md`、`THREAT_MODEL.md`、`design-tokens.json`。
3. **设计令牌单一真源**：颜色/形状/间距/动效/排版取 `design-tokens.json`（`Core/Design/DesignTokens`）。
   新页面/组件走 `Ui/M3.cs` 的 `M3.*` 工厂与 M3 语义色（`AppTheme.M3Palette`），不写死圆角/颜色/时长。
4. **配置**：新增字段必须同时登记 `SidekickConfig` 与 `ConfigJsonContext`；写入走 `ConfigService.Set`
   / `SetIfChanged`（白名单 + policy. 锁定），不直接改 JSON 文件。
5. **时间可测**：周期逻辑用 `TimeProvider` / 注入时钟（`UnifiedClock`、`ClockHost`），不在 Core 写死 `DateTime.Now`。
6. **平台能力边界**：Win32/COM/WMI 只在 `SmartSideBAR.Windows`；`Core` 不引用 `Avalonia`、`Windows`。
7. **新动作/URI 走白名单**：`Core/Actions/ActionValidation`（动作 id、URL 方案、路径）；不可绕过。
8. **测试自建临时目录**并在 `Dispose` 清理；不得污染真实配置目录。
9. **文档同提交**：改威胁面的行为 → 更新 `THREAT_MODEL.md`；改用户可见行为 → `CHANGELOG.md`。
10. **门禁全绿才提交**（见下）；不跳过 hook、不 `--amend` 已推送提交。

## AI 代理协作条款（方案 §15.1）

允许 AI 代理参与本仓库的协作，但必须满足以下条件：

1. **审查每一行**：AI 产出的每一行改动都要有人（或代理）逐行读过、理解后才合入。
   「看起来能跑」不是验收标准 —— 门禁（build / test / format / 行数棘轮）全绿只是**下限**。
2. **对每一行负责**：提交者对合入的每一行代码负责，包括 AI 生成的。
   出现缺陷时，提交者不能以「AI 写的」推责。
3. **不虚构验证**：没有真机验证过的行为，必须在文档里写「未经真机验证」，
   不许把「代码路径存在」写成「已验证」。
4. **小而清晰的 PR**：一次提交只做一件事；跨层改动（Core/Windows/Avalonia）拆开说明。
5. **不静默扩大范围**：发现计划外的问题时记录并上报，不要顺手重构无关代码。
6. **文档同提交**：行为变更必须同时更新 `CHANGELOG.md` / `THREAT_MODEL.md` / 本文件。

> 反例（不要学）：把 2000 行的巨石类写进一个文件，或在同一个提交里混入三种无关改动。

## 行数棘轮（S0）

- 上限 **400 行 / 文件**（`scripts/verify_file_size.py`）。
- 现有超标文件登记在 `file-size-baseline.json`，**只许缩小，不许上涨**。
- 新文件超过 400 行 → 门禁红（拆出纯逻辑到 Core，或抽出小类）。
- 基线文件改小后请同步下调 `file-size-baseline.json` 里的数值。

## 常用命令

```bash
dotnet restore SmartSideBAR.slnx
dotnet build SmartSideBAR.slnx -c Release           # 0 错误 0 警告
dotnet test SmartSideBAR.slnx -c Release            # 全绿，只增不减
dotnet format SmartSideBAR.slnx --verify-no-changes
python scripts/verify_file_size.py                  # 行数棘轮
```

## 提交信息

中文 Conventional Commits，动词开头，描述行为而不是文件列表：

```
feat(capture): …
fix(ui): …
docs(threat-model): …
test(core): …
```

## 定点击入口（不要重复造）

| 关注点 | 文件 |
|---|---|
| 服务装配 / 生命周期 | `src/SmartSideBAR.Avalonia/Program.cs` |
| 面板注册 | `src/SmartSideBAR.Avalonia/Ui/Panels/PanelCatalog.cs` |
| 动作/URI 校验 | `src/SmartSideBAR.Core/Actions/ActionValidation.cs` |
| 配置模型 | `src/SmartSideBAR.Core/Configuration/SidekickConfig.cs` |
| 设计令牌 | `design-tokens.json` → `Core/Design/DesignTokens.cs` |
| 统一时钟 | `src/SmartSideBAR.Avalonia/Ui/ClockHost.cs` |
| 通知 | `ToastService` / `NotificationCenter` |
| 威胁模型 | `THREAT_MODEL.md`（活文档：同提交更新） |

## WHERE TO LOOK（第二轮新增模块）

> 子树细节见 `src/SmartSideBAR.Windows/AGENTS.md`、`src/SmartSideBAR.Avalonia/AGENTS.md`、
> `src/SmartSideBAR.Guardian/AGENTS.md`。

| 任务 | 去哪 |
|---|---|
| 翻页限流 / 放映状态机 | `Core/Presentation/PageTurnGate.cs`、`PresentationMonitor.cs` |
| 放映能力集与降级 | `Core/Presentation/PresentationCapabilities.cs` |
| Office / WPS COM 适配 | `Windows/Office/OfficePresentationController.cs`、`RunningObjectTable.cs` |
| 放映探测与编排 | `Windows/Presentation/PresentationService.cs`、`PresentationWindowDetector.cs` |
| 聚光 / 放大镜几何 | `Core/Overlay/SpotlightGeometry.cs`、`FocusGuidePlan.cs` |
| 聚光 / 放大镜界面 | `Avalonia/Ui/SpotlightWindow.cs`（入口：截图与批注面板磁贴） |
| 固定程序校验 / 启动 | `Core/Actions/PinnedItemPolicy.cs`、`Windows/Shell/PinnedItemLauncher.cs` |
| 课堂 PIN 与锁定策略 | `Core/Security/PinCredential.cs`、`PinLockPolicy.cs`、`PinStore.cs` |
| 设置锁界面 | `Avalonia/Ui/Settings/PinPromptWindow.cs`、`SettingsLockService.cs` |
| 拖放路由 / rail 落点 | `Core/Actions/DragDropRouter.cs`、`Avalonia/Views/SidebarWindow.DragDrop.cs` |
| 界面多语言 | `Core/Localization/UiStrings.cs`、`StringTable.cs` |
| 冷启动计时 | `Core/Diagnostics/StartupTimeline.cs`、`Avalonia/Diagnostics/StartupTimelineHost.cs` |
| 协议注册 | `Core/Actions/SmartSidebarUriPolicy.cs`、`Windows/Shell/UrlProtocolRegistrar.cs` |
| 本轮执行清单 | `docs/plans/optimization-round2-checklist.md` |
| 墨迹引擎（压感/平滑/笔锋） | `Core/Ink/StrokeModel.cs`、`Core/Ink/StrokeModeler.cs` |
| 硬件语义（笔身/手掌/指尖） | `Core/Ink/InputSemantics.cs`、`Core/Ink/TwoFingerGate.cs` |
| 每页墨迹持久化 | `Core/Ink/InkLayerStore.cs` |
| 学科图形库 | `Core/Ink/Shapes/*` |
| 内置随机点名 | `Core/Teaching/RandomPicker.cs`、`StudentRoster.cs` |
| 厂商白板折叠目录 | `Core/Presentation/AutoCollapseCatalog.cs` |
| 悬浮条 / 桌面画板拦截 | `Windows/Presentation/FloatingBarInterceptor.cs` |
| 课堂清场 | `Windows/Shell/ClassroomSweep.cs` |
| 第三轮执行清单 | `docs/plans/optimization-round3-checklist.md` |
| 兼容矩阵 | `README.compat.md` |

## 待确认

- 新增外部看门狗（guardian）与安装器的协同方式见 `docs/plans/` 对应条目；
  未确认前不修改 `installer/` 打包流程。
- **放映控制的真机验证**：PowerPoint / WPS 的 COM 行为、黑屏白屏的按键投递、缩略图导出
  均需在真实演示软件上验证，验证前不得在文档里写「已验证」（见 `README.compat.md`）。
- **永中演示软件的进程名 / 放映窗口类名**尚未在真机确认，暂不支持；确认后补
  `presentation.processNames` / `presentation.windowClasses` 即可，无需改代码。
- **WPS 独立 bridge 进程**（方案 §12.2）本轮未做：需要新增可执行文件与发布物编排，
  确认打包流程后再做。
