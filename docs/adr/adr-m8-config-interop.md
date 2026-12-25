# ADR-M8：配置模型与 Electron 版逐字段互认

- 状态：已定（已落代码）
- 相关代码：`src/SmartSideBAR.Core/Configuration/SidekickConfig.cs`、`ConfigJsonContext.cs`、`ConfigService.cs`
- 上游基线：v1.2.0 `src/shared/types.ts` 与 `services/config.ts`

## 背景

技术栈从 Electron 换到 Avalonia（ADR-001），但用户的 `config.json` 不能跟着换：
已经配好的链接、提醒、课表、外观如果换代即丢，升级就变成「重装重配」。
同时两个版本可能并存一段时间（回退、双机），配置必须能双向读写。

## 决定

1. **逐字段同构**：`SidekickConfig` 的字段名与 v1.2.0 `types.ts` 一一对应，JSON 命名 camelCase；
   `config.version` 保留，落后于 `SidekickConfig.CurrentVersion` 时迁移并落盘。
2. **源生成序列化**：`ConfigJsonContext` 登记全部会被读写的类型。集合与枚举不登记会在
   `Set<T>` 时抛 `NotSupportedException`，因此新增字段必须同时改模型与上下文。
3. **三层合并**：默认值 → ProgramData 策略 → APPDATA 用户层；深合并跳过 `null`，
   **未知字段保留**（持久化以 `JsonNode` 为根，不落成强类型回写）。
4. **写入走白名单**：`ConfigService.Set / SetIfChanged / ApplyMany` 只接受默认 schema 中存在的
   点分路径；`policy.` 前缀在 OOBE 完成后锁定。
5. **`null` 表示「恢复默认」而不是删键**：源生成反序列化不执行 record 属性初始化器，
   缺键会让 `int` 变成 0；因此 null 写入会回填 schema 默认值。
6. **容错反序列化**：单个字段类型不符只重置该字段并重试（最多 8 次），不整树回退默认，
   避免「一个字段写坏 → 设置页全默认 → 一保存覆盖全部配置」。

## 代价

1. **双登记负担**：新增配置项必须同时改 `SidekickConfig`、`ConfigJsonContext`（必要时还有
   白名单可见性），漏一处就是运行时异常或静默拒绝写入。
2. **大小写与命名是契约**：改字段名等于破坏与旧文件的互认，只能新增不能重命名。
3. **钳制逻辑分家**：`appearance` / `floatBall` / `display` 的钳制在 Core 的 Normalize 类，
   与 v1.2.0 `config.ts` 加载尾段逐条对齐；两边漂移时以 Core 为准并补测试。
4. **路径变量**：`{Pictures}` / `{Videos}` 在加载时展开，写盘时保留占位符，跨机器才有意义。

## 变更记录

- 2026-12：随第二轮优化扩充 `presentation` / `pinned` / `security` / `spotlight` / `localization`
  与 `ink` 段；新增集合类型一律在 `ConfigJsonContext` 登记。
