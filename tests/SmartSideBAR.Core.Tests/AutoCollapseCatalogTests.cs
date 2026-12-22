// 白板进程名目录测试（方案 §11.1）：ICC 20 家名单、大小写/.exe 不敏感、桌面批注名单可区分。
using SmartSideBAR.Core.Presentation;

namespace SmartSideBAR.Core.Tests;

public sealed class AutoCollapseCatalogTests
{
    /// <summary>ICC Automation 节的 20 条厂商映射（桌面批注与 easINote 同进程，故此处 19 个不同进程名）。</summary>
    private static readonly string[] IccVendorProcesses =
    [
        "easinote", "easicamera", "easinote3", "easinote3c", "easinote5c",
        "seewopincodeacher", "seewopincoteacher", "hitetouchpro", "hitelightboard", "hitecamera",
        "wxboardmain", "zysmartboard", "oldzyboard", "mswhiteboard",
        "admoxwhiteboard", "admoxbooth", "qpoint", "yiyunvisualpresenter",
        "maxhubwhiteboard", "pptslideshow",
    ];

    [Fact]
    public void 名单逐条包含ICC二十家厂商()
    {
        foreach (var name in IccVendorProcesses)
            Assert.Contains(name, AutoCollapseCatalog.WhiteboardProcesses);

        // ICC 的 20 条映射一条不少（含桌面批注那条）
        Assert.True(AutoCollapseCatalog.WhiteboardProcesses.Count >= 20,
            $"白板名单应覆盖 ICC 的 20 条映射，实际 {AutoCollapseCatalog.WhiteboardProcesses.Count} 条");
    }

    [Fact]
    public void 总名单覆盖白板与桌面批注()
    {
        // Names = 白板名单 + 桌面批注名单（去重）：ICC 的 20 条映射落在 20 个不同进程名上
        // （桌面批注与 easINote 同进程；希沃教师端按两种拼写各收一条），
        // 再加希沃桌面批注 = 21 个不同进程名。
        Assert.True(AutoCollapseCatalog.Names.Count >= 20,
            $"总名单应不少于 20 个进程名，实际 {AutoCollapseCatalog.Names.Count} 个");
        foreach (var name in IccVendorProcesses)
            Assert.Contains(name, AutoCollapseCatalog.Names);
        Assert.Contains("seewolauncher2desktopannotation", AutoCollapseCatalog.Names);
        Assert.Equal(AutoCollapseCatalog.Names.Count, AutoCollapseCatalog.Names.Distinct().Count());
    }

    [Fact]
    public void 希沃教师端两种拼写都命中()
    {
        // ICC 映射表写的是 seewopincodeacher，而 SeewoPincoTeacher 本身的小写是 seewopincoteacher
        // —— 真机未确认哪个是真实进程名，两种都收进白名单。
        Assert.True(AutoCollapseCatalog.IsWhiteboardProcess("SeewoPincoTeacher"));
        Assert.True(AutoCollapseCatalog.IsWhiteboardProcess("seewopincodeacher"));
        Assert.True(AutoCollapseCatalog.IsWhiteboardProcess("seewopincoteacher"));
        Assert.True(AutoCollapseCatalog.IsWhiteboardProcess("SeewoPincoTeacher.exe"));
    }

    [Fact]
    public void 白板进程判定命中名单()
    {
        Assert.True(AutoCollapseCatalog.IsWhiteboardProcess("easinote"));
        Assert.True(AutoCollapseCatalog.IsWhiteboardProcess("SeewoPincoTeacher"));
        Assert.True(AutoCollapseCatalog.IsWhiteboardProcess("MaxHubWhiteboard"));
        Assert.False(AutoCollapseCatalog.IsWhiteboardProcess("chrome"));
        Assert.False(AutoCollapseCatalog.IsWhiteboardProcess(null));
        Assert.False(AutoCollapseCatalog.IsWhiteboardProcess("   "));
    }

    [Fact]
    public void 进程名比较忽略大小写与exe后缀()
    {
        Assert.True(AutoCollapseCatalog.IsWhiteboardProcess("EasiNote.exe"));
        Assert.True(AutoCollapseCatalog.IsWhiteboardProcess("EASINOTE.EXE"));
        Assert.True(AutoCollapseCatalog.IsWhiteboardProcess("  EasiNote  "));
        Assert.True(AutoCollapseCatalog.IsWhiteboardProcess("easINote"));
        Assert.False(AutoCollapseCatalog.IsWhiteboardProcess("easinote.exe.bak"));
    }

    [Fact]
    public void 桌面批注名单与白板名单可区分()
    {
        // 桌面批注名单非空，且与白板名单是两个独立概念
        Assert.NotEmpty(AutoCollapseCatalog.IgnoreDesktopAnnotationProcesses);
        Assert.NotEqual(AutoCollapseCatalog.WhiteboardProcesses, AutoCollapseCatalog.IgnoreDesktopAnnotationProcesses);

        // EasiNote 桌面批注：既是白板程序，又被单列为桌面批注
        Assert.True(AutoCollapseCatalog.IsDesktopAnnotationProcess("easinote"));
        Assert.True(AutoCollapseCatalog.IsDesktopAnnotationProcess("EasiNote.exe"));

        // 普通白板程序不在桌面批注名单里 —— 两类可区分
        Assert.False(AutoCollapseCatalog.IsDesktopAnnotationProcess("easicamera"));
        Assert.False(AutoCollapseCatalog.IsDesktopAnnotationProcess("hitecamera"));
        Assert.True(AutoCollapseCatalog.IsWhiteboardProcess("easicamera"));

        Assert.False(AutoCollapseCatalog.IsDesktopAnnotationProcess(null));
        Assert.False(AutoCollapseCatalog.IsDesktopAnnotationProcess("chrome"));
    }

    [Fact]
    public void 进程名规范化去exe后缀()
    {
        Assert.Equal("easinote", AutoCollapseCatalog.NormalizeProcessName("EasiNote.exe"));
        Assert.Equal("easinote", AutoCollapseCatalog.NormalizeProcessName("  EasiNote  "));
        Assert.Equal(string.Empty, AutoCollapseCatalog.NormalizeProcessName(null));
        Assert.Equal(string.Empty, AutoCollapseCatalog.NormalizeProcessName("   "));
    }
}
