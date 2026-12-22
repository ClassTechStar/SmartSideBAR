# SmartSideBAR

给教学大屏用的侧边工具栏。贴在屏幕边上，把上课常用的那几个操作（控制放映、截图、批注、切输入法、看 U 盘）收进一个抽屉里，不用再满屏幕找。

主要跑在希沃这类交互智能平板和 Windows OPS 一体机上，按触屏操作做的，不需要键盘也能用。

> 本项目面向希沃等教学大屏硬件做使用体验适配，但与广州视源电子科技股份有限公司（Seewo / 希沃）**没有任何隶属、授权或背书关系**，不是官方产品。

## 为什么做它、强在哪

教学一体机上的工具不少，但普遍有两件事没做好：一是**批注只能画不能认**（画完就是一堆像素），二是**工具不懂课表**（上课了还得手动切模式）。SmartSideBAR 把这两件事当核心来做，这两年又往「演示侧栏」补了一块：

- **离线墨迹智能双引擎**：手绘图形收笔自动变规整几何（纯几何算法，无第三方依赖），手写板书收笔自动变可复制文本（Windows 系统引擎）。两个引擎全部在本机跑，课堂数据不出机房——这对学校场景不是加分项，是准入项。
- **能控制正在放映的 PPT**：检测到 PowerPoint / WPS 开始放映，侧栏自动切到「放映」工作区，翻页 / 首页末页 / 黑屏白屏 / 缩略图跳页都能直接点。一秒内只翻一页，触屏连点不会连翻。
- **批注层是课堂级的**：有压感的屏上粗细随手压变化；笔尾朝下自动变橡皮；手掌放上去就是一块大橡皮；笔迹按幻灯片页码存着，翻回去还在。
- **懂课表**：内置时间状态机，上课到点自动换工作区、自动闭麦低优先级提醒，下课自动恢复。教师只管讲课。
- **能证明在用**：批注笔迹、转文字次数、截图张数按日统计，一键把今日批注图+课堂笔记+统计打成 zip 带走。

工程上，界面规格全部收敛在一份 `design-tokens.json`（改规格先过 903 个测试里的基线检查），每晚 CI 跑三遍全量测试抓偶发问题，崩溃有结构化记录并支持安全模式自救。

## 有哪些功能

**侧栏本体**

| | |
|---|---|
| 图标轨 (rail) | 72px 图标条 + 380px 滑出面板；长按图标 500ms 可以拖着排序，松手就记住 |
| 三种触发形态 | 常驻胶囊 / 极细触发条点击展开 / 极细触发条悬停滑出。后两种收起来时只占 14px，防误触 |
| 工作区 | 「默认 / 上课 / 批注 / 放映」四套预设，一键换掉 rail 上的模块组合；**智能课堂**模式下到点自动切，检测到放映也会自动切 |
| 悬浮球 | 可拖着走，松手自动贴边；闲时自己变暗；双击开合侧栏 |
| 全屏时自动收起 | 检测到全屏应用 1.2 秒后缩成底角方块，退出后自己回来 |
| 指定窗口自动收起 | 名单里的程序（希沃白板、班级工具等）跑到前台，侧栏自动收起，离开后回来 |
| 通知中心 | 提醒、U 盘、录屏这些事件都留一份记录，面板里能翻能删 |

**演示与强调**

| | |
|---|---|
| 放映控制 | 检测到放映自动切工作区并通知；首页 / 上一页 / 下一页 / 末页 / 黑屏 / 白屏都可点 |
| 翻页限速 | 一秒内只翻一页（触屏连点、回声按键都不会连翻），冷却时长可配 |
| 缩略图跳页 | 放映时导出当前演示文稿的缩略图网格，当前页高亮，点哪页跳哪页；只在本机缓存，文档关闭即清理 |
| 键盘路由 | 放映窗口在前台时，`PgUp`/`PgDn`/空格/方向键直接翻页；不抢焦点，不影响你在别的软件里打字 |
| 聚光 | 讲重点时把讲台以外压暗，只留一块亮的；透明模式只描边不压暗 |
| 放大镜 | 框一块区域局部放大（真放大，不是拉伸整屏），拖动可移动 |
| 能力降级 | WPS 这类对象模型有差异的演示软件，探测到能力不足时自动退成「仅翻页」，面板上标明当前能力集 |

