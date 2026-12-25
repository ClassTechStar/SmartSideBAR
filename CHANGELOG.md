# 更新日志

本项目版本号写在 `Directory.Build.props` 的 `<Version>`。
格式参考 [Keep a Changelog](https://keepachangelog.com/zh-CN/)，版本号遵循语义化版本。

## [Unreleased]

### 缺陷修复（全项目一致性审计，2026-12-25）
- **设置锁遮罩**：未解锁时的遮罩回到 `Ui/Settings/SettingsWindow.axaml`（`LockOverlay`），
  code-behind 不再运行时 `new Border/TextBlock`；锁状态在首帧前确定，窗口不会先闪出内容再被盖住
- **UI 约定脚本**：`scripts/check-ui-conventions.ps1` 在 Windows PowerShell 5.1 下可运行
  （补 UTF-8 BOM；`[System.IO.Path]::GetRelativePath` 改为 `Substring` 兼容 .NET Framework），
  此前 5.1 直接解析失败、脚本等于不可用
- **ADR 索引**：补 `docs/adr/adr-m4-recorder.md` / `adr-m6-ime.md` / `adr-m8-config-interop.md`，
  `docs/adr/README.md` 与 `ARCHITECTURE.md` 里被代码注释引用的三条链接不再 404
- **执行清单**：恢复 `docs/plans/` 的三份清单（README 与 AGENTS 仍引用，工作树误删）

### 深度优化第三轮（墨迹引擎：压感 / 硬件语义 / 每页墨迹 / 学科图形 / 课堂工具）
- **真实压感**：新增 `Core/Ink/StrokeModel`（压力→宽度分段线性 0.5–1.6 倍、笔锋兜底、
  速度衰减）与 `Core/Ink/StrokeModeler`（输入过滤 → 弧长重参数化 → α-β 滤波平滑 → 预测，
  自研托管实现，未引第三方代码）；`Windows/Ink/StylusPressureReader` 读 WM_POINTER 原生压感与
  笔身标志（布局不可信时自动作废，绝不把垃圾值当成「笔尾当橡皮」）
- **笔身 / 手掌 / 指尖三种擦除语义**：`Core/Ink/InputSemantics`（笔身反转 = 按笔画擦、
  倾斜笔尖 = 精确擦、手掌 = 范围擦且**默认关闭**、误判可撤销）
- **双指手势仲裁**：`Core/Ink/TwoFingerGate`（第二触点 80ms 内落下取消当前单笔）；
  `Windows/Input/SyntheticMouseFilter`（笔落下后 120ms 内忽略合成鼠标事件，防双写）
- **每页墨迹持久化**：`Core/Ink/InkLayerStore`（演示指纹 = 路径+大小+修改时间 的哈希 + 页号；
  自动清理保留最近 N 个演示 / M 天；可导出到文档同目录随 PPT 携带；文件指纹不符时按
  文件名+页数兜底）
- **学科图形库**：`Core/Ink/Shapes`（直线/虚线/点线/箭头/平行线、坐标轴与空间轴、抛物线、
  双曲线、带焦点椭圆、正圆/虚线圆、矩形、长方体、圆柱、圆锥 —— 参数化纯几何）
- **内置随机点名**：`Core/Teaching/RandomPicker` + `StudentRoster`（名单 CSV/文本导入、
  安全随机与确定性种子两种模式、一轮内不重复、轮次历史可导出）
- **厂商环境**：`Core/Presentation/AutoCollapseCatalog`（ICC 20 家白板进程折叠目录）、
  `Windows/Presentation/FloatingBarInterceptor`（桌面画板/悬浮条拦截，**只隐藏不杀、默认关**）、
  `Windows/Shell/ClassroomSweep`（课堂清场：先列目标 → 确认 → 优先正常关闭，强杀需二次确认）
- **输入设备画像与机型预设**：`Core/Ink/InputProfile`（鼠标/触控/笔/数位板四套）、
  `DevicePreset`（希沃三/五/六代、鸿合、MAXHUB）
- **放映边界**：末页轮询兜底、`PresentationResume` 续上次页、边缘翻页区判定
- **合规与协作**：`TOS.md`、`docs/faq.md`、`docs/signing.md`（SignPath 接入步骤）、
  `THIRD_PARTY_NOTICES.md`（SPDX 清单）、`AGENTS.md` 增 AI 代理协作条款
- 既有批注层保持兼容：`InkCanvas` 的公开 API 只增不改（压感/角色为可选参数），
  文件按 partial 拆分 618 → 319 行；收笔 Catmull-Rom 平滑改为增量 α-β 平滑

### 深度优化第二轮（S7–S12：放映控制 / 聚光 / 固定程序 / 设置锁 / 拖放 / 协议）
- **S7 放映模式（P0，本轮核心）**：新增 `Core/Presentation/`（`PageTurnGate` 翻页令牌桶、
  `PresentationCapabilities` 能力集与降级、`PresentationMonitor` 状态机
  Idle→SlideshowDetected→ControllerReady→Ended、`IPresentationController` 窄接口、
  `ThumbnailCache` 本地缓存）；新增 `Windows/Office/`（`RunningObjectTable` 遍历 ROT 取运行实例、
  `OfficePresentationController` late-binding COM 控制器、`OfficeThumbnailExporter` 导出缩略图、
  `OfficeKeyInjector` 投递黑屏/白屏按键）与 `Windows/Presentation/PresentationService`
  （探测→状态机→控制器→令牌桶一条链）。新增 rail 模块「放映控制」与 `PresentationPanel`
  （首页/上一页/下一页/末页/黑屏/白屏 + 缩略图网格跳页，缩略图按批渲染）
- **S7 能力探测降级**：COM 调用连续失败 3 次自动降级为「仅翻页」；失败一律转成
  「现象 / 原因 / 建议」三段式提示，不把 COM 异常抛到 UI
- **S7 放映工作区**：检测到放映 → 通知中心留档 + 自动切到「放映」工作区（策略可关）；
  键盘路由（PgUp/PgDn/空格/←/→）走低级键盘钩子，**仅在放映窗口拥有焦点时接管**，其余透传
- **S9 聚光 / 放大镜**：新增 `Core/Overlay/`（`SpotlightGeometry` 四带遮罩几何、
  `FocusGuidePlan` 焦点引导计划）与 `Ui/SpotlightWindow.cs` 覆盖层（区域外压暗 #C000000、
  透明聚光只描边、放大镜重抓中心小块放大）；「截图与批注」面板新增「聚光」「放大镜」磁贴
- **S10 固定程序与媒体**：新增 `Core/Actions/PinnedItemPolicy`（路径白名单复用
  `ActionValidation.IsAllowedPath`、脚本类扩展名拒绝、`.lnk` 必须先解析真实目标再校验）；
  新增 `Windows/Shell/PinnedItemLauncher`（COM 解析快捷方式 + 工作目录启动）；新增 rail 模块
  「固定」与 `PinnedPanel`（打开 / 移除）
- **S10 课堂设置锁**：新增 `Core/Security/`（`PinCredential` PBKDF2-HMAC-SHA256 10 万次，
  自描述哈希串存盐+迭代次数，固定时间比较；`PinLockPolicy` 连续 5 次失败锁 60 秒、
  解锁后 10 分钟无操作回落锁定；`PinStore` 独立文件 `settings-lock.json`，原子落盘，
  **不写明文、不进 config.json**）；设置窗打开前校验，失败弹 PIN 窗；管理员策略可强制启用
- **S11 拖放启动**：新增 `Core/Actions/DragDropRouter`（文件负载优先于长按排序、
  可执行类扩展名拒绝、超 2GB 拒绝、扩展名白名单、**拒绝原因不回显文件路径**）；
  rail 图标成为拖放目标（`SidebarWindow.DragDrop.cs`，用 Avalonia 11.3 的
  `DataTransfer`/`DataFormat.File` 新 API）
- **S12 国际化**：新增 `Core/Localization/`（`UiStrings` + 三语键表，zh-CN / zh-TW / en），
  键集合与占位符一致性由测试保证
- **S12 协议与性能**：新增 `smartsidebar://` 幂等注册（HKCU，只接受
  `toggle/timer/annotate/collapse` 动作 ID 与白名单参数）；新增 `Core/Diagnostics/StartupTimeline`
  冷启动分步计时（慢于 1 秒的步骤显式列出）
- **§12 协作**：新增子树知识库 `src/*/AGENTS.md` ×3、兼容矩阵 `README.compat.md`、
  本轮执行清单 `docs/plans/optimization-round2-checklist.md`
- 测试新增 131 个用例方法（`[Fact]`/`[Theory]` 属性 496 → 627；Theory 展开后共 778 项全绿：Core 589 / Windows 34 / Avalonia 155）
- **收尾修正（自查发现）**：
  - 放映检测不再把 PowerPoint 的**编辑窗口**（`PPTFrameClass`）误判成「正在放映」——
    只按进程名兜底会让「打开着的 PowerPoint」触发放映工作区；新增 `PPTFrameClass` 反向名单与回归测试；
    另外 COM 说「没有放映会话」时按「没有放映」处理，不让状态机停在半路
  - 缩略图缓存改为**按演示文稿隔离**（缓存键取 COM 的文档完整路径），不同文档不再共用一份缓存
  - 缩略图生成（COM 导出 + 文件 IO + PNG 编码）移出 UI 线程，后台出图后回 UI 线程建位图；
    COM 访问加锁串行化，避免与翻页并发
  - 放映键盘路由在 **UI 线程**安装（低级钩子的回调只在安装它的线程触发，该线程必须泵消息）
  - 聚光/放大镜底图只抓一次（原来每次拖动重抓整屏）+ 拖动重绘限 30fps
  - `presentation.thumbnailWidthPx/HeightPx`、`security.pbkdf2Iterations` 从死键接成实键；
    `display.autoCollapseFor` 接上运行时（`AutoCollapseWatcher`）
  - 新界面（PIN 弹窗 / 聚光描边）改用设计令牌语义色，不再写死十六进制

### 深度优化（S0/S1/S3/S4/S5）
- **S0 工程卫生**：新增 `AGENTS.md`（栈/纪律/入口/门禁）；`scripts/verify_file_size.py`
  + `file-size-baseline.json` 单文件 400 行棘轮（9 个存量基线只缩不涨，CI 接入）；
  新文件超 400 行门禁红
- **S1 课堂计时**：`Core/Timers/ClassroomTimer`（倒计时/正计时、暂停恢复、到点只触发一次）；
  共享 `TimerHost` + `TimerPanel`（1/3/5/10 分预设、模式切换、独立窗口）+ 置顶大字 `TimerWindow`；
  rail 新增「课堂计时」模块；到点弹 Toast 并留档通知中心
- **S3 URI 方案白名单**：新增 `Core/Actions/UriSchemePolicy`（默认
  `http/https/icc/ms-screenclip/classisland`，策略层 `policy.allowedUriSchemes` 可增删）；
  `IsAllowedUrl` 与 `SidebarViewModel.OpenLink` 接白名单，拒绝 `javascript:/file:/data:` 并给
  `code/message/hint` 三段式提示
- **S4 课件小部件**：`Core/Teaching/CoursewareScanner`（扩展名过滤、修改时间倒序、上限截断）；
  `TeachingConfig`（目录/开关/上限）；rail 新增「课件」模块与 `CoursewarePanel`，一键默认程序打开
- **S5 外部看门狗**：`Core/Diagnostics/GuardianPolicy`（正常退出不拉起、5s 延迟、
  1 小时最多 3 次、第 2 次 `SSB_SAFE_MODE=1` 安全模式）；新增 `SmartSideBAR.Guardian` 控制台项目
- 测试新增 26 项（Core 21 / Avalonia 1 / rail 计数 2 / 其他），
  总计 614 项全绿


### 缺陷修复
- **悬浮球固定左上角**：旧配置把「未设置位置」写成 `(0,0)`，恢复时被当成合法偏移。
  新增 `floatBall.placed` 标记，只有用户拖动过才信任 `x/y`；未摆放一律回默认位（右侧 62% 高度），
  拖动/吸附/越界回写时置位。`Opened` 后重新落一次位置，规避平台在 `Show` 时覆盖 `Position`
- **悬浮球扇形展开导致进程退出**：入场动画对 `ScaleTransform` 直接做属性动画，
  Avalonia 内部 `TransformAnimator` 抛 `InvalidCastException`（AppDomain fatal）。
  移除缩放动画，保留交错淡入
- **设置页右侧内容被裁切**：页面 `ScrollViewer` 禁用横向滚动、`PageHost` 内容横向拉伸，
  并缩短外观/录屏页过长的 `CheckBox` 文案（说明保留在左侧描述）；最小窗口宽度 640 下不再溢出
- 新增测试 7 项（Core 3 / Avalonia 4）：初始定位、旧零坐标迁移、扇形展开冒烟、设置页宽度约束

### 全项目跨组件审计修复
- **隐藏侧栏仍占用工作区**：`ToggleSidebar` 隐藏时未注销 AppBar，屏幕右缘残留 72DIP 空白；
  现在隐藏前先收面板并 `Detach`，恢复时重新 `Attach`；收起为底角方块时按"显示侧栏"会先 undock
- **面板宽度设置不生效**：`ApplyDesignTokens`/滑入动画用令牌 380 覆盖了 `display.panelWidthDip`；
  统一以配置为唯一事实源，设置关闭后轨宽/面板宽度即时重排（不再需要重启）
- **安全模式/AppBar 注册失败时面板打不开**：补 Avalonia 窗口回退几何，展开面板时自行扩窗并贴屏缘
- **液态玻璃开关被旧快照覆盖**：常规页与外观页重复写 `appearance.liquidGlass`，批量保存后写者胜；
  该键改为外观页唯一属主
- **清空热键不生效**：空/非法热键现在先注销旧绑定，并在注册冲突时用 Toast 明确提示未生效项
- **悬浮球拖到副屏被拉回**：吸附与扇形展开改用球当前所在显示器的工作区（新增 `WorkAreaFromPoint`）
- **配置健壮性**：单个字段类型不符只重置该字段（不再整树回退默认）；`null` 写入恢复 schema 默认值
  （源生成反序列化不跑属性初始化器，删键会让 int 变 0）；键白名单改对照默认 schema，
  避免原键删除后本会话永久不可写；OOBE 完成态写入后立即锁定 `policy.*`（OOBE 内先写策略再写完成态）
- **提醒导入后不生效**：调度器订阅 `reminders` 变更并在下一 tick 以配置为准重载，避免旧列表回写覆盖
- **录屏状态卡死**：采集会话启动失败与转码泵 15s 超时都会强制复位并广播一次失败状态，不再永久"录制中"
- **其他**：USB 设备节点变化的重扫移出 UI 线程并合并；铃声 MCI 别名按播放代际关闭，避免截断下一遍；
  剪贴板 `DragQueryFile` 的 cch 由字节数改为字符数；开机自启校验当前 exe 路径并容忍注册表拒绝；
  崩溃窗按钮去掉重复 Click 接线；快捷面板"批注笔迹"统计补上 producer
- 测试 559 → 566（新增容错配置 3、调度器重载 1、面板回退扩窗 1、设置键属主 1、AppBar 宽度 1）

### 重复提醒与策略信任
- **`Reminder.Recurrence` 不再是死配置**：新增 `"mode|interval|weekday|minute"` 解析与
  `NextOccurrence`；带重复规则的一次性提醒触发后按规则顺延（不再被当作普通 once 移除），
  启动追赶同理；新增 `Reminder.AnchorAt` 保存周/双周相位锚点
- **策略层 fail-closed + DACL 校验**：除属主（Administrators/SYSTEM）外，还检查 ACL 中
  普通主体是否拥有写入/删除/改权限/改属主；ACL 读取异常按不可信处理并整层降级
  （安装器已收紧 ProgramData ACL；手工部署可用 `icacls` 复核）
- **提醒 UI 补全重复选项**：新建提醒窗新增「重复」（不重复/每天/每周/每两周）与「重复日」，
  首次仍按倒计时触发，之后按规则重复并实时预览；提醒列表显示「每天 07:00 / 每周一 08:00」
- 测试 566 → 582（重复规则解析/下一次命中 2、编码/描述 1、调度器顺延/AddReminder 2、
  策略 ACL 判定 8、提醒窗 UI 2、列表文案 1）

## [1.8.3] - 2026-12-07

### 体验修复（A/B/C/D 阶段）
- **A1 配置异步落盘**：内存先生效并立即广播，100ms 防抖合并写盘；应用启动开启、退出 `FlushPending()`；
  同步语义（默认关闭）保留给测试与命令行
- **A2 面板缓存 + 交叉过渡**：同面板再点不再重建控件树；A→B 75ms 淡出 + 75ms 淡入；
  `ReduceMotion`/安全模式直接切换
- **B1 悬浮球跨屏 DPI**：按下/拖拽时读取当前屏 `RenderScaling`，同步尺寸与位移换算
- **C2 高光零分配**：`GlassSheen.Track` 复用 `TranslateTransform`，去掉每帧数组分配
- **D1 USB 快路径**：`WM_DEVICECHANGE` 直接解 `dbcv_unitmask` 立即发布，WMI 仅做 enrichment
- 新增 7 项测试（异步落盘 3 / 盘符掩码 2 / DPI 1 / 面板缓存 1），全量 545 → 552
- 文档：`docs/plans/v1.8.1-ux-feasibility.md`（三级评估）、`v1.8.1-ux-report.md`（量化与维护）

## [1.8.1] - 2026-12-06

> 本次发布包含 M0–M5 MVVM 重构、E1/E2 动作契约，以及 v1.8.0 修补方案的落地。

### v1.8.0 修补方案落地（2026-12-06）
- **P0-A 策略层可信化**：安装器管理员安装时对 `%ProgramData%\SmartSideBAR` 收紧 ACL（幂等）；
  运行时新增 `IPolicyTrustEvaluator`，非 Administrators/SYSTEM 属主的策略层整层降级并记 warning
- **P0 级功能缺陷**：批注工具条 `ToolBtn/ActionBtn` 的 Click 从未接线，笔/擦/撤销/存/退出全部失效——已修复并加回归用例
- **P2-D 配置写入 fsync**：`tmp + flush(true) + rename`，关闭断电截断窗口
- **P2-A 崩溃文件轮转**：`crash-*.json` 启动时按最近 30 份清理
- **P2-C 打印机按需轮询**：无打印机时降至 60s 发现节奏，发现设备后回到配置间隔
- **P1-C 悬浮球拖拽节流**：16ms 最小间隔，松手仍走吸附最终定位
- **P1-D 单笔点数上限**：超过 2000 点用 RDP 抽稀，压感同步采样
- **P1-E 无障碍**：悬浮球/扇形项/批注工具条/面板磁贴补 `AutomationProperties.Name`
- **P1-F 双入口同步**：新增快捷面板 ↔ 设置页配置同步用例
- **P2-E 文档对齐**：THREAT_MODEL T1/T2/T4 与代码现状一致；README 增加 SHA256 校验与策略目录 ACL 指引
- 新增测试 18 项（Core 13 / Avalonia 5），全量 527 → 545
- CI：修复 release 任务把 ISCC 路径写死为 `Inno Setup 7` 的问题（自动探测 6/7 安装路径）；发布任务不再强制草稿

### M5 硬编码色清理与 UI 约定检查（2026-11-23）
- 新增 `scripts/check-ui-conventions.ps1`：页面/面板 code-behind 禁止代码构造控件
  （自绘窗口/批注/Toast/M3 工厂走允许清单），XAML 禁止 `Foreground/Background/BorderBrush/Fill/Stroke`
  写死颜色；当前扫描 0 违规，可挂 CI
- 首帧兜底资源集中到 `App.axaml`，删除 `SidebarWindow` / `SettingsWindow` 的重复资源字典
- `QuickSettingsPanel` 的 `White`/`#D9FFFFFF` 改为 `OnAccentFg`/`OnAccentSoftFg`；
  设置窗保存按钮同步改用 `OnAccentFg`（高对比主题下前景自动反色）
- `ThemeResources` 新增 `OnAccentSoftFg`（强调色上的次级文字），主题契约测试扩到 28 个键

### 面板级 MVVM 与主题隔离 / 主题重构启动（2026-11-23，M4 / M5）
- 主题切换不再重建侧栏面板：新增 `SidebarPanel.ApplyPalette` 与 `PanelViewModel.ApplyPalette`，
  就地重写面板级资源字典并刷新 VM 调色板快照（SVG 图标明暗、状态色画刷随 `Reload` 重建）
- `SidebarWindow.ApplyTheme` 删除 `ShowPanel(vm.ActivePanel)` 重建；切换主题保留面板实例与滚动位置，
  冒烟新增「面板实例不变 + `BodyFg` 切深色」断言
- M5 主题重构启动：`ThemeResources.ApplyContent` 统一 13 个内容色键（文字/卡片/强调/状态/录制），
  面板 XAML 的私有 `Panel*Fg/Bg` 键全部并入全局键；`PanelTheme` 只保留圆角与触控几何令牌
- 主题资源契约测试扩展到 27 个键（含录制态半透明底/描边）

### 侧栏面板 MVVM 化与动作宿主（2026-11-23，M3 / E2）
- M3：8 个侧栏面板全部改为 `XxxPanel.axaml` + 薄 code-behind（24–100 行）+
  `Ui/Panels/ViewModels/*` 面板 VM；`PanelCatalog` 工厂签名与 `RefreshNow()` 测试入口不变
- 新增共享样式 `PanelStyles.axaml` 与 `PanelTheme`：面板构造时把 `Palette` 写入面板级资源字典，
  XAML 统一走 `{DynamicResource}`；`PanelKit` 从控件工厂缩为 DPI 度量（`UiScale` / `MinHitDip`）
- `SidebarPanel` 新增 `RefreshCore()` 钩子：XAML 面板刷新只更新 VM，不再重建可视树；
  录制计时、通知中心订阅、MP3 选择等生命周期逻辑保留在 code-behind
- 面板行为与文案保持不变（含录屏计时/暂停、链接页签与内联新增、提醒铃声折叠区、快捷开关）
- E2：宿主扫描 `Assets/actions/*.json` 并接入 `ActionExecutor`（`IActionSink` / `WindowActionSink`），
  内置动作包随程序集发布；新增 `ActionHostTests`（6 项）验证扫描/执行/失败上报

### 设置窗 MVVM 化与插件契约 E1（2026-11-23，M2 / E1）
- M2：设置窗改为 `SettingsWindow.axaml` + `SettingsWindowViewModel`，8 个分页全部 VM 化
  （外观/常规/截图/录屏/设备/快捷键/诊断/关于）；`SettingsWindow.axaml.cs` 从 690 行降到 127 行、
  零控件构造，保存仍是一次 `ApplyMany`、语义不变
- 新增共享设置页样式 `SettingsStyles.axaml`；分页用 `x:DataType` 绑定，页面不再直接读 `ConfigService`
- 自动化页为过渡态：动态规则编辑器仍在页面代码后置，保存时并入同一批写盘（后续转 ItemsControl + VM）
- 新增 `SettingsPagesTests`：分页载入/收集映射 + 设置窗全分页 headless 加载
- E1：新增插件动作契约 `Core/Actions`（清单模型 / 白名单校验 / 分层合并），
  支持 `open-url / open-path / dispatch / workspace / copy-text / toast`，镜像外的未知命令只废单动作
- 新增 `ActionCatalogTests`（12 项）：合法解析、schema/版本、保留前缀、命令白名单、路径穿越、
  重复 id、策略层覆盖、超大文件

### MVVM 基座与主题资源化（2026-11-23，M0 / M1）
- M0：新增 `ObservableObject` / `AsyncRelayCommand` / `StateBase` 三个无依赖基座
  （属性通知、异步命令防重入与异常兜底、事件订阅随 State 释放），并固化
  `docs/plans/mvvm-baseline.md`（7 条冒烟链路 + 3 组像素基线）作为重构护栏
- M1：新增 `ThemeResources` 作为 Palette → 资源字典的唯一出口；
  侧栏面板宿主/标题/关闭钮、外观页、自动化页改走 `{DynamicResource}`，
  `ApplyTheme` 中逐控件赋笔刷收敛为一次资源写入
- 面板主题重建暂保留（面板仍为代码手绘），随 M3 面板迁移一并删除

### 安全与信任加固（2026-11-23，深度优化第一轮）
- **更新链哈希独立信道**：镜像代理不再提供安装包哈希（代理能同时替换安装包与其 SUMS），
  只有 GitHub 直连 / Gitee 作者自有源参与校验；镜像通道无可信哈希时停止自动下载与「立即安装」
- 直连 GitHub 拿到可信哈希后，安装包下载可回落 gh-proxy 镜像，校验仍用直连哈希
- 发行者署名更正：安装包发布者改为「ClassTechStar & Contributors」；
  README 明确与视源股份（希沃 / Seewo）无隶属关系，并新增安全承诺区（零遥测 / 不申请管理员 / 不装驱动不注入）
- README 录屏功能口径对齐实现（麦克风录制暂未支持）
- WndProc 子类化失败不再静默：写日志，全局热键失效时弹一次提示

### 体验与工程（2026-11-23）
- 设置保存改 `ConfigService.ApplyMany` 批量写入：20+ 键一次落盘、一次广播，消除逐键写放大
- 输入法角标改三字母 ISO 码（JPN/KOR/ENG…），修正 zh-CN / zh-TW 子语言映射反转
- 边缘触发条在触屏上禁用悬停展开（手指划过不再误触发），只保留点击
- 设置页导航不再按 `Grid.Children[0]` 摸视觉树，改持导航容器引用
- 设计规范页仅 Debug 构建可见，不再随正式产品发行
- 新增 `docs/adr/` 决策记录（ADR-001 / M4 / M6 / M8）与 Issue 模板（bug / feature / 安全私密渠道）
- 测试 +23（批量配置 / 输入法角标 / 更新链信任源），共 461 项

### 浅色也统一 M3（2026-11-22）
- `Light()`（玻璃浅色）与 `ClassicLight()`（经典快面）的内容色改走 `M3Palette(dark:false)`，
  与深色对称、与设置页同源；rail 胶囊各自的形态语言保留
- 浅色层级：页面底 surface 最亮（近白）、卡片 surfaceContainer 稍暗（与深色方向相反）
- 像素验证：surface (254,251,255) / surfaceContainer (241,236,244) / onSurface (27,27,31)
- 测试 +2（浅色同源 11 字段、卡片层级），共 446 项

### 侧栏深色与设置页统一（2026-11-22）
- `AppTheme.From(dark)` 的内容色改走 M3 语义色，与设置页 `M3Palette(dark)` 同源，
  消除"侧栏发灰、设置页清晰"的双轨深色
- rail 胶囊的渐变与边光环保留 v1.2 参数（形态语言，不随配色统一消失）；
  `appearance.liquidGlass` 开关仍控制胶囊质感
- 新增 3 项一致性测试：侧栏/设置页深色逐项相等、rail 形态保留、卡片全不透明

### 其他页面深色主题（2026-11-22）
- 设置窗 9 个页签深色统一走 M3 不透明 surface 阶梯（`AppTheme.ForSettings`：
  浅色保持既有玻璃/经典面，深色换 M3 语义色）
- 修正深色下 Fluent 控件模板仍按浅色渲染的问题：设置窗 / 崩溃提示窗 / OOBE
  均显式设置 `RequestedThemeVariant`（只换 Palette 不换变体会留白底控件）
- 独立窗口（崩溃提示 / OOBE）改用 `AppTheme.CurrentM3()`，与设置页同源深色
- 深色下自定义强调色过暗（亮度 < 0.55）时回退 M3 primary，保证可读
- 新增 `SettingsThemeTests` / `IndependentWindowThemeTests`：不透明性、surface 层级、
  无白块、文字可读（含像素级抽检验证）

### 设计规范页深色主题 + 物理弹簧动效（2026-11-22）
- 设计规范页新增明暗双色板陈列与深色组件对照块（`DarkPalette()` 全部取自 M3 深色语义角色）
- 新增 `Core/Design/SpringCurve`：二阶阻尼振子解析解（欠阻尼/临界/过阻尼三支），
  替代此前的 BackEase 近似；过冲量为解析值，动画时长取 0.1% 包络收敛时间
- `M3.Spring(spec)` 输出 (时长, IEasing)；`PageTime/SettleTime/...` 改由弹簧计算
- Filled 按钮前景改用 `onPrimary`（深色主题下白字对比不足的修正）
- 新增 `SpringCurveTests`（12 项物理正确性）+ 深色渲染测试

### Material Design 3 设计系统（2026-11）
- `design-tokens.json` 新增 `m3` 段：九档形状 / MD3 十五档排版 / 十档动效（对齐 mochi-compose）/
  六级海拔 / 明暗两套语义色角色（seed #2B6EE0）
- 新增 `Avalonia/Ui/M3.cs` 适配层：令牌 → CornerRadius/BoxShadows/TimeSpan/IEasing，
  以及 Card/Button/TextField/Chip/ListRow 组件工厂（含 44dip 触控兜底）
- 设置窗新增「设计规范」页（`DesignSpecPage`）：形状/色彩/排版/动效/组件五组可视化陈列
- 新增 `docs/material-design-3.md` 规范文档（含与 mochi 的差异说明、PanelKit 映射表）
- 校验：`M3DesignTests`（JSON↔C# 一致、刻度合法性）、`M3ComponentTests`（组件规格、硬编码扫描）、
  `DesignSpecPageTests`（真实渲染、触控达标）



### 借鉴 Flow.Launcher 的迁移（2026-11-22）
- 配置写盘加 `.bak` 备份：主文件损坏时自动回滚，不再丢用户全部配置
- SVG 图标加载加缓存（`ConcurrentDictionary`）：面板频繁重建不再反复解析 SVG
- 新增 `TimedOperation`：计时与记录分离的可单测耗时封装
- 崩溃日志展开完整 InnerException 链（最多 16 层，带循环保护）
- 更新检查支持 `HTTPS_PROXY`/`HTTP_PROXY` 环境变量（教室/校园网代理）

## [未发布]

## [1.8.0] - 2026-11

### 新增
- 阈值告警统一的边沿检测组件（`ThresholdMonitor`）：连续命中、迟滞带、只在状态跃迁时触发
- 有界时间窗口历史（`TimeWindowHistory`）：通知中心除 50 条上限外按 7 天回收
- 防抖闸门（`DebounceGate`）与集合按 Key 自愈合并（`CollectionDefaults`）
- 数据驱动变更说明：关于页展示当前版本更新内容，数据源为随程序集嵌入的 `CHANGELOG.md`
- 统一时钟支持暂停/恢复，侧栏收起态停表省 CPU
- 录屏暂停/继续（暂停段自动从成片时间线跳过，面板计时同步净时长）
- win-arm64 原生自包含构建与对应安装包（根因消除骁龙 ARM 机型 x64 仿真下的录屏硬编崩溃）
- Release 附 `SHA256SUMS.txt`，应用内更新下载后按哈希校验完整性
- 设置页「自动化」编辑器：条件 → 动作规则（课堂状态/全屏/时段/星期）可视化编辑，`Ruleset` 边沿触发消费；扩展状态区展示 `ExtensionRegistry` 加载/失败情况
- 高对比度主题（纯黑白强对比 + 全不透明描边，低视力/投影教室可用）与外观设置开关

### 优化
- 设置保存改为 `SetIfChanged`，未变化的键不落盘、不广播
- 内存看门狗复用通用阈值/历史组件，消除重复判定逻辑
- `.gitattributes` 统一换行规范化
- 应用内更新：单例 HttpClient、多通道探测（GitHub → 镜像代理 → Gitee）、下载进度显示与显式失败原因
- 墨迹转文字改走 WinRT InkAnalyzer 手写识别（位图 OCR 兜底）
- 录屏 x64 真机默认硬编并自动回退软编，帧池缓冲 2 → 3
- 长截图新增黑块检测（GPU 加速窗口）与拼接校验（重叠为 0 重试后显式失败，不再输出重影长图）
- EventBus 处理器异常接入日志钩子；WindowManager 拆出 `WindowRouter` 动作路由与 `DeviceEventBridge` 设备事件桥
- UI 迁 XAML（改哪迁哪）：外观设置页迁 axaml 作样板，新面板统一走 axaml
- 可访问性：设置导航/保存按钮/rail 磁贴/面板关闭钮补 AutomationProperties 命名，导航支持键盘逐站停靠
- 覆盖率门禁 40% → 55%（实测 58.8%）：补自动化规则引擎/扇形布局/热键解析/策略服务纯逻辑测试
- 设置保存改为 `ApplyMany` 批量写入：20+ 键一次落盘、一次广播，消除逐键写放大
- 输入法角标改三字母 ISO 码（JPN/KOR/ENG…），并修正 zh-CN / zh-TW 子语言映射反转
- 边缘触发条在触屏上禁用悬停展开（手指划过不再误触发），只保留点击
- 设置页导航不再按 `Grid.Children[0]` 摸视觉树，改持导航容器引用
- 设计规范页仅 Debug 构建可见，不再随正式产品发行
- WndProc 子类化失败不再静默：写日志并对全局热键失效弹一次提示
- 新增 `docs/adr/` 决策记录目录（ADR-001 / M4 / M6 / M8）与 Issue 模板（bug / feature / 安全私密渠道）

### 修复
- 配置键写入 null（配置导入脱敏路径）时 `ExpandPath` 空引用崩溃
- 版本号单一事实源失守：安装脚本版本改由 CI 从 `Directory.Build.props` 注入，产物名带架构记号
- 应用内更新永远找不到安装包：安装包名匹配规则与实际产物名对齐
- 麦克风"假开关"：设置页明确标注暂未支持并禁用
- winget 清单停在 1.5.0 且从未合入：发版后由 `winget.yml` 自动向 winget-pkgs 提交

## [1.6.0] - 2026-10

竞赛版。

### 新增
- 离线墨迹转文字、智能课堂、课堂统计、演示模式
- 面板注册表（`PanelCatalog`）与面板内容注册表（`PanelRegistry`）
- 扇形菜单角度判定（死区 + 迟滞）、拖拽采样合并、触屏滚动、分页转场
- 亮度/音量快捷调节（能力探测，设备不支持时自动隐藏）
- 应用内更新检查（GitHub Release，安装包名与大小校验）
- 配置导入导出（导出脱敏）、历史默认值迁移、跨权限单实例识别
- 时间状态机、内存看门狗、崩溃可见化、通知优先级队列
- 配置键级订阅与锁定键（策略段 `policy.` 不可被用户写）

### 修复
- CI 覆盖率门禁空转：测试项目补 `coverlet.collector`，门禁增加显式校验
- 高频移动事件导致的拖拽抖动（采样合并 + 边界一次性 DPI 换算）
- 全屏误收缩：支持 `display.excludedFullscreenWindows` 排除名单

## [1.5.0] - 2026-09

- 侧栏 + 悬浮球 + 扇形菜单主形态定稿
- 三层配置（默认 → ProgramData 策略 → APPDATA 用户）
- 设计令牌单一来源（`design-tokens.json`）
- headless 冒烟测试与像素基线断言
- Inno 安装包与 winget 清单

## [1.0.0 - 1.2.0] - 2026 早期

Electron 栈初版与过渡版本，源码存于 `archive/electron-final` 分支；
当时的界面快照目录已从主干移除（仓库瘦身），需要对照可到该分支查看。
