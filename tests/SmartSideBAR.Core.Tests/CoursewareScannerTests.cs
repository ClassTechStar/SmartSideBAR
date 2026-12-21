// 课件扫描器（S4）测试：扩展名过滤、按修改时间倒序、上限、缺目录安全。
using SmartSideBAR.Core.Teaching;

namespace SmartSideBAR.Core.Tests;

public sealed class CoursewareScannerTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ssb-cw-" + Guid.NewGuid().ToString("N")[..8]);

    public CoursewareScannerTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch { /* 清理失败忽略 */ }
    }

    private void Touch(string name, DateTime modified)
    {
        var p = Path.Combine(_dir, name);
        File.WriteAllText(p, "x");
        File.SetLastWriteTime(p, modified);
    }

    [Fact]
    public void 只收录课件扩展名()
    {
        Touch("lesson.pptx", DateTime.Today);
        Touch("handout.pdf", DateTime.Today);
        Touch("notes.txt", DateTime.Today);
        Touch("setup.exe", DateTime.Today);
        Touch("photo.png", DateTime.Today);

        var files = CoursewareScanner.Scan(_dir);
        Assert.Equal(2, files.Count);
        Assert.Contains(files, f => f.Name == "lesson.pptx");
        Assert.Contains(files, f => f.Name == "handout.pdf");
    }

    [Fact]
    public void 按修改时间倒序()
    {
        var now = DateTime.Today;
        Touch("old.pdf", now.AddDays(-3));
        Touch("new.pptx", now);
        Touch("mid.docx", now.AddDays(-1));

        var files = CoursewareScanner.Scan(_dir);
        Assert.Equal(new[] { "new.pptx", "mid.docx", "old.pdf" }, files.Select(f => f.Name));
    }

    [Fact]
    public void 超过上限时只返回最近N个()
    {
        for (var i = 0; i < 6; i++) Touch($"f{i}.pptx", DateTime.Today.AddMinutes(i));
        var files = CoursewareScanner.Scan(_dir, maxCount: 3);
        Assert.Equal(3, files.Count);
        Assert.Equal("f5.pptx", files[0].Name);
    }

    [Fact]
    public void 目录不存在或为空时返回空()
    {
        Assert.Empty(CoursewareScanner.Scan(null));
        Assert.Empty(CoursewareScanner.Scan(""));
        Assert.Empty(CoursewareScanner.Scan(Path.Combine(_dir, "missing")));
        Assert.Empty(CoursewareScanner.Scan(_dir, maxCount: 0));
    }

    [Fact]
    public void 记录文件大小与路径()
    {
        Touch("a.pdf", DateTime.Today);
        var f = Assert.Single(CoursewareScanner.Scan(_dir));
        Assert.True(f.Size > 0);
        Assert.Equal(Path.Combine(_dir, "a.pdf"), f.Path);
    }
}