**截图与批注**

| | |
|---|---|
| 区域截图 | 框一块，存或者复制。多屏和高 DPI 都是对的 |
| 屏幕批注 | 全屏透明层上直接画：铅笔、荧光笔、激光笔、直线/箭头/矩形/椭圆、橡皮、撤销 |
| 真实压感 | 有压感的屏幕笔上，粗细随手压变化；没有压感的设备用速度模拟笔锋（起笔收笔渐细） |
| 笔身 / 手掌 / 指尖 | 笔尾朝下自动变橡皮（整条笔画擦掉）；手掌并拢是范围擦；倾斜笔尖是小范围精确擦。手掌擦默认关，误擦可撤销 |
| 墨迹转形 | 手画的圆/矩形/三角形收笔后自动换成干净图形，工具条上可关 |
| 转文字 | 「文」工具写下板书，收笔自动识别成文本，一键复制 —— 走 Windows 系统引擎，**全程离线** |
| 设备画像 | 鼠标 / 触控 / 屏幕笔 / 数位板四套参数自动切换（平滑强度、预测时长、压感倍率、手掌阈值），也可手动指定 |
| 机型预设 | 希沃三/五/六代、鸿合、MAXHUB 一键套用推荐参数（压感倍率、手掌阈值、悬浮条拦截） |
| 课堂统计 | 批注笔迹/转文字/截图/提醒按日计数，「打包带走今日成果」（批注图+课堂笔记+统计 → 一个 zip） |
| 板中板 | 一块 860×560 的浮动小白板，当演算纸用，能存成 PNG |
| 长截图 | 选窗口后自动滚屏拼接 |
| 录屏 | MP4 (H.264)，帧率可配（麦克风录制暂未支持，设置里已明确标注） |

**设备与提醒**

| | |
|---|---|
| 输入法切换 | 一键中英切换，图标上带角标；热键可改 |
| U 盘监控 | 插拔 2 秒内弹提醒，移动硬盘能认出来，忽略哪些类型可配 |
| 打印机状态 | 定时查，缺纸/卡纸/离线会弹通知 |
| 定时提醒 | 一次性的、间隔的、整点的都行，支持顺延和换铃声 |
| 快捷链接 | 自己加网页入口，按分类分页，比如 DeepSeek、GLM 这类网页版 AI |
| 任务管理器 | 一键拉起 |

**课堂工具与公共机房**

| | |
| 固定程序 | 把常用的程序、文件夹、媒体钉在侧栏，一点即开；路径要过白名单，脚本类扩展名拒绝 |
| 拖放启动 | 把文件拖到 rail 图标上：打印 / 导入批注 / 复制到课件文件夹 / 用固定程序打开 |
| 课堂设置锁 | 给设置页加课堂 PIN，公共机房里学生改不动配置；连错 5 次锁 60 秒，解锁后 10 分钟无操作自动回落锁定 |
| 外部拉起 | 注册 `smartsidebar://` 协议，别的工具可以让本程序切侧栏、开计时器、开批注 |

**设置**

| | |
| 快捷设置面板 | rail 齿轮点进去是 80px 大磁贴开关，常用的几个都在这 |
| 完整设置窗 | 左侧导航，9 个分页（设计规范页仅调试构建可见） |
| 两种主题 | 经典纯白（默认）和液态玻璃，强调色可以跟 Windows 系统色 |
| 界面语言 | 界面文案资源已备好 zh-CN / zh-TW / en 三语（键集合与占位符由测试守着），当前版本以简体中文为主 |
| OOBE | 首次启动 6 步引导，可以跳过 |
| 白名单 | 管理员可通过 `ProgramData` 下的策略文件关掉某些模块 |

### 正在路上（核心逻辑已就绪，界面还没接线）

