// 策略层属主校验 (P0-A, 平台实现)。
// ProgramData 默认对 Users 可写，只有 Administrators / SYSTEM 拥有的策略文件才可作为
// 课堂管控依据。无法读取 ACL 时按可信处理（fail-open）：宁可保留既有部署的管控，
// 也不因为个别 ACL 形态把全校策略一次性作废；降级事件由 ConfigService 记 warning。
using System.Security.AccessControl;
using System.Security.Principal;
using SmartSideBAR.Core.Configuration;

namespace SmartSideBAR.Windows.Security;

public sealed class PolicyTrustEvaluator : IPolicyTrustEvaluator
{
    private const string AdministratorsSid = "S-1-5-32-544";
    private const string LocalSystemSid = "S-1-5-18";

    public bool IsTrusted(string policyPath)
    {
        try
        {
            var file = new FileInfo(policyPath);
            if (!file.Exists) return true;
            var security = file.GetAccessControl(AccessControlSections.Owner);
            var owner = security.GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
            if (owner is null) return true;
            return owner.Value is AdministratorsSid or LocalSystemSid;
        }
        catch
        {
            return true;
        }
    }
}
