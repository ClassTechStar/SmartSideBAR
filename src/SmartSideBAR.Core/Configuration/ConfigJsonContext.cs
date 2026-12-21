// JSON 源生成 (AOT/Trim 友好, 方案 §9 风险缓解), camelCase 与 Electron config.json 互认。
using System.Text.Json.Serialization;
using SmartSideBAR.Core.Configuration;
using SmartSideBAR.Core.Scheduling;

namespace SmartSideBAR.Core.Configuration;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(SidekickConfig))]
[JsonSerializable(typeof(List<LinkItem>))]
[JsonSerializable(typeof(IReadOnlyList<LinkItem>))]
[JsonSerializable(typeof(List<Reminder>))]
[JsonSerializable(typeof(IReadOnlyList<Reminder>))]
[JsonSerializable(typeof(OobeState))]
[JsonSerializable(typeof(AppearanceConfig))]
[JsonSerializable(typeof(FloatBallConfig))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(long))]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(double))]
// 数组/集合：ConfigService.Set<T> 序列化的是调用方的 T，未登记的集合类型会抛
// NotSupportedException（写 policy.disabledModules / links 时必踩）。
[JsonSerializable(typeof(string[]))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(LinkItem[]))]
[JsonSerializable(typeof(Reminder[]))]
// 迭代新增（P0/P1/P2）: 诊断配置与临时日程调整
[JsonSerializable(typeof(DiagnosticsConfig))]
[JsonSerializable(typeof(ScheduleOverride))]
[JsonSerializable(typeof(List<ScheduleOverride>))]
[JsonSerializable(typeof(ScheduleOverride[]))]
// 智能课堂: 课表 (设置页文本解析 → List<LessonPeriod> 走 Set<T>)
[JsonSerializable(typeof(List<Scheduling.LessonPeriod>))]
[JsonSerializable(typeof(Scheduling.LessonPeriod))]
// 智能课堂: 自动化规则 (设置页「自动化」编辑器整组读写 automation.rules)
[JsonSerializable(typeof(List<AutomationRuleConfig>))]
[JsonSerializable(typeof(AutomationRuleConfig))]
[JsonSerializable(typeof(AutomationRuleConfig[]))]
[JsonSerializable(typeof(List<AutomationConditionConfig>))]
// 第二轮优化（方案 §5/§7）: 放映配置与固定项集合（ConfigService.Set<T> 需登记类型）
[JsonSerializable(typeof(PresentationConfig))]
[JsonSerializable(typeof(SmartSideBAR.Core.Actions.PinnedItemDefinition))]
[JsonSerializable(typeof(List<SmartSideBAR.Core.Actions.PinnedItemDefinition>))]
[JsonSerializable(typeof(SmartSideBAR.Core.Actions.PinnedItemDefinition[]))]
public sealed partial class ConfigJsonContext : JsonSerializerContext;
