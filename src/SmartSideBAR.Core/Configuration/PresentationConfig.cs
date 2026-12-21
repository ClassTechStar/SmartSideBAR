// 放映模式配置（方案 §5）。用户层可改；policy 层可整项关闭。
namespace SmartSideBAR.Core.Configuration;

public sealed record PresentationConfig
{
    /// <summary>放映模式总开关（关掉后不探测、不注册面板入口）。</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>检测到放映时自动切到放映工作区（可在策略里关掉）。</summary>
    public bool AutoSwitchWorkspace { get; init; } = true;

    /// <summary>放映工作区名称（对应 workspace.presets 里的名字）。</summary>
    public string WorkspaceName { get; init; } = "放映";

    /// <summary>翻页防抖窗口 (ms)。1 秒内最多翻一页（Luminalium 同源）。</summary>
    public int PageTurnCooldownMs { get; init; } = 1000;

    /// <summary>放映工作区下是否接管 PgUp / PgDn / 空格 / 左右方向键。</summary>
    public bool KeyboardNavigation { get; init; } = true;

    /// <summary>缩略图宽度 (px)。</summary>
    public int ThumbnailWidthPx { get; init; } = 160;

    /// <summary>缩略图高度 (px)。</summary>
    public int ThumbnailHeightPx { get; init; } = 90;

    /// <summary>每帧最多生成几张缩略图（分批渲染，避免卡 UI）。</summary>
    public int ThumbnailBatchSize { get; init; } = 2;

    /// <summary>缩略图面板最多渲染多少页（超出只渲染可视区）。</summary>
    public int ThumbnailMaxCount { get; init; } = 200;

    /// <summary>追加的演示软件进程名（小写，不含 .exe）。空 = 只用内置清单。</summary>
    public List<string> ProcessNames { get; init; } = [];

    /// <summary>追加的放映窗口类名。空 = 只用内置清单。</summary>
    public List<string> WindowClasses { get; init; } = [];
}
