# 三语 README 改写指引（第二轮）

> **本轮未修改根 `README.md`** —— 仓库根 README 由另一次改动统一维护，本轮只读不写，
> 避免与其它并行改动冲突。**也没有产出 `README.en.md` / `README.zh-TW.md`**：
> 三语 README 属于**后续任务**，本文件不替代它。
>
> 本文件是后续补三语 README 时的**改写指引 + 已核对事实清单**，避免再开一轮大改时踩空。
> 兼容矩阵单独成文：[`README.compat.md`](../../README.compat.md)（本轮已产出）。

## 1. 现有 README.md 章节结构（照此对齐三语版本）

现有 README 的一级标题是 `# SmartSideBAR`（三语版本都保留原文，不翻译）。
下面是 14 个二级小节，翻译时保持一一对应，**不要重排顺序**：

| # | 中文小节 | 说明 |
|---|---|---|
| 1 | 为什么做它、强在哪 | 项目定位与差异点 |
| 2 | 有哪些功能 | 功能清单 —— **本轮需补 5 个新条目**（见 §3） |
| 3 | 装上就能用的版本 | 安装包与哈希校验 |
| 4 | 自己构建 | 构建 / 测试 / 打包命令 |
| 5 | 怎么用 | 基本使用说明 |
| 6 | 配置文件 | 配置键表 —— **本轮需补 5 个新配置段**（见 §4） |
| 7 | 技术栈 | 技术选型 |
| 8 | 开发命令 | 开发期命令 |
| 9 | 目录结构 | 目录树 —— **本轮新增 3 个子树目录**（见 §5） |
| 10 | 几件实现上的事 | 关键实现说明 |
| 11 | 系统要求 | 运行环境 |
| 12 | 安全承诺 | 安全边界 |
| 13 | 参与开发 | 贡献指南 |
| 14 | 许可证 | 许可证 |

## 2. 术语对照表（中文 → 英文）

| 中文 | English | 说明 |
|---|---|---|
| 侧栏 | Sidebar | 常驻侧边栏窗口 |
| 悬浮球 | Float Ball | 屏幕边缘的浮动入口 |
| 面板 | Panel | 侧栏展开后的功能页 |
| 工作区 | Workspace | 一组模块的组合预设 |
| 预设 | Preset | 工作区的一种配置 |
| 放映 | Slide Show | 演示软件的全屏播放状态 |
| 放映控制 | Slide Show Control | 本轮新增模块 |
| 放映工作区 | Slide Show Workspace | 检测到放映后自动切换的工作区 |
| 翻页 | Advance / Page Turn | 上一页 / 下一页 |
| 首页 / 末页 | First / Last Slide | 跳到首末页 |
| 黑屏 / 白屏 | Black / White Screen | 放映时压暗或还原画面 |
| 缩略图 | Thumbnail | 幻灯片小图 |
| 跳页 | Jump to Slide | 点缩略图跳页 |
| 聚光 | Spotlight | 只照亮一块区域 |
| 聚光灯 | Spotlight Overlay | 本轮新增覆盖层 |
| 放大镜 | Magnifier | 局部放大 |
| 焦点引导 | Focus Guide | 把注意力引到某个窗口 |
| 固定 | Pinned | 把常用程序钉在侧栏 |
| 固定项 | Pinned Item | 程序 / 文件夹 / 媒体 |
| 设置锁 | Settings Lock | 课堂 PIN 保护 |
| 课堂 PIN | Classroom PIN | 设置锁口令 |
| 令牌桶 | Token Bucket | 翻页限流算法 |
| 防抖 | Debounce | 连续事件合并 |
| 能力探测 | Capability Probe | 探测演示软件支持哪些操作 |
| 能力降级 | Capability Degradation | 不支持时退到「仅翻页」 |
| 拖放启动 | Drag-and-Drop Launch | 把文件拖到图标上执行 |
| 课件 | Courseware | 课件文件夹 |
| 提醒 | Reminder | 定时提醒 |
| 通知中心 | Notification Center | 消息留档区 |
| 看门狗 | Watchdog | 崩溃后自动拉起 |
| 快速设置 | Quick Settings | 侧栏内的常用开关 |
| 板中板 | Mini Board | 独立白板窗口 |
| 长截图 | Long Screenshot | 滚动页面拼接截图 |
| 录屏 | Screen Recording | 屏幕录制 |
| 输入法 | IME | 输入法切换 |
| 任务管理器 | Task Manager | 进程列表面板 |
| 兼容矩阵 | Compatibility Matrix | 系统 × 演示软件支持表 |

## 3. 「有哪些功能」需新增的条目

1. **放映控制**：检测到 PowerPoint / WPS 放映 → 自动切工作区 → 翻页 / 首页末页 / 黑屏白屏 / 缩略图跳页；
   一秒内只翻一页（防连触）。
