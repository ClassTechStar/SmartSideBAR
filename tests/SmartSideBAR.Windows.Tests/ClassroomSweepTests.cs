// 课堂清场测试（方案 §11.3）：默认名单含白板程序、Plan() 跳过自身、无目标时的说明。
using System.Diagnostics;
using SmartSideBAR.Core.Presentation;
using SmartSideBAR.Windows.Shell;

namespace SmartSideBAR.Windows.Tests;

public sealed class ClassroomSweepTests
{
    [Fact]
    public void 默认名单包含白板程序()
    {
        var sweep = new ClassroomSweep();
        foreach (var name in AutoCollapseCatalog.WhiteboardProcesses)
            Assert.Contains(name, sweep.ProcessNames);
        Assert.Contains("easinote", sweep.ProcessNames);
        Assert.Contains("seewopincodeacher", sweep.ProcessNames);
    }

    [Fact]
    public void 默认名单包含弹窗类进程()
    {
        var sweep = new ClassroomSweep();
        foreach (var name in ClassroomSweep.PopupProcessNames)
            Assert.Contains(name, sweep.ProcessNames);
    }

    [Fact]
    public void 名单归一化去重()
    {
        var sweep = new ClassroomSweep(["EasiNote.exe", "easinote", " EASINOTE ", "chrome.exe"]);
        Assert.Equal(["easinote", "chrome"], sweep.ProcessNames);
    }

    [Fact]
    public void 配置名单追加到默认名单()
    {
        var sweep = ClassroomSweep.CreateWithExtras(["myextra.exe"]);
        Assert.Contains("myextra", sweep.ProcessNames);
        Assert.Contains("easinote", sweep.ProcessNames);
    }

    [Fact]
    public void 计划跳过当前进程自己()
    {
        var selfName = Process.GetCurrentProcess().ProcessName;
        var sweep = new ClassroomSweep([selfName]);
        var plan = sweep.Plan();

        Assert.DoesNotContain(plan.Targets, t => t.ProcessId == Environment.ProcessId);
        Assert.Contains(plan.Skipped, t => t.ProcessId == Environment.ProcessId);
    }

    [Fact]
    public void 没有匹配目标时说明原因()
    {
        var sweep = new ClassroomSweep(["__ssb_no_such_process__"]);
        var plan = sweep.Plan();

        Assert.Empty(plan.Targets);
        Assert.Equal("没有匹配到需要清理的进程", plan.Reason);
        Assert.Equal(ClassroomSweep.NoTargetReason, plan.Reason);
    }

    [Fact]
    public void 正常关闭不会关掉自己()
    {
        var sweep = new ClassroomSweep();
        var self = new SweepTarget(Process.GetCurrentProcess().ProcessName, Environment.ProcessId, string.Empty);

        Assert.Empty(sweep.RequestClose([self]));
        Assert.False(Process.GetCurrentProcess().HasExited);
    }

    [Fact]
    public void 强制结束不会杀掉自己()
    {
        var sweep = new ClassroomSweep();
        var self = new SweepTarget(Process.GetCurrentProcess().ProcessName, Environment.ProcessId, string.Empty);

        Assert.Empty(sweep.ForceKill([self]));
        Assert.False(Process.GetCurrentProcess().HasExited);
    }
}
