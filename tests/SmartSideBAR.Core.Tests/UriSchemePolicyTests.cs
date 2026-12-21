// URI 方案白名单（G3）测试：默认方案、策略覆盖、危险方案拒绝、三段式提示。
using SmartSideBAR.Core.Actions;

namespace SmartSideBAR.Core.Tests;

public class UriSchemePolicyTests
{
    [Theory]
    [InlineData("https://example.com")]
    [InlineData("http://example.com")]
    [InlineData("icc://randone")]
    [InlineData("ms-screenclip:")]
    [InlineData("classisland://run")]
    public void 默认白名单放行(string url)
    {
        Assert.True(UriSchemePolicy.IsAllowed(url));
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///C:/Windows/System32/calc.exe")]
    [InlineData("data:text/html,<script>")]
    [InlineData("vbscript:msgbox(1)")]
    public void 危险方案被拒(string url)
    {
        var r = UriSchemePolicy.Validate(url);
        Assert.False(r.Ok);
        Assert.Equal("uri.scheme", r.Code);
        Assert.False(string.IsNullOrWhiteSpace(r.Message));
        Assert.False(string.IsNullOrWhiteSpace(r.Hint));
    }

    [Fact]
    public void 策略可增删方案()
    {
        // 增：自定义方案
        Assert.True(UriSchemePolicy.IsAllowed("myapp://open", ["myapp", "https"]));
        // 删：策略列表不含 http 时被拒
        Assert.False(UriSchemePolicy.IsAllowed("http://example.com", ["https"]));
    }

    [Fact]
    public void 空策略回落默认()
    {
        Assert.True(UriSchemePolicy.IsAllowed("https://example.com", []));
        Assert.True(UriSchemePolicy.IsAllowed("icc://timer", []));
        Assert.False(UriSchemePolicy.IsAllowed("ftp://example.com", []));
    }

    [Fact]
    public void 非法或空地址给出明确错误码()
    {
        Assert.Equal("uri.empty", UriSchemePolicy.Validate("").Code);
        Assert.Equal("uri.invalid", UriSchemePolicy.Validate("not a url").Code);
        Assert.False(UriSchemePolicy.Validate("//relative/path").Ok); // UNC 式路径被拒（方案不在白名单）
    }

    [Fact]
    public void 允许列表大小写不敏感且去重()
    {
        var eff = UriSchemePolicy.Effective([" HTTPS ", "https", "Icc", ""]);
        Assert.Equal(new[] { "https", "icc" }, eff);
    }
}
