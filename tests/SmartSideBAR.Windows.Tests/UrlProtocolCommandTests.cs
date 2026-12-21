// smartsidebar:// 协议命令构造测试（方案 §12.5）。
// 只测纯逻辑部分；真实注册表写入由人工验证。
using SmartSideBAR.Windows.Shell;

namespace SmartSideBAR.Windows.Tests;

public sealed class UrlProtocolCommandTests
{
    private const string Exe = @"C:\Program Files\SmartSideBAR\SmartSideBAR.exe";

    [Fact]
    public void 命令带引号与占位符()
    {
        var command = UrlProtocolCommand.Build(Exe);
        Assert.Equal(Char(34) + Exe + Char(34) + " " + Char(34) + "%1" + Char(34), command);
    }

    [Fact]
    public void 未注册需要重写()
    {
        Assert.True(UrlProtocolCommand.NeedsRewrite(null, Exe));
        Assert.True(UrlProtocolCommand.NeedsRewrite("   ", Exe));
        Assert.True(UrlProtocolCommand.NeedsRewrite(Char(34) + @"C:\old.exe" + Char(34) + " " + Char(34) + "%1" + Char(34), Exe));
    }

    [Fact]
    public void 命令未变不重写()
    {
        var command = UrlProtocolCommand.Build(Exe);
        Assert.False(UrlProtocolCommand.NeedsRewrite(command, Exe));
        Assert.False(UrlProtocolCommand.NeedsRewrite("  " + command + "  ", Exe));
    }

    private static string Char(int code) => ((char)code).ToString();
}
