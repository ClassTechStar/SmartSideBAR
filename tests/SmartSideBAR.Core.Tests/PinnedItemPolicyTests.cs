// 固定本地程序/文件夹/媒体（方案 §7 / §14）测试：扩展名黑名单、路径白名单、快捷方式解析。
// 路径白名单用自建临时目录当作用户目录根, 不依赖真实用户目录。
using SmartSideBAR.Core.Actions;

namespace SmartSideBAR.Core.Tests;

public sealed class PinnedItemPolicyTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ssb-pinned-tests-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly string _pdRoot = Path.Combine(Path.GetTempPath(), "ssb-pinned-pd-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly string _exe;
    private readonly string _folder;
    private readonly string _bat;

    public PinnedItemPolicyTests()
    {
        Directory.CreateDirectory(_root);
        Directory.CreateDirectory(_pdRoot);

        _exe = Path.Combine(_root, "app.exe");
        _folder = Path.Combine(_root, "assets");
        _bat = Path.Combine(_root, "run.bat");
        File.WriteAllText(_exe, "MZ");
        Directory.CreateDirectory(_folder);
        File.WriteAllText(_bat, "@echo off");
    }

    private static PinnedItemDefinition Item(string path, PinnedItemKind kind = PinnedItemKind.Program)
        => new("p1", "测试项", path, kind);

    private PinnedValidation Validate(
        PinnedItemDefinition item,
        string? resolved = null,
        bool requireExists = true,
        string? programDataRoot = null)
        => PinnedItemPolicy.Validate(item, resolved, _root, programDataRoot, requireExists);

    [Fact]
    public void 正常exe通过()
    {
        var v = Validate(Item(_exe));
        Assert.True(v.Ok);
        Assert.Null(v.Reason);
        Assert.Equal(Path.GetFullPath(_exe), v.NormalizedPath);
    }

    [Theory]
    [InlineData("a.bat")]
    [InlineData("a.ps1")]
    [InlineData("a.psm1")]
    [InlineData("a.vbs")]
    [InlineData("a.vbe")]
    [InlineData("a.scr")]
    [InlineData("a.cmd")]
    [InlineData("a.js")]
    [InlineData("a.jse")]
    [InlineData("a.wsf")]
    [InlineData("a.hta")]
    [InlineData("a.com")]
    public void 脚本类扩展名被拒(string fileName)
    {
        var path = Path.Combine(_root, fileName);
        File.WriteAllText(path, "x");

        var v = Validate(Item(path));
        Assert.False(v.Ok);
        Assert.Contains("脚本类扩展名已禁止", v.Reason);
    }

    [Fact]
    public void 扩展名比较忽略大小写()
    {
        var path = Path.Combine(_root, "A.BAT");
        File.WriteAllText(path, "x");

        Assert.True(PinnedItemPolicy.IsDeniedExtension(path));
        Assert.False(Validate(Item(path)).Ok);
    }

    [Fact]
    public void 相对路径被拒()
    {
        var v = Validate(Item(Path.Combine("sub", "app.exe")));
        Assert.False(v.Ok);
        Assert.Contains("绝对路径", v.Reason);
    }

    [Fact]
    public void Unc路径被拒()
    {
        var v = Validate(Item(@"\servershareapp.exe"));
        Assert.False(v.Ok);
    }

    [Fact]
    public void 目录穿越逃逸被拒()
    {
        var v = Validate(Item(Path.Combine(_root, "..", "outside.exe")));
        Assert.False(v.Ok);
        Assert.Contains("越界", v.Reason);
    }

    [Fact]
    public void 快捷方式目标未解析被拒()
    {
        var v = Validate(Item(Path.Combine(_root, "app.lnk")));
        Assert.False(v.Ok);
        Assert.Contains("未解析", v.Reason);
    }

    [Fact]
    public void 快捷方式目标是脚本被拒()
    {
        var v = Validate(Item(Path.Combine(_root, "app.lnk")), _bat);
        Assert.False(v.Ok);
        Assert.Contains("脚本类扩展名已禁止", v.Reason);
    }

    [Fact]
    public void 快捷方式目标正常则通过()
    {
        var v = Validate(Item(Path.Combine(_root, "app.lnk")), _exe);
        Assert.True(v.Ok);
        Assert.Equal(Path.GetFullPath(_exe), v.NormalizedPath);
    }

    [Fact]
    public void 不检查存在性时缺失文件也通过()
    {
        var missing = Path.Combine(_root, "missing.exe");
        Assert.False(Validate(Item(missing)).Ok);
        Assert.True(Validate(Item(missing), requireExists: false).Ok);
    }

    [Fact]
    public void 文件夹类型必须是目录()
    {
        Assert.True(Validate(Item(_folder, PinnedItemKind.Folder)).Ok);
        Assert.False(Validate(Item(_exe, PinnedItemKind.Folder)).Ok);
    }

    [Fact]
    public void 程序类型必须是文件()
    {
        Assert.True(Validate(Item(_exe, PinnedItemKind.Program)).Ok);
        Assert.False(Validate(Item(_folder, PinnedItemKind.Program)).Ok);
    }

    [Fact]
    public void 媒体类型走文件校验()
    {
        var media = Path.Combine(_root, "clip.mp4");
        File.WriteAllText(media, "0");

        Assert.True(Validate(Item(media, PinnedItemKind.Media)).Ok);
        Assert.False(Validate(Item(_folder, PinnedItemKind.Media)).Ok);
    }

    [Fact]
    public void ProgramData下的路径可固定()
    {
        var exe = Path.Combine(_pdRoot, "tool.exe");
        File.WriteAllText(exe, "MZ");

        // 不在用户目录内, 但在 ProgramData 内 → 通过
        var v = PinnedItemPolicy.Validate(Item(exe), null, _root, _pdRoot);
        Assert.True(v.Ok);
    }

    [Fact]
    public void 扩展名判定可独立复用()
    {
        Assert.True(PinnedItemPolicy.IsDeniedExtension("x.bat"));
        Assert.True(PinnedItemPolicy.IsDeniedExtension("X.COM"));
        Assert.False(PinnedItemPolicy.IsDeniedExtension("x.exe"));
        Assert.False(PinnedItemPolicy.IsDeniedExtension(null));
        Assert.False(PinnedItemPolicy.IsDeniedExtension("noext"));
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* 临时目录清理尽力而为 */ }
        try { Directory.Delete(_pdRoot, recursive: true); } catch { /* 临时目录清理尽力而为 */ }
    }
}
