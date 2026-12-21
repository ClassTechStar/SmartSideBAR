// 拖放启动路由测试（方案 §9.1 / §14）: 手势优先、可执行类拒绝、大小上限、模块映射、混合批次、路径不回显。
using SmartSideBAR.Core.Actions;

namespace SmartSideBAR.Core.Tests;

public class DragDropRouterTests
{
    private const string Pdf = @"C:\Users\teacher\Documents\lesson.pdf";
    private const string Exe = @"C:\Users\teacher\Downloads\tool.exe";
    private const string Bat = @"C:\Users\teacher\Downloads\setup.bat";
    private const string Zip = @"C:\Users\teacher\Downloads\assets.zip";
    private const string Mp4 = @"C:\Users\teacher\Videos\demo.mp4";

    [Fact]
    public void 非文件载荷不触发文件动作()
    {
        var d = DragDropRouter.Route(new DropRequest("print", [Pdf], false));
        Assert.Equal(DropIntent.None, d.Intent);
        Assert.Empty(d.AcceptedPaths);
        Assert.Empty(d.RejectedPaths);
    }

    [Fact]
    public void 可执行文件被拒()
    {
        var d = DragDropRouter.Route(new DropRequest("print", [Exe], true));
        Assert.Equal(DropIntent.Rejected, d.Intent);
        Assert.Contains(Exe, d.RejectedPaths);
        Assert.Contains("可执行类文件不允许拖放启动", d.Reason);
    }

    [Fact]
    public void 批处理文件被拒()
    {
        var d = DragDropRouter.Route(new DropRequest("capture", [Bat], true));
        Assert.Equal(DropIntent.Rejected, d.Intent);
        Assert.Contains(Bat, d.RejectedPaths);
        Assert.Contains("可执行类文件不允许拖放启动", d.Reason);
    }

    [Fact]
    public void 超过2GB的文件被拒()
    {
        var d = DragDropRouter.Route(new DropRequest("print", [Mp4], true), _ => 3L * 1024 * 1024 * 1024);
        Assert.Equal(DropIntent.Rejected, d.Intent);
        Assert.Contains(Mp4, d.RejectedPaths);
        Assert.Contains("2GB", d.Reason);
    }

    [Fact]
    public void 未注入大小探针时跳过大小校验()
    {
        var d = DragDropRouter.Route(new DropRequest("print", [Mp4], true));
        Assert.Equal(DropIntent.Print, d.Intent);
        Assert.Contains(Mp4, d.AcceptedPaths);
    }

    [Theory]
    [InlineData("print", DropIntent.Print)]
    [InlineData("capture", DropIntent.Annotate)]
    [InlineData("miniboard", DropIntent.InsertToBoard)]
    [InlineData("pinned", DropIntent.OpenWithPinned)]
    [InlineData("courseware", DropIntent.CopyToCourseware)]
    public void 目标模块映射到对应意图(string module, DropIntent expected)
    {
        var d = DragDropRouter.Route(new DropRequest(module, [Pdf], true));
        Assert.Equal(expected, d.Intent);
        Assert.Contains(Pdf, d.AcceptedPaths);
        Assert.Empty(d.RejectedPaths);
    }

    [Fact]
    public void 未知模块整体拒绝()
    {
        var d = DragDropRouter.Route(new DropRequest("unknown", [Pdf], true));
        Assert.Equal(DropIntent.Rejected, d.Intent);
        Assert.Empty(d.AcceptedPaths);
        Assert.Contains("该模块不支持拖放", d.Reason);
    }

    [Fact]
    public void 混合批次按扩展名拆分()
    {
        var d = DragDropRouter.Route(new DropRequest("capture", [Pdf, Exe], true));
        Assert.Equal(DropIntent.Annotate, d.Intent);
        Assert.Contains(Pdf, d.AcceptedPaths);
        Assert.DoesNotContain(Exe, d.AcceptedPaths);
        Assert.Contains(Exe, d.RejectedPaths);
    }

    [Fact]
    public void 全部非法时整体拒绝()
    {
        var d = DragDropRouter.Route(new DropRequest("capture", [Exe, Zip], true));
        Assert.Equal(DropIntent.Rejected, d.Intent);
        Assert.Empty(d.AcceptedPaths);
        Assert.Equal(2, d.RejectedPaths.Count);
    }

    [Fact]
    public void 非清单扩展名被拒()
    {
        var d = DragDropRouter.Route(new DropRequest("pinned", [Zip], true));
        Assert.Equal(DropIntent.Rejected, d.Intent);
        Assert.Contains("不支持的文件类型", d.Reason);
    }

    [Fact]
    public void 拒绝原因不回显路径()
    {
        var d = DragDropRouter.Route(new DropRequest("print", [Exe], true));
        Assert.DoesNotContain(Exe, d.Reason);
        Assert.DoesNotContain(Path.GetFileName(Exe), d.Reason);
        Assert.DoesNotContain("Users", d.Reason);
    }

    [Fact]
    public void 混合批次的说明也不回显路径()
    {
        var d = DragDropRouter.Route(new DropRequest("capture", [Pdf, Exe], true));
        Assert.DoesNotContain(Pdf, d.Reason);
        Assert.DoesNotContain(Exe, d.Reason);
        Assert.Contains("接受 1 个文件", d.Reason);
    }

    [Fact]
    public void 允许清单覆盖文档与媒体()
    {
        Assert.Contains("pdf", DragDropRouter.AllowedExtensions);
        Assert.Contains("mp4", DragDropRouter.AllowedExtensions);
        Assert.Contains("png", DragDropRouter.AllowedExtensions);
        Assert.True(DragDropRouter.IsAllowedExtension(Pdf));
        Assert.True(DragDropRouter.IsExecutableExtension(Exe));
    }
}
