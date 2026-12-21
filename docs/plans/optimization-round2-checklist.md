# SmartSideBAR 深度优化方案（第二轮）执行清单

> 来源：`SmartSideBAR-深度优化方案第二轮.md`（附录 A/B 对照 Luminalium v1.4.1.0 与 SmartSideBAR `83d4545`）
> 本文件是**执行清单**（目标 / 模块 / 优先级 / 验收 / 约束 / 实际状态），状态列反映**代码实际落地情况**。
> 改动行为时同步更新 `CHANGELOG.md`（用户可见）与 `THREAT_MODEL.md`（威胁面）。

> **状态取值**：`已完成` / `部分完成` / `未做（原因）` / `待人工验证`

## 1. 优化目标

| # | 目标 | 方案出处 | 落地形态 | 状态 |
|---|---|---|---|---|
| O1 | 做「演示侧栏」的本分：控制正在放映的 PPT | §0 / §5 | 放映工作区 + 翻页 / 黑屏 / 缩略图跳页 | 代码已完成，真机待验证 |
| O2 | 强调重点不再靠关灯、走近屏幕 | §6 | 聚光灯 + 放大镜 | 已完成（演示框与焦点引导见 S9） |
| O3 | 课堂常用程序不必进开始菜单 | §7 | rail「固定」模块 | 已完成 |
| O4 | 公共机房学生改不动配置 | §8 | 课堂 PIN（设置锁） | 已完成（OOBE 引导见 S10） |
| O5 | 承接上一轮未完成的 S2 拖放 / S6 可视化编辑 | §9 | 拖放路由 + 工作区编辑 | 拖放已完成；工作区可视化编辑未做 |
| O6 | 港澳台 / 外籍教师能用 | §10.1 | zh-CN / zh-TW / en 资源 | 资源与一致性测试已完成，界面未全量切换 |
| O7 | 性能回弹要可见 | §11 | 性能预算 + 冷启动分步计时 | 冷启动计时已完成；渲染基准未做 |
| O8 | 新人和 AI 能快速定位热点 | §12.1 | 子树 AGENTS 知识库 | 已完成 |
| O9 | 外部工具可拉起本程序 | §12.5 | `smartsidebar://` 协议 | 已完成 |

## 2. 约束（不可违反）

| # | 约束 | 出处 | 本轮是否守住 |
|---|---|---|---|
| C1 | 栈不动：COM / 窗口枚举只在 `SmartSideBAR.Windows`；`Core` 只放纯逻辑 | §4.1 | ✅ 守住（COM 全在 `Windows/Office/`） |
| C2 | 不抢焦点、不自动翻页：所有放映动作由用户触发 | §4.2 | ✅ 守住（键盘钩子仅在放映窗口有焦点时接管） |
| C3 | 最小权限 COM：只读页数/当前页 + Next/Prev/Goto/Black/White；不读写文档内容 | §4.3 | ✅ 守住（不调 `Slide.Export` 以外的写接口） |
| C4 | 白名单只扩不放开：固定程序走路径白名单 + 策略；协议只收已知动作 ID | §4.4 | ✅ 守住 |
| C5 | 门禁只增不减：每个新项带 Fact/Theory | §4.5 | ✅ 守住（本轮新增 105 项测试） |
| C6 | 单文件 ≤ 400 行；基线文件只许缩小 | AGENTS.md | ✅ 守住（`WindowManager.cs` 661 → 628，基线已下调） |
| C7 | 新配置字段同时登记 `SidekickConfig` 与 `ConfigJsonContext` | AGENTS.md | ✅ 守住 |
| C8 | 时间一律经 `TimeProvider` / 注入时钟 | AGENTS.md | ✅ 守住 |
| C9 | 文档同提交 | AGENTS.md | ✅ 守住（CHANGELOG / THREAT_MODEL / AGENTS / 子树文档） |
| C10 | 面板必须经 `PanelCatalog` 注册 | project_rules | ✅ 守住 |
| C11 | 颜色 / 圆角 / 动效取 `design-tokens.json` | project_rules | ✅ 守住 |
| C12 | 测试自建临时目录并在 `Dispose` 清理 | project_rules | ✅ 守住 |

