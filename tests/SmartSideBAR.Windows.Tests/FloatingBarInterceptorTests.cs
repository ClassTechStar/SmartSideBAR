// 悬浮条 / 桌面画板拦截测试（方案 §11.2）。
// 只测纯判定与名单 —— headless CI 无桌面，不在这里真的装 WinEvent 钩子。
using SmartSideBAR.Windows.Presentation;

namespace SmartSideBAR.Windows.Tests;

public sealed class FloatingBarInterceptorTests
{
    [Fact]
    public void 默认关闭()
    {
        using var interceptor = new FloatingBarInterceptor();
        Assert.False(interceptor.IsEnabled);
    }

    [Fact]
    public void 命中默认类名应隐藏()
    {
        Assert.True(FloatingBarCatalog.ShouldHide("EasiNoteFloatingBar", null));
        Assert.True(FloatingBarCatalog.ShouldHide("INKWORKSPACE", null));
        Assert.True(FloatingBarCatalog.ShouldHide("  SeewoFloatingBar  ", null));
    }

    [Fact]
    public void 未命中不应隐藏()
    {
        Assert.False(FloatingBarCatalog.ShouldHide("StandardInputWindow", "chrome"));
        Assert.False(FloatingBarCatalog.ShouldHide(null, null));
        Assert.False(FloatingBarCatalog.ShouldHide("   ", "   "));
    }

    [Fact]
    public void 进程名兜底命中()
    {
        // Windows Ink 桌面画板可能落在通用宿主类上 → 按进程名兜底
        Assert.True(FloatingBarCatalog.ShouldHide("ApplicationFrameWindow", "InkWorkspace"));
        Assert.True(FloatingBarCatalog.ShouldHide(null, "InkWorkspace.exe"));
        Assert.False(FloatingBarCatalog.ShouldHide("ApplicationFrameWindow", "chrome"));
    }

    [Fact]
    public void 额外类名可追加()
    {
        using var interceptor = new FloatingBarInterceptor();
        interceptor.ExtraClasses = ["MyCustomBar", "mycustombar"];
        Assert.Contains("mycustombar", interceptor.BlockedWindowClasses);
        Assert.True(FloatingBarCatalog.ShouldHide("MyCustomBar", null, interceptor.ExtraClasses));
        Assert.False(FloatingBarCatalog.ShouldHide("OtherBar", null, interceptor.ExtraClasses));
    }

    [Fact]
    public void 拦截清单每个类名非空且小写()
    {
        Assert.NotEmpty(FloatingBarCatalog.DefaultBlockedClasses);
        Assert.All(FloatingBarCatalog.DefaultBlockedClasses, className =>
        {
            Assert.False(string.IsNullOrWhiteSpace(className));
            Assert.Equal(className.ToLowerInvariant(), className);
        });
        Assert.All(FloatingBarCatalog.DefaultBlockedProcesses, processName =>
        {
            Assert.False(string.IsNullOrWhiteSpace(processName));
            Assert.Equal(processName.ToLowerInvariant(), processName);
            Assert.False(processName.EndsWith(".exe", StringComparison.Ordinal));
        });
    }

    [Fact]
    public void 类名判定同样忽略大小写与空白()
    {
        Assert.True(FloatingBarCatalog.IsBlockedClass("EASINOTEFLOATINGBAR"));
        Assert.True(FloatingBarCatalog.IsBlockedClass("easinotefloatingbar"));
        Assert.False(FloatingBarCatalog.IsBlockedClass("easinotefloatingbar2"));
        Assert.False(FloatingBarCatalog.IsBlockedClass(null));
        Assert.True(FloatingBarCatalog.IsBlockedClass("custom", ["Custom"]));
    }

    [Fact]
    public void 拦截器纯判定与目录一致()
    {
        Assert.True(FloatingBarInterceptor.ShouldHide("EasiNoteFloatingBar", null));
        Assert.False(FloatingBarInterceptor.ShouldHide("SomethingElse", null));
    }

    [Fact]
    public void 释放幂等()
    {
        var interceptor = new FloatingBarInterceptor();
        interceptor.Dispose();
        interceptor.Dispose();
    }
}