2. **聚光与放大镜**：讲课时框住重点区域，其余压暗；或对局部实时放大。
3. **固定程序**：把课堂常用的程序 / 文件夹 / 媒体钉在侧栏，一点即开。
4. **课堂设置锁**：给设置页加 PIN，公共机房里学生改不动配置。
5. **拖放启动**：把文件拖到侧栏图标上直接打印 / 插入批注 / 复制到课件文件夹。

> 每条都要注明「**未经真机验证**」的现状（见 `README.compat.md` 的诚实声明）。

## 4. 「配置文件」需新增的配置段

| 点分路径 | 类型 | 默认 | 说明 |
|---|---|---|---|
| `presentation.*` | 段 | — | 放映模式：开关 / 自动切工作区 / 工作区名 / 翻页冷却(ms) / 键盘导航 / 缩略图尺寸与批量 / 追加的进程名与窗口类 |
| `pinned.items[]` | 数组 | `[]` | 固定项：id / 名称 / 路径 / 类型(program·folder·media) / 参数 / 顺序 |
| `security.*` | 段 | — | 设置锁：开关 / 策略强制 / 最大失败次数 / 锁定秒数 / 空闲回落分钟 / PBKDF2 迭代次数 |
| `spotlight.*` | 段 | — | 聚光：开关 / 压暗不透明度 / 透明模式 / 放大倍数 / 焦点引导时长 / 演示框 |
| `localization.language` | string | `""` | 界面语言（空 = 跟随系统）；可选 zh-CN / zh-TW / en |
| `display.autoCollapseFor` | 数组 | `[]` | 指定窗口自动收起（进程名列表） |

> PIN 的盐与哈希**不在配置里**，在 `%APPDATA%\SmartSideBAR\settings-lock.json`。

## 5. 「目录结构」需新增的目录

```
src/SmartSideBAR.Core/Presentation/   放映：令牌桶 / 状态机 / 能力集 / 缩略图缓存
src/SmartSideBAR.Core/Security/       课堂 PIN：哈希 / 锁定策略 / 持久化
src/SmartSideBAR.Core/Overlay/        聚光与焦点引导的几何计算
src/SmartSideBAR.Core/Localization/   三语字符串表
src/SmartSideBAR.Windows/Office/      Office / WPS 的 COM 适配
src/SmartSideBAR.Windows/Presentation/ 放映窗口探测与服务编排
```

### 本轮新增的三份子树知识库（AGENTS.md）

| 文件 | 内容 |
|---|---|
| `src/SmartSideBAR.Windows/AGENTS.md` | 平台层：WHERE TO LOOK / 硬性约定 / 反模式 / 热点文件 |
| `src/SmartSideBAR.Avalonia/AGENTS.md` | UI 层：同上结构 |
| `src/SmartSideBAR.Guardian/AGENTS.md` | 看门狗进程：同上结构 |

> 三语 README 的「参与开发」一节可以顺带提一句「各子目录有各自的 `AGENTS.md` 约定」，
> 方便读者定位到平台层 / UI 层的详细规则。

## 6. 待人工确认清单

- **真机验证**：PowerPoint 放映翻页 / 黑屏白屏 / 缩略图导出 / WPS 能力降级 ——
  全部需在真实演示软件上跑一遍，未验证前不要在 README 写「支持」。
- **术语贴合度**：上文对照表里的「聚光 / 跳页 / 令牌桶」等词是否被一线教师理解，
  需要课堂场景的反馈；不确定的词建议在 README 里加一句白话解释。
- **图标清单**：本轮新增 `presentation.svg` / `pinned.svg` / `spotlight.svg`，
  **明暗两套都有**（`Assets/icons/` 与 `Assets/icons-white/` 各一份，已核对）。
  `Ui/Panels/PanelCatalog.cs` 里登记的图标名是 `fluent:presentation` / `fluent:pin`；
  **待确认**：`fluent:` 前缀与这两个 SVG 是否指向同一张图、线条粗细是否与既有图标一致。
  三语 README 的配图需求（是否插图、插哪几张）尚未确定。
- **永中支持**：进程名与放映窗口类名未在真机确认，目前兼容矩阵标注为「不支持」。
  补法是在用户层配置追加 `presentation.processNames` / `presentation.windowClasses`（**不需要改代码**），
  但补完之后能否走 COM 仍要单独确认。
- **Windows 版本下限口径不一致**：README「系统要求」写 Windows 10 1803+，
  `README.compat.md` 主矩阵写 1809+。三语版本必须统一口径，别各写各的。
- **测试数字已过时**：README「技术栈」写的「552 个用例」不是最新值。
  翻译前先跑一次 `dotnet test` 取最新数字再写进去，别把旧数字翻到三种语言里。

## 7. 后续任务建议

1. 先按本文件补 `README.en.md`（英文读者最多）。
2. 再补 `README.zh-TW.md`（港台用语与简中差异最大的一批词要逐条校对）。
3. 三语版本统一从 `README.compat.md` 引用兼容矩阵，不要各写一份。
4. 真机验证完成后再把「预期可用（未在真机验证）」改成「已验证」。