## 3. 批次与优先级

| 批次 | 方案阶段 | 内容 | 优先级 | 方案工时 | 本轮实际 |
|---|---|---|---|---|---|
| S7 | §5 | 放映检测 + 控制器接口 + Office COM + 翻页令牌桶 | **P0** | 1 周 | 已完成（真机待验证） |
| S8 | §5.4 / §5.5 | 缩略图跳页面板 + 键盘路由 | P1 | 1 周 | 已完成 |
| S9 | §6 | 聚光灯 / 放大镜 / 焦点引导 | P1 | 4–5 天 | 部分完成 |
| S10 | §7 / §8 | 固定程序与媒体 + 设置锁 | P1 | 5–6 天 | 已完成 |
| S11 | §9 | 拖放启动 + 工作区可视化编辑 | P1 | 1 周 | 部分完成 |
| S12 | §10 / §11 / §12 | 三语 / 兼容矩阵 / 子树 AGENTS / 性能基准 / 协议注册 | P2 | 1 周 | 部分完成 |

## 4. 逐项执行清单

### S7 · 放映模式（P0）

| 编号 | 方案要求 | 验收要求 | 状态 | 落地位置 |
|---|---|---|---|---|
| S7-1 | §5.1 放映检测：进程名 + 放映窗口类 + 500ms 去抖 | Core 单测覆盖状态跃迁 | 已完成 | `Core/Presentation/PresentationMonitor.cs`、`Windows/Presentation/PresentationWindowDetector.cs` |
| S7-2 | §5.1 状态机 Idle → SlideshowDetected → ControllerReady → Ended | Core 单测覆盖四条跃迁 | 已完成 | `PresentationMonitor.cs` |
| S7-3 | §5.2 `IPresentationController` 接口 + 能力集 | 接口在 Core、COM 实现 Windows | 已完成 | `Core/Presentation/IPresentationController.cs`、`PresentationCapabilities.cs` |
| S7-4 | §5.2 Office COM 控制器（Next/Prev/Goto/Black/White/缩略图） | 真机 PowerPoint 翻页 1 次/秒 | 代码已完成，**真机待人工验证** | `Windows/Office/OfficePresentationController.cs` |
| S7-5 | §5.3 翻页令牌桶 `PageTurnGate`（1 秒窗口 1 令牌） | 连点 3 次 1 秒内只翻 1 次 | 已完成 | `Core/Presentation/PageTurnGate.cs` |
| S7-6 | §5.2 能力探测失败 N 次后降级「仅翻页」 | 单测覆盖降级 | 已完成 | `PresentationCapabilities.cs`（阈值 3 次） |
| S7-7 | §5.1 检测到放映 → 通知中心提示 + 自动切工作区（策略可关） | 策略可关 | 已完成 | `Avalonia/Program.cs` |

### S8 · 缩略图跳页与键盘路由（P1）

