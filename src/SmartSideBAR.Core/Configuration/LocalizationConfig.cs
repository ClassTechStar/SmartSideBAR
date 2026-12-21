// 界面语言（方案 §10.1）。空字符串 = 跟随系统 CurrentUICulture。
namespace SmartSideBAR.Core.Configuration;

public sealed record LocalizationConfig
{
    /// <summary>语言标记: zh-CN / zh-TW / en；空 = 跟随系统。</summary>
    public string Language { get; init; } = "";
}
