// 策略层 ACL 可信判定: 属主必须是管理员/系统, 且普通主体不得拥有写入能力。
using System.Security.AccessControl;
using SmartSideBAR.Windows.Security;

namespace SmartSideBAR.Windows.Tests;

public sealed class PolicyTrustEvaluatorTests
{
    private const string Administrators = "S-1-5-32-544";
    private const string LocalSystem = "S-1-5-18";
    private const string Users = "S-1-5-32-545";
    private const string Attacker = "S-1-5-21-1-2-3-1001";

    [Fact]
    public void 管理员属主且仅管理员可写_可信()
    {
        Assert.True(PolicyTrustEvaluator.IsAclTrusted(Administrators,
        [
            (Administrators, FileSystemRights.FullControl),
            (Users, FileSystemRights.ReadAndExecute),
        ]));
    }

    [Fact]
    public void 系统属主且系统可写_可信()
    {
        Assert.True(PolicyTrustEvaluator.IsAclTrusted(LocalSystem,
        [
            (LocalSystem, FileSystemRights.Modify),
            (Users, FileSystemRights.ReadAndExecute),
        ]));
    }

    [Fact]
    public void 普通用户可修改_不可信()
    {
        // ProgramData 默认继承 Users:Modify —— 只校验属主会漏掉这种"管理员拥有但谁都能改"
        Assert.False(PolicyTrustEvaluator.IsAclTrusted(Administrators,
        [
            (Administrators, FileSystemRights.FullControl),
            (Users, FileSystemRights.Modify),
        ]));
    }

    [Fact]
    public void 普通用户可追加写_不可信()
    {
        Assert.False(PolicyTrustEvaluator.IsAclTrusted(Administrators,
        [
            (Administrators, FileSystemRights.FullControl),
            (Users, FileSystemRights.AppendData),
        ]));
    }

    [Fact]
    public void 普通用户可改权限或删除_不可信()
    {
        Assert.False(PolicyTrustEvaluator.IsAclTrusted(Administrators,
            [(Users, FileSystemRights.ChangePermissions)]));
        Assert.False(PolicyTrustEvaluator.IsAclTrusted(Administrators,
            [(Users, FileSystemRights.Delete)]));
        Assert.False(PolicyTrustEvaluator.IsAclTrusted(Administrators,
            [(Users, FileSystemRights.TakeOwnership)]));
    }

    [Fact]
    public void 属主不是管理员或系统_不可信()
    {
        Assert.False(PolicyTrustEvaluator.IsAclTrusted(Attacker,
        [
            (Administrators, FileSystemRights.FullControl),
        ]));
    }

    [Fact]
    public void 属主缺失_不可信()
    {
        Assert.False(PolicyTrustEvaluator.IsAclTrusted(null, []));
    }

    [Fact]
    public void 文件不存在_没有策略层可降级()
    {
        var evaluator = new PolicyTrustEvaluator();
        Assert.True(evaluator.IsTrusted(
            Path.Combine(Path.GetTempPath(), "ssb-missing-" + Guid.NewGuid().ToString("N") + ".json")));
    }
}
