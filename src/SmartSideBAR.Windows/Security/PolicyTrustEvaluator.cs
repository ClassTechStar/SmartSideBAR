// 策略层可信校验 (P0-A, 平台实现)。
// ProgramData 默认对 Users 可写, 只有「管理员/系统拥有 且 非管理员主体不可写」的策略文件
// 才能作为课堂管控依据。无法读取 ACL 时按不可信处理 (fail-closed): 宁可本次会话降级策略,
// 也不把可被普通用户替换的内容当作全校管控依据。降级事件由 ConfigService 记 warning。
using System.Security.AccessControl;
using System.Security.Principal;
using SmartSideBAR.Core.Configuration;

namespace SmartSideBAR.Windows.Security;

public sealed class PolicyTrustEvaluator : IPolicyTrustEvaluator
{
    private const string AdministratorsSid = "S-1-5-32-544";
    private const string LocalSystemSid = "S-1-5-18";
    private const string TrustedInstallerSid = "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464";
    private const string CreatorOwnerSid = "S-1-3-0";
    private const string OwnerRightsSid = "S-1-3-4";

    /// <summary>允许拥有策略文件的属主 (系统维护者)。</summary>
    private static readonly HashSet<string> TrustedOwners =
        new([AdministratorsSid, LocalSystemSid], StringComparer.OrdinalIgnoreCase);

    /// <summary>可信写者: 管理员/系统/受信任安装器。</summary>
    private static readonly HashSet<string> TrustedWriters =
        new([AdministratorsSid, LocalSystemSid, TrustedInstallerSid], StringComparer.OrdinalIgnoreCase);

    /// <summary>能改动/替换策略内容的权限位。</summary>
    private const FileSystemRights RiskyRights =
        FileSystemRights.Write | FileSystemRights.Delete
        | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;

    public bool IsTrusted(string policyPath)
    {
        if (string.IsNullOrWhiteSpace(policyPath)) return false;
        try
        {
            var file = new FileInfo(policyPath);
            if (!file.Exists) return true;
            var security = file.GetAccessControl(AccessControlSections.Owner | AccessControlSections.Access);
            var owner = security.GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
            var allowRules = security.GetAccessRules(true, true, typeof(SecurityIdentifier))
                .OfType<FileSystemAccessRule>()
                .Where(r => r.AccessControlType == AccessControlType.Allow)
                .Select(r => (r.IdentityReference.Value, r.FileSystemRights));
            return IsAclTrusted(owner?.Value, allowRules);
        }
        catch
        {
            // 读不到 ACL 就无法证明不可写: fail-closed。
            return false;
        }
    }

    /// <summary>
    /// 纯判定: 属主必须是管理员/系统, 且除管理员/系统/受信任安装器外,
    /// 没有任何 Allow ACE 授予写入/删除/改权限/改属主。
    /// </summary>
    internal static bool IsAclTrusted(
        string? ownerSid, IEnumerable<(string Sid, FileSystemRights Rights)> allowRules)
    {
        if (ownerSid is null || !TrustedOwners.Contains(ownerSid)) return false;
        foreach (var (sid, rights) in allowRules)
        {
            if (TrustedWriters.Contains(sid)) continue;
            // CREATOR OWNER / OWNER RIGHTS 最终作用于属主, 已由上面的属主校验兜底
            if (sid is CreatorOwnerSid or OwnerRightsSid) continue;
            if ((rights & RiskyRights) != 0) return false;
        }
        return true;
    }
}
