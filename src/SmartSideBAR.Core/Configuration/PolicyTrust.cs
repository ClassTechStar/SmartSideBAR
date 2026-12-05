// 策略层信任判定 (P0-A)。ProgramData 默认对 Users 可写，
// 仅靠"管理员把文件放进去"的假设不足以作为课堂管控依据。
// 由平台层实现属主/ACL 检查，Core 只消费结论，保证纯逻辑可测。
namespace SmartSideBAR.Core.Configuration;

public interface IPolicyTrustEvaluator
{
    /// <summary>该策略文件是否由管理员/系统拥有（可信）。</summary>
    bool IsTrusted(string policyPath);
}

/// <summary>默认实现：不判断（兼容测试与非 Windows 宿主），策略层照旧生效。</summary>
public sealed class AlwaysTrustedPolicyEvaluator : IPolicyTrustEvaluator
{
    public bool IsTrusted(string policyPath) => true;
}
