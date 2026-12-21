// 冷启动分步计时宿主（方案 §11）。
// 时间线本体在 Core（StartupTimeline），这里只持有全局实例供启动期与诊断页读取。
using SmartSideBAR.Core.Diagnostics;

namespace SmartSideBAR.Avalonia.Diagnostics;

internal static class StartupTimelineHost
{
    public static StartupTimeline Timeline { get; } = new();

    /// <summary>慢步骤阈值：超过 1 秒的步骤显式列出（方案 §11）。</summary>
    public static readonly TimeSpan SlowThreshold = TimeSpan.FromSeconds(1);

    /// <summary>生成中文摘要：每步「阶段=耗时」，慢步骤额外标注。</summary>
    public static string Describe() => Timeline.Describe(SlowThreshold);
}