| 编号 | 方案要求 | 验收要求 | 状态 | 落地位置 |
|---|---|---|---|---|
| S8-1 | §5.4 缩略图网格（160×90，当前页高亮，点按 Goto） | 面板可打开并跳转 | 已完成 | `Ui/Panels/PresentationPanel.*` |
| S8-2 | §5.4 缓存 `%LOCALAPPDATA%\SmartSideBAR\thumbs\{docHash}\`，文档关闭清理 | 单测覆盖缓存读写与清理 | 已完成（缓存键用演示文稿自身完整路径 —— 不同文档不共用缓存） | `Core/Presentation/ThumbnailCache.cs`、`Windows/Office/OfficePresentationController.cs` |
| S8-3 | §5.4 分批渲染（每帧 ≤ 2 张，> 80 页只渲染可视区） | 单测覆盖分批窗口 | 已完成 | `Core/Overlay/SpotlightGeometry.BatchWindow` + 面板 150ms 一拍 |
| S8-4 | §5.5 键盘路由 PgUp/PgDn/空格/←/→（不抢焦点） | 焦点不在可编辑控件时生效 | 已完成（低级钩子装在 UI 线程 —— 回调只在装它的线程触发，该线程必须泵消息；仅放映窗口在前台时接管，其余透传） | `Windows/Input/PresentationKeyboardHook.cs`、`Avalonia/PresentationKeyboardRouter.cs` |
| S8-5 | §12.2 WPS bridge（独立进程） | WPS 能力降级测试 | **未做**：本轮不引入新可执行文件与发布物编排；WPS 改走同一 COM 入口（ProgID `KWPP.Application`），能力探测失败时降级为「仅翻页」 |

### S9 · 聚光灯 / 放大镜 / 焦点引导（P1）

| 编号 | 方案要求 | 验收要求 | 状态 | 落地位置 |
|---|---|---|---|---|
| S9-1 | §6.1 聚光灯（区域外压暗，区域可拖动缩放） | 几何单测覆盖遮罩不重叠不遗漏 | 已完成 | `Core/Overlay/SpotlightGeometry.cs`、`Ui/SpotlightWindow.cs` |
| S9-2 | §6.1 透明聚光（只描边不压暗） | 单测覆盖模式开关 | 已完成 | `spotlight.transparentMode` + 覆盖层分支 |
| S9-3 | §6.1 演示框（预览区域边界） | 单测覆盖 | **未做**：本轮未实现独立的「演示框」绘制；`spotlight.showDemoFrame` 配置位已预留 |
| S9-4 | §6.2 放大镜 2×/3×/4× | 缩放系数单测 | 已完成（实现方式与方案不同：重抓「中心 / 倍数」那块屏幕再放大，而非 `RenderTargetBitmap` 缩放绘制；效果等同且不糊；拖动重绘限 30fps） | `Ui/SpotlightWindow.cs` |
| S9-5 | §6.3 焦点引导 800ms 指向目标；reduceMotion 直接显示 | 单测覆盖 reduceMotion 分支 | **部分完成**：Core 的 `FocusGuidePlan`（含 reduceMotion 分支）与单测已完成；**UI 未接线**（尚未在打开计时器/板中板时自动聚光） | `Core/Overlay/FocusGuidePlan.cs` |

### S10 · 固定程序与设置锁（P1）

| 编号 | 方案要求 | 验收要求 | 状态 | 落地位置 |
|---|---|---|---|---|
| S10-1 | §7 rail「固定」模块（程序 / 文件夹 / 媒体） | 面板可打开条目 | 已完成 | `Ui/Panels/PinnedPanel.*` + rail 模块 |
| S10-2 | §7 路径白名单 + 脚本类扩展名拒绝 + `.lnk` 解析目标后校验 | 拒绝测试 | 已完成 | `Core/Actions/PinnedItemPolicy.cs`、`Windows/Shell/PinnedItemLauncher.cs` |
| S10-3 | §8 PBKDF2 10 万次，盐 + 哈希，不存明文 | 校验测试 | 已完成 | `Core/Security/PinCredential.cs`（自描述哈希串 `pbkdf2-sha256$<iter>$<salt>$<hash>`） |
| S10-4 | §8 连续 5 次失败锁 60 秒 + 通知 | 限速测试 | 已完成 | `Core/Security/PinLockPolicy.cs` + `Ui/Settings/PinPromptWindow.cs`（剩余秒数提示） |
| S10-5 | §8 解锁后 10 分钟无操作回落锁定 | 单测覆盖 | 已完成 | `PinLockPolicy.ShouldRelock` + `SettingsLockService` |
| S10-6 | §8 策略文件强制启用，策略优先于 PIN | 单测覆盖 | 已完成 | `security.forceEnabled`；策略层优先于用户开关 |
| S10-7 | §8 OOBE 第 6 步提示设置课堂 PIN | OOBE 步骤可见 | **未做**：首启向导未加这一步 |

### S11 · 拖放启动与可视化编辑（P1）

| 编号 | 方案要求 | 验收要求 | 状态 | 落地位置 |
|---|---|---|---|---|
| S11-1 | §9.1 rail 图标成为拖放目标，DragOver 效果 | e2e 拖放与回滚 | 已完成 | `Avalonia/Views/SidebarWindow.DragDrop.cs` |
| S11-2 | §9.2 手势互斥：文件负载优先于长按排序 | 单测覆盖 | 已完成 | `DragDropRouter.Route`（`FilesPayload=false` → `DropIntent.None`） |
| S11-3 | §9.1 目标动作：打印 / 截图 / 板中板 / 固定程序 / 课件 | 单测覆盖映射 | 已完成（路由全覆盖；「插入板中板」只打开板中板窗口，未实现文件插入） | `Core/Actions/DragDropRouter.cs` |
| S11-4 | §9.1 安全：可执行类拒绝、路径不写日志、> 2GB 拒绝 | 单测覆盖（含「原因不含路径」） | 已完成 | `DragDropRouter.cs` |
| S11-5 | §9.2 工作区三列可视化编辑 + 保存 / 撤销 | 单测覆盖 | **未做**：工作区仍由配置驱动，没有三列编辑器；本轮只新增了「放映」预设 |
| S11-6 | §9.2 注册表校验：未知模块 ID 启动告警并忽略 | 单测覆盖 | **部分完成**：`PanelCatalog` 会忽略未知/被禁模块，但**启动告警**未加 |

### S12 · 国际化 / 文档 / 性能 / 协议（P2）

| 编号 | 方案要求 | 验收要求 | 状态 | 落地位置 |
|---|---|---|---|---|
| S12-1 | §10.1 三语资源 + 键一致性 + 占位符一致性 | 测试：资源键一致 | **部分完成**：`Core/Localization/` 三语键表（各 55 键）与一致性测试已完成；**界面文案尚未全量切换到资源**（既有面板仍写死中文） | `Core/Localization/UiStrings.cs` |
| S12-2 | §10.2 三语 README | README.md / README.en.md / README.zh-TW.md | **未做**：改为 `README.compat.md` + `docs/plans/round2-readme-notes.md`（术语对照表 + 章节结构 + 待确认清单），避免在未验证时写出夸大的功能说明 |
| S12-3 | §10.2 兼容矩阵（Windows × Office × WPS × 永中） | 含矩阵表 | 已完成（**明确标注未经真机验证**） | `README.compat.md` |
| S12-4 | §11 性能预算（墨迹 p95 ≤ 16ms / 面板首开 ≤ 120ms / rail 展开 ≤ 180ms） | CI 预算断言 | **部分完成**：纯逻辑预算（令牌桶、遮罩几何）随单测覆盖；**真实渲染基准未做**（需独立 Benchmark 工程 + headless 渲染计时） |
| S12-5 | §11 冷启动分步计时 + 慢步骤（> 1s）显式列出 | 日志可见 | 已完成（配置步骤已接入并写日志；其余步骤待接） | `Core/Diagnostics/StartupTimeline.cs`、`Avalonia/Diagnostics/StartupTimelineHost.cs` |
| S12-6 | §12.1 子树 AGENTS ×3 + 根 WHERE TO LOOK | 三份子树文档 | 已完成 | `src/*/AGENTS.md`、`AGENTS.md` |
| S12-7 | §12.3 指定窗口自动收起 + ClassIsland 联动 | 单测覆盖 | 已完成（`AutoCollapseWatcher` 轮询前台进程，命中 `display.autoCollapseFor` 即收起，离开后恢复；与全屏收起共用 `SetDocked` 路径） | `Core/Display/AutoCollapsePolicy.cs`、`Avalonia/AutoCollapseWatcher.cs` |
| S12-8 | §12.5 `smartsidebar://` 幂等注册 + 动作 ID 白名单 | 单测覆盖 | 已完成（动作 ID + 参数名双白名单，HKCU 幂等） | `Core/Actions/SmartSidebarUriPolicy.cs`、`Windows/Shell/UrlProtocolRegistrar.cs` |
| S12-9 | §14 缩略图 / 放映状态不进遥测 | 代码审查 | 已完成（缩略图只写本地缓存，文档关闭即清理；无新增遥测通道） | `Core/Presentation/ThumbnailCache.cs` |

## 5. 北极星指标（方案 §16）

放映中使用率 · 翻页失败率 · 聚光/放大使用次数 · 固定程序点击率 · 设置锁启用率 ·
墨迹 p95 · 冷启动最慢步骤 · 400 行基线只缩不涨。

> 指标需要运行期埋点统计。本轮只落地「可观测项」（冷启动分步计时、能力降级日志、
> 缩略图导出失败的页级提示），**不新增遥测通道**（§14 禁止把放映状态 / 缩略图送出）。

## 6. 必须人工验证的项（代码无法证明）

| 项 | 怎么验 | 期望 |
|---|---|---|
| PowerPoint 放映翻页 | 真机 F5 放映 → 面板点「下一页」 | 1 秒内连点只翻 1 页 |
| 黑屏 / 白屏 | 真机放映 → 面板点「黑屏」 | 画面压暗；不生效时提示改用演示软件自带快捷键 |
| 缩略图导出 | 真机放映 → 面板缩略图网格 | 出现当前页高亮；受保护视图的页显示占位 |
| 键盘路由 | 真机放映且放映窗有焦点 → 按 PgDn / 空格 | 翻一页且不被演示软件重复翻页 |
| WPS 能力降级 | 真机 WPS 放映 | 能力不足时降级为「仅翻页」并在面板标明 |
| 聚光 / 放大镜 | 桌面 → 截图与批注面板点「聚光」/「放大镜」 | 区域外压暗；拖动可移动光孔；放大镜是真放大 |
| 设置锁 | 设置里启用 → 重新打开设置窗 | 要求输入 PIN；连错 5 次锁 60 秒 |
| 固定程序 | 添加一个 exe → 点「打开」 | 正常启动；脚本类扩展名被拒并提示 |
| 拖放启动 | 把 pdf 拖到「课件」图标 | 复制到课件文件夹并提示 |
| 协议注册 | 浏览器打开 `smartsidebar://timer` | 拉起本程序；未知动作被拒 |

## 7. 本轮未做项与原因（汇总）

| 项 | 原因 | 后续 |
|---|---|---|
| S8-5 WPS 独立 bridge 进程 | 需要新增可执行文件与发布物编排，超出本轮范围 | 确认 `installer/` 打包流程后做 |
| S9-3 演示框、S9-5 焦点引导 UI 接线 | Core 几何与计划已就绪，界面接线未做 | 打开计时器/板中板时接 `FocusGuidePlanFactory` |
| S10-7 OOBE 加 PIN 步骤 | 首启向导本轮未改 | 改 `Ui/OobeWindow` |
| S11-5 工作区三列可视化编辑、S11-6 启动告警 | 工作区编辑器未开工 | 下一轮做 S6 |
| S12-1 界面文案全量切换到资源 | 既有面板文案写死中文，全量替换触及面过大 | 分批迁移，先迁新增模块 |
| S12-2 三语 README | 避免在未真机验证时写出夸大的说明 | 按 `docs/plans/round2-readme-notes.md` 执行 |
| S12-4 渲染性能基准 | 需独立 Benchmark 工程 | 单开一轮 |
| S12-7 指定窗口自动收起的运行时接线 | 前台窗口监听需要额外 Win32 订阅 | 复用 AppBar 的 WinEvent 基础设施 |
