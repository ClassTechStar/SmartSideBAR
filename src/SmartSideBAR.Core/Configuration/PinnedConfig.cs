// 固定本地程序 / 文件夹 / 媒体（方案 §7）。
using SmartSideBAR.Core.Actions;

namespace SmartSideBAR.Core.Configuration;

public sealed record PinnedConfig
{
    /// <summary>「固定」模块总开关（管理员策略可整项关掉）。</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>固定项列表。路径须经 PinnedItemPolicy 校验后才能落盘。</summary>
    public List<PinnedItemDefinition> Items { get; init; } = [];
}