下面这些**代码和单测都在**，但还没有可点的入口，所以先不当作现成功能卖 —— 想用可以自己接：

| | 现状 |
|---|---|
| 每页墨迹 | 笔迹按「演示指纹 + 页号」持久化、可随 PPT 携带、自动清理 —— 存好了，**还没接到放映页号上** |
| 边缘翻页区 | 左右边缘 96px 的翻页判定有了，**箭头和点击没做** |
| 墨迹回放 | 回放帧调度有了，**播放界面没做** |
| 冻结帧 | —— **未开工**（视频讲解时定格标注） |
| 学科图形库 | 坐标轴/抛物线/双曲线/带焦点椭圆/柱体等 16 类参数化几何有了，**工具条入口和渲染没做** |
| 内置随机点名 | 名单导入、安全随机、一轮不重复、历史导出都有了，**面板没做**（希沃 ICC 仍可用） |
| 悬浮条 / 桌面画板拦截 | 只隐藏不杀进程的拦截器有了，**开关和通知没接** |
| 课堂清场 | 先列目标→确认→优先正常关闭，**按钮没做** |
| 隐藏页 / 自动播放提示 | —— **未开工**（属修改演示文稿内容，要先做确认门） |

详见 [`docs/plans/optimization-round3-checklist.md`](docs/plans/optimization-round3-checklist.md) 的逐项状态。

## 装上就能用的版本

