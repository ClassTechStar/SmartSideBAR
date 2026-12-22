// 每页墨迹持久化测试（方案 §7.1–7.3）：指纹稳定、换页存取、随文档携带、兜底指纹、自动清理。
// 全部落在自建临时目录，不碰真实 APPDATA。
using SmartSideBAR.Core.Ink;

namespace SmartSideBAR.Core.Tests;

public sealed class InkLayerStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), "ssb-ink-" + Guid.NewGuid().ToString("N")[..8]);

    public InkLayerStoreTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true); } catch { }
    }

    private InkLayerStore Store() => new(Path.Combine(_dir, "ink"));

    private static List<InkStrokeRecord> OneStroke(double x = 1, double y = 2) =>
    [
        new InkStrokeRecord("pen", "#E53935", 4, [x], [y], [0.5]),
    ];

    [Fact]
    public void 指纹对同一文件稳定()
    {
        var t = new DateTime(2026, 12, 22, 9, 0, 0, DateTimeKind.Utc);
        var a = InkLayerStore.ComputeKey(@"C:\课件\第一课.pptx", 12345, t);
        var b = InkLayerStore.ComputeKey(@"C:\课件\第一课.pptx", 12345, t);
        Assert.Equal(a, b);
        Assert.Equal(24, a.Length);
    }

    [Fact]
    public void 内容变了指纹就变()
    {
        var t = new DateTime(2026, 12, 22, 9, 0, 0, DateTimeKind.Utc);
        var a = InkLayerStore.ComputeKey(@"C:\课件\第一课.pptx", 12345, t);
        var b = InkLayerStore.ComputeKey(@"C:\课件\第一课.pptx", 99999, t);
        var c = InkLayerStore.ComputeKey(@"C:\课件\第一课.pptx", 12345, t.AddMinutes(1));
        Assert.NotEqual(a, b);
        Assert.NotEqual(a, c);
    }

    [Fact]
    public void 指纹不含文档路径()
    {
        var key = InkLayerStore.ComputeKey(@"C:\机密\第一课.pptx", 1, DateTime.UtcNow);
        Assert.DoesNotContain("机密", key, StringComparison.Ordinal);
        Assert.DoesNotContain("pptx", key, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void 存了能读回来()
    {
        var store = Store();
        var key = "k1";
        Assert.False(store.HasInk(key, 3));
        Assert.True(store.Save(key, 3, OneStroke(10, 20)));
        Assert.True(store.HasInk(key, 3));

        var loaded = store.Load(key, 3);
        Assert.Single(loaded);
        Assert.Equal(10, loaded[0].Xs[0], 6);
        Assert.Equal(20, loaded[0].Ys[0], 6);
        Assert.Equal("pen", loaded[0].Kind);
    }

    [Fact]
    public void 不同页互不干扰()
    {
        var store = Store();
        store.Save("k1", 1, OneStroke(1, 1));
        store.Save("k1", 2, OneStroke(2, 2));

        Assert.Single(store.Load("k1", 1));
        Assert.Single(store.Load("k1", 2));
        Assert.Equal(2, store.SlidesWithInk("k1").Count);
        Assert.Equal([1, 2], store.SlidesWithInk("k1"));
    }

    [Fact]
    public void 读不存在的页返回空()
    {
        var store = Store();
        Assert.Empty(store.Load("nope", 9));
    }

    [Fact]
    public void 清理单页与整份()
    {
        var store = Store();
        store.Save("k1", 1, OneStroke());
        store.Save("k1", 2, OneStroke());
        Assert.True(store.Clear("k1", 1));
        Assert.False(store.HasInk("k1", 1));
        Assert.True(store.HasInk("k1", 2));
        Assert.True(store.ClearAll("k1"));
        Assert.Empty(store.SlidesWithInk("k1"));
    }

    [Fact]
    public void 自动清理保留最近的演示()
    {
        var store = Store();
        for (var i = 0; i < 5; i++)
        {
            store.Save($"k{i}", 0, OneStroke());
            Directory.SetLastWriteTimeUtc(store.LayerDirectory($"k{i}"), DateTime.UtcNow.AddMinutes(-i));
        }

        var removed = store.Cleanup(keepPresentations: 2, keepDays: 180, nowUtc: DateTime.UtcNow);
        Assert.Equal(3, removed);
        Assert.True(store.HasInk("k0", 0));
        Assert.False(store.HasInk("k4", 0));
    }

    [Fact]
    public void 自动清理按天数淘汰()
    {
        var store = Store();
        store.Save("old", 0, OneStroke());
        Directory.SetLastWriteTimeUtc(store.LayerDirectory("old"), DateTime.UtcNow.AddDays(-400));

        var removed = store.Cleanup(keepPresentations: 30, keepDays: 180, nowUtc: DateTime.UtcNow);
        Assert.Equal(1, removed);
        Assert.False(store.HasInk("old", 0));
    }

    [Fact]
    public void 随文档携带能写能读()
    {
        var store = Store();
        var docPath = Path.Combine(_dir, "第一课.pptx");
        File.WriteAllText(docPath, "fake-pptx");

        var key = InkLayerStore.ComputeFallbackKey(Path.GetFileName(docPath), 5);
        Assert.True(store.ExportToDocumentFolder(key, docPath, 2, OneStroke(7, 9)));

        var loaded = store.LoadPortable(docPath, 2, out var resolved);
        Assert.Single(loaded);
        Assert.Equal(7, loaded[0].Xs[0], 6);
        Assert.Equal(key, resolved);
    }

    [Fact]
    public void 文档目录没有笔迹时返回空()
    {
        var store = Store();
        var docPath = Path.Combine(_dir, "没有墨迹.pptx");
        File.WriteAllText(docPath, "x");
        var loaded = store.LoadPortable(docPath, 0, out var resolved);
        Assert.Empty(loaded);
        Assert.Equal(string.Empty, resolved);
    }
}
