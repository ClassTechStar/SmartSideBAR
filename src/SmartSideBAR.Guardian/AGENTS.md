# SmartSideBAR.Guardian —— 子树知识库

> 子树范围：`src/SmartSideBAR.Guardian/`。独立的轻量控制台看门狗进程（方案 S5 / §7.1）。
> 上级约定见仓库根 [`AGENTS.md`](../../AGENTS.md)；分层边界见 [`docs/namespaces.md`](../../docs/namespaces.md)。

## WHERE TO LOOK

| 要做的事 | 去这个文件 |
|---|---|
| 拉起策略（退出码语义 / 次数上限 / 安全模式时机 / 最小间隔） | `../SmartSideBAR.Core/Diagnostics/GuardianPolicy.cs`（36 行，纯逻辑，可单测） |
| 进程编排（找主程序 → 启动 → 等待退出 → 决定是否再拉起） | `Program.cs`（102 行） |
| 目标主程序怎么定位 | `Program.cs` → `ResolveTarget`：先看 `--target <exe>`，否则同目录的 `SmartSideBAR.Avalonia.exe` / `SmartSideBAR.exe` |
| 传给主程序的参数怎么转发 | `Program.cs` → `ExtractForwardArgs`：`--` 之后的参数原样转发给主程序 |
| 安全模式开关 | `Program.cs`（第 2 次拉起时设 `SSB_SAFE_MODE=1`）+ Core `Diagnostics/CrashContext.cs`（主程序侧读取 `SafeMode`） |
| 项目依赖边界 | `SmartSideBAR.Guardian.csproj`（只 `ProjectReference` 到 `SmartSideBAR.Core`） |

## CONVENTIONS

1. **只引用 Core**：本项目不引用 `SmartSideBAR.Windows`、`SmartSideBAR.Avalonia`，也不引用它们的传递依赖。
2. **决策逻辑放 Core**：拉不拉起、要不要进安全模式，全部由 `Core/Diagnostics/GuardianPolicy.cs` 判定；`Program.cs` 只做进程编排，不写业务 if-else。
3. **退出码语义固定**：`0` = 目标正常退出；`2` = 未找到目标主程序（用法错误）；`3` = 启动目标失败；其余 = 透传目标自身的退出码。
4. **安全模式靠环境变量**：Guardian 只负责设 `SSB_SAFE_MODE=1`，不自己实现安全模式（由主程序读 `CrashContext.SafeMode` 生效）。
5. **不自我守护**：Guardian 自己退出后不再被拉起，重启由安装器 / 更新器负责，避免两个进程互相拉起。
6. **不泄露路径**：日志只写「启动失败 / 退出码 / 原因」，不打印目标主程序的完整路径（可能含用户名）。
7. **单文件 ≤ 400 行**。

## ANTI-PATTERNS

| 别这么写 | 为什么 |
|---|---|
| 在 `Program.cs` 里写重启决策（几次重启后停、第几次进安全模式） | 规则已经集中在 Core `GuardianPolicy` 并有单测；复制一份必然与策略漂移，次数上限与安全模式时机会对不上。 |
| 让 Guardian 引用 Avalonia / Windows 层 | 它是独立轻量进程，引用 UI 层会把整个 UI 拖进看门狗进程，破坏「主程序崩了还能被拉起」的初衷。 |
| 给 Guardian 自己做重启 | Guardian 崩溃后再拉起另一个 Guardian，会形成进程风暴；重启职责在安装器 / 更新器。 |
| 把 `--` 之后的参数当 Guardian 自己的参数解析 | 那段是给主程序透传的；误吞会让主程序收不到真实启动参数。 |
| 吞掉目标的退出码 | 调用方要靠退出码判断成功与否；只写一行日志再 `return 0` 会让上层误判。 |
| 在日志里打印目标主程序的完整路径 | 路径可能含用户名，属于不必要的敏感信息外泄。 |
| 在 Guardian 里直接改配置或写注册表 | Guardian 只做进程编排；配置与注册表变更属主程序与安装器的职责。 |

## 热点文件

| 文件 | 行数 | 说明 |
|---|---|---|
| `Program.cs` | 102 | 入口 + 进程编排；本项目唯一的文件 |
| `../SmartSideBAR.Core/Diagnostics/GuardianPolicy.cs` | 36 | 拉起策略（规则实际住在这里，Core 不属于本子树但强耦合） |

> 本项目目前**没有**被打包进安装流程 —— Guardian 与安装器的协同方式仍列在根 `AGENTS.md` 的「待确认」里；
> 未确认前不要修改 `installer/` 的打包流程。