去 [Releases](https://github.com/ClassTechStar/SmartSideBAR/releases) 下安装包，双击装：普通教学机/PC 选 `SmartSideBAR-v{version}-x64-Setup.exe`，ARM 一体机（如骁龙 X 系列）选 `SmartSideBAR-v{version}-arm64-Setup.exe`。装在当前用户目录下，不需要管理员权限。

安装包是源码构建的（`dotnet publish` + Inno Setup），**目前没有做代码签名**（之前试过自签根证书，往用户机器里装根 CA 这事风险太大，已经去掉了；走 SignPath 免费签名的接入步骤见 [`docs/signing.md`](docs/signing.md)）。SmartScreen 要弹「仍要运行」就点一下。

**下载后建议核对哈希**（Release 同时提供 `SHA256SUMS.txt`）：

```powershell
# 1. 计算本地安装包哈希
certutil -hashfile .\SmartSideBAR-v1.8.3-x64-Setup.exe SHA256
# 2. 与 Release 里的 SHA256SUMS.txt 对应行比对（大小写不敏感）
# 3. 不一致就不要运行，重新从 GitHub 官方 Release 下载
```

> 策略层（`%ProgramData%\SmartSideBAR\config.json`）只有在文件属主为 Administrators/SYSTEM 时才作为课堂管控依据。
> 学校批量下发时请用管理员账号创建该目录并收紧 ACL（示例：`icacls "%ProgramData%\SmartSideBAR" /inheritance:r /grant:r "Administrators:(OI)(CI)F" /grant:r "Users:(OI)(CI)RX"`）；
> 普通教师账户写入的策略文件会被识别为"不受信策略"并忽略，诊断日志会留下 warning。

学校电教批量部署可以用 winget：`winget install ClassTechStar.SmartSideBAR`。清单源在 `packaging/winget/`，发版后由 CI 自动向 winget-pkgs 提交（流程见该目录 README）。

## 自己构建

要 .NET 10 SDK。

```bash
git clone https://github.com/ClassTechStar/SmartSideBAR.git
cd SmartSideBAR

# 构建 + 跑测试
dotnet build SmartSideBAR.slnx -c Release
dotnet test SmartSideBAR.slnx

# 发布单文件
dotnet publish src/SmartSideBAR.Avalonia -c Release -r win-x64 \
  --self-contained -p:PublishSingleFile=true -p:PublishTrimmed=true \
  -p:TrimMode=partial -p:EnableCompressionInSingleFile=true \
  -o artifacts/app

# 打安装包（要装 Inno Setup；版本号只看 Directory.Build.props <Version>，
# 发版时 CI 用 /DAppVersion=x.y.z 注入，本地手工编译可省略该参数走脚本内兜底值）
iscc /DAppVersion=1.8.3 installer/SmartSideBAR.iss
```

平时开发直接跑就行：

```bash
dotnet run --project src/SmartSideBAR.Avalonia
```

> 早期 Electron 版本的源码在 `archive/electron-final` 分支，当时的版本快照目录已从主干移除（仓库瘦身），需要对照界面可到该分支查看。

## 怎么用

**侧栏**：点屏幕边缘的图标轨展开；点轨底的箭头或者双击空白处收起。点图标出面板，`Esc` 或者鼠标离开 5 秒后自己收。长按图标 500ms 进入拖拽排序。工作区在快捷设置面板顶上切。

**默认热键**（设置里能改）：

| 按键 | 功能 |
|--------|------|
| `Ctrl+Shift+A` | 区域截图 |
| `Ctrl+Shift+D` | 屏幕批注 |
| `Ctrl+Shift+L` | 长截图 |
| `Alt+Q` | 悬浮球开关 |
| `Ctrl+Shift+I` | 输入法切换 |

**讲 PPT**：PowerPoint / WPS 按 F5 开始放映后，侧栏自动切到「放映」工作区，面板里翻页、首页末页、黑屏白屏、缩略图跳页都能点。放映窗口在前台时 `PgUp`/`PgDn`/空格/方向键也能翻页。

**讲重点**：截图与批注面板里有「聚光」和「放大镜」两块 —— 聚光把讲台以外压暗只留一块亮的，放大镜对一块区域局部放大。

**批注工具条**：铅笔、荧光笔、激光笔、直线、箭头、矩形、椭圆、橡皮，6 种颜色，细中粗三档，转形开关，撤销/清空/存笔迹/存截图。收笔后手绘的闭合图形会自动转成规整形状。

**上课模式**：设置里填上课表（如 `8:00-8:45 语文; 8:55-9:40 数学`），到点自动切「上课」工作区，USB 插拔这类提示自动闭麦（不丢，都进了通知中心）。

**演示模式**：比赛/公开课前设环境变量 `SSB_DEMO=1` 再启动，内存守护等自动重启机制全部豁免——现场绝不允许软件自己重启自己。

**首次启动**：会有 6 步引导（欢迎 → 选角色 → 环境检测 → 偏好 → 上手练习 → 完成），两三分钟的事，也可以直接跳过。

## 配置文件

配置分三层，后一层盖前一层：程序内置默认 → `%ProgramData%\SmartSideBAR\config.json`（管理员策略）→ `%APPDATA%\SmartSideBAR\config.json`（用户自己的）。

常用的几个键：

| 键 | 干什么的 | 默认 |
|----|------|------|
| `appearance.liquidGlass` | 液态玻璃质感，false 是经典纯白 | `false` |
| `appearance.accent` | 强调色，`"auto"` 跟随 Windows 系统 | `"auto"` |
| `appearance.reduceMotion` | 关掉过渡动画 | `false` |
| `display.railTrigger` | 触发形态 `always`/`edge`/`edge-hover` | `"always"` |
| `display.sidebarSide` | 停靠在 `left` 还是 `right` | `"right"` |
| `display.autoCollapseFor` | 指定窗口自动收起（进程名列表） | `[]`（白板进程名单内置） |
| `workspace.presets` | 工作区预设（名字 + 模块列表） | 默认/上课/批注/放映 |
| `rail.order` | rail 图标顺序（长按排序后写入） | `[]` |
| `capture.inkToShape` | 墨迹转形 | `true` |
| `ink.realPressure` | 读真实压感（关掉则一律走速度模拟笔锋） | `true` |
| `ink.nibMode` | 笔锋 `off`/`speed`/`pressure` | `"speed"` |
| `ink.deviceProfile` | 输入设备画像 `auto`/`mouse`/`touch`/`stylus`/`tablet` | `"auto"` |
| `ink.boardModel` | 机型预设 `generic`/`seewo3`/`seewo5`/`seewo6`/`hite`/`maxhub` | `"generic"` |
| `ink.enablePalmErase` | 手掌即范围擦（默认关，误判会擦掉笔迹） | `false` |
| `ink.enablePenBarrelErase` | 笔身反转当橡皮 | `true` |
| `ink.predictionMs` | 笔迹预测时长 (0–16) | `6` |
| `presentation.enabled` | 放映模式总开关 | `true` |
| `presentation.autoSwitchWorkspace` | 检测到放映自动切工作区 | `true` |
| `presentation.pageTurnCooldownMs` | 翻页冷却 (ms) | `1000` |
| `presentation.thumbnailWidthPx` / `thumbnailHeightPx` | 缩略图尺寸 | `160` / `90` |
| `pinned.items[]` | 固定项（id / 名称 / 路径 / 类型 / 参数 / 顺序） | `[]` |
| `security.settingsLockEnabled` | 课堂设置锁 | `false` |
| `security.maxAttempts` / `lockoutSeconds` / `idleRelockMinutes` | 连错几次锁、锁多久、多久没动回落锁定 | `5` / `60` / `10` |
| `spotlight.dimAlpha` / `magnifyFactor` | 聚光压暗程度 / 放大倍数 | `0.75` / `2.0` |
| `localization.language` | 界面语言 `zh-CN`/`zh-TW`/`en`（空=跟随系统） | `""` |
| `lesson.periods` / `automation.lessonMode` | 课表与智能课堂开关 | `[]` / `true` |
| `floatBall.idleOpacity/idleDelayMs` | 悬浮球闲时变暗 | `0.55` / `4000ms` |
| `display.triggerWidthDip` | 触发条宽度 (8–40) | `14` |
| `display.hoverExpandDelayMs` | 悬停展开延时 ms (0–800) | `150` |
| `display.collapseDelaySec` | 移出收起延时秒 (0.5–30) | `5` |
| `display.topmostPolicy` | 置顶 `never`/`normal`/`always` | `"normal"` |
| `display.railWidthDip` / `panelWidthDip` | 图标轨/面板宽度 | `72` / `380` |
| `display.iconDip` | rail 图标尺寸 (20–40) | `28` |
| `display.sidebarHotkey` | 呼出/隐藏侧栏热键 (空=不注册) | `""` |
| `display.collapseOnFocusLoss` | 窗口失活自动收起面板 | `false` |
| `updates.enabled` / `updates.autoCheck` | 应用内检查更新与每日自动检查 | `true` / `true` |
| `updates.autoDownload` | 发现新版后后台下载缓存（安装仍需点击） | `false` |

界面尺寸、颜色、动效这些规格集中在仓库根的 `design-tokens.json` 里，编译时嵌进程序。想改 UI 规格就先改这个文件，`DesignTokensTests` 会盯着别改坏。

课堂设置锁的 PIN **不在** `config.json` 里（那文件能导出导入），它单独放在 `%APPDATA%\SmartSideBAR\settings-lock.json`，只存 PBKDF2 加盐哈希。

## 技术栈

| 层 | 用什么 | |
|------|------|------|
| UI | [Avalonia](https://avaloniaui.net/) 11.x + Svg.Skia | 界面 |
| 运行时 | .NET 10，自包含单文件约 15MB | 开了 ReadyToRun 和裁剪 |
| 核心逻辑 | `SmartSideBAR.Core` | 配置、调度、墨迹引擎、放映状态机这些，不依赖 UI，能单测 |
| 平台层 | `SmartSideBAR.Windows` | AppBar、热键、录屏、USB 监控、Office/WPS COM 放映控制，走 P/Invoke + WinRT |
| 测试 | xUnit | 903 个用例：Core 692 + Windows 56 + Avalonia 155（含 headless 冒烟、像素基线、DI 图守卫、字体门禁） |

## 开发命令

```bash
dotnet build SmartSideBAR.slnx -c Debug     # 构建
dotnet test SmartSideBAR.slnx               # 全部测试（903 个）
dotnet run --project src/SmartSideBAR.Avalonia   # 跑起来
dotnet format SmartSideBAR.slnx --verify-no-changes  # 格式检查，CI 会卡这个
dotnet publish src/SmartSideBAR.Avalonia -c Release -r win-x64 ...  # 发布
```

CI 做的事：扫密钥 → 构建/测试/覆盖率(≥40%)/格式检查 → 上传产物；打 `v*` 标签时用 Inno 打安装包、建 Release 草稿；另外有个 nightly 每晚跑三遍全量测试抓偶发问题。

## 目录结构

```
SmartSideBAR/
├── design-tokens.json            # 界面规格（几何/颜色/动效/阴影）
├── Directory.Build.props         # 版本号写在这（<Version>）
├── src/
│   ├── SmartSideBAR.Avalonia/    # 主线 UI
│   │   ├── Ui/                   # 主题、窗口、面板、Toast、悬浮球、批注、聚光
│   │   ├── Views/                # SidebarWindow（rail + 面板容器 + 拖放落点）
│   │   ├── ViewModels/           # rail 与面板的视图模型
│   │   └── WindowManager.cs      # 窗口生命周期、动作分发
│   ├── SmartSideBAR.Core/        # 纯逻辑，可单测
│   │   ├── Configuration/        # 三层配置
│   │   ├── Design/               # design-tokens 的 C# 镜像
│   │   ├── Ink/                  # 墨迹引擎：压感模型、平滑预测、硬件语义、图形库
│   │   ├── Presentation/         # 放映状态机、能力集、白板折叠目录
│   │   ├── Security/             # 课堂 PIN（PBKDF2 + 锁定策略）
│   │   ├── Overlay/              # 聚光几何、焦点引导
│   │   ├── Localization/         # 三语字符串表
│   │   └── Links/ Scheduling/ FloatBall/ Devices/ Diagnostics/ Teaching/ ...
│   └── SmartSideBAR.Windows/     # Win32/WinRT/COM 平台层
│       ├── AppBar/               # 系统工作区预留（最大化窗口不压侧栏）
│       ├── Office/               # PowerPoint / WPS COM 放映控制器
│       ├── Ink/                  # 原生压感与笔身标志读取
│       └── Recording/ Capture/ Devices/ Input/ Presentation/ Shell/ ...
├── tests/                        # Core.Tests / Windows.Tests / Avalonia.Tests
├── installer/                    # Inno Setup 脚本
├── packaging/winget/             # winget 清单
├── scripts/                      # bench-p28.mjs 性能采样
├── docs/                         # ARCHITECTURE.md 结构速览、faq.md
├── README.compat.md              # 兼容矩阵（Windows × Office × WPS × 永中）
├── TOS.md                        # 使用条款（课堂数据 / 拦截器 / 清场边界）
└── THIRD_PARTY_NOTICES.md        # 第三方组件 SPDX 清单
```

## 几件实现上的事

**动效**：全局统一了几档时长（微反馈 120ms、面板 180ms、窗口 250ms、菜单交错 32ms），都从令牌取。`reduceMotion` 打开后全部跳过。触屏按下去是填充加深加轻微缩放，选中是填充加贴边色条。

**墨迹平滑**：自己写的 α-β 滤波（不是直接抄 ink-stroke-modeler 的代码，所以不用带 NOTICE 义务）。输入过滤 → 弧长重参数化 → 滤波平滑 → 短预测，合成高频起伏能压掉六成以上，速度按实测速度做低通（早期版本把残差累进速度会发散，笔迹会飞出屏幕）。

**压感**：优先读 `WM_POINTER` 原生压感（0–1024）与笔身标志；读到的结构体布局不可信时（指针类型或压感离谱）一律作废 —— 宁可退回常量，也不能把垃圾值当成「笔尾当橡皮」去擦用户笔迹。

**稳定性**：单实例（二次启动会把已有窗口唤醒）；AppBar 注册失败就退回置顶模式，置顶模式下每 30 秒重申一次（一体机睡眠唤醒后置顶经常掉）；未处理异常写成 `crash-*.json`；日志按天滚动，留 14 天或 10MB 就清；截图和批注都有超时保护。

**多屏与 DPI**：业务坐标统一用 DIP，缩放 100%–250% 都试过（含 1.75/2.25/2.5 这种非整数）。侧栏、悬浮球、板中板都跟着侧栏所在屏走。显示器热插拔会重新定位。全屏检测带 1.2 秒防抖——不加的话，窗口切换动画期间会把侧栏莫名其妙收起来。

**放映控制**：用 ROT 遍历找「正在放映的那一个」实例（而不是 `GetActiveObject` 的「最后一个注册」语义 —— 那会连到用户正在编辑的窗口）；PowerPoint 的编辑窗口类 `PPTFrameClass` 单独排除，免得打开着 PPT 就误判成「正在放映」；COM 走最小权限，只读页数和当前页，不碰演示文稿正文。

**体积**：自包含单文件约 15MB。同样的功能用 Electron 做出来是 100MB 以上。

## 系统要求

- Windows 10 1803+ 或 Windows 11，64 位（录屏需要 1803+；墨迹转文字需要系统已安装中文语言包/OCR 组件，缺失时会提示而不是静默失败）
- 4GB 内存以上
- 1366×768 到 3840×2160，系统缩放 100%–250%
- 开发要 .NET 10 SDK；只有 `scripts/bench-p28.mjs` 需要 Node.js 20+
- 真实压感 / 笔身反转 / 手掌擦除需要支持这些特性的屏幕笔或触摸硬件；没有就自动退回速度模拟笔锋，功能降级但不会失灵

## 安全承诺

- **零遥测**：不收集、不上报任何使用数据，课堂数据只留在本机。
- **不申请管理员权限**：安装与运行都是当前用户权限，不做自启动提权。
- **不装驱动、不注入其他进程**：键盘/指针模拟只在本进程窗口内或用户手势后触发。
- **最小权限 COM**：控制放映只读幻灯片数与当前页，不读演示文稿正文。
- **不自动杀进程**：课堂清场是显式动作，先列目标 → 你确认 → 优先让程序正常关闭，强制结束要再确认一次。
- **拦截默认关**：桌面画板/厂商悬浮条拦截只隐藏窗口，不结束进程、不改文件，可随时关掉。
- **设置锁是课堂管理不是加密**：PIN 以 PBKDF2 加盐哈希存放且不进可导出的配置文件，但能读本机用户目录的进程理论上仍可离线尝试。
- **更新完整性**：安装包的 SHA256 只从作者自有发布源（GitHub 直连 / Gitee 同步发布）获取；第三方镜像不参与哈希，镜像无可用哈希时不会自动下载安装。
- 漏洞与安全问题请通过 Issue 私密反馈，不要公开贴利用细节。

## 文档

| | |
|---|---|
| [`README.compat.md`](README.compat.md) | 兼容矩阵：Windows × Office / WPS / 永中 的支持等级 |
| [`docs/faq.md`](docs/faq.md) | 课堂现场常见问题（放映不响应、黑屏无效、缩略图空白等） |
| [`TOS.md`](TOS.md) | 使用条款：课堂数据、设置锁、拦截器、清场的边界 |
| [`docs/signing.md`](docs/signing.md) | 代码签名（SignPath）接入方案 |
| [`THIRD_PARTY_NOTICES.md`](THIRD_PARTY_NOTICES.md) | 第三方组件与 SPDX 许可证清单 |
| [`docs/plans/`](docs/plans/) | 各轮深度优化的执行清单与未做项 |

## 参与开发

有想法开 Issue，或者直接发 PR。主线改动交之前跑一下 `dotnet test`；动了 `design-tokens.json` 记得同步 `DesignTokensTests`。改架构先改 `docs/ARCHITECTURE.md`。

用 AI 代理协作也可以，但每一行都要有人读过并负责 —— 详见 [`AGENTS.md`](AGENTS.md)。

## 许可证

[Apache-2.0](LICENSE) © 2026 ClassTechStar & Contributors

"希沃"/"Seewo" 为其权利人商标，本项目仅作兼容性描述使用，与权利人无关联。
