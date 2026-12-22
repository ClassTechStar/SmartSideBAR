// 每页墨迹持久化（方案 §7.1–7.3）。纯逻辑 + 纯托管文件 IO。
//
// 键 = 演示文稿指纹（路径 + 大小 + 修改时间）的哈希 + 页号：
//   · 同一份 PPT 每次打开指纹稳定 → 翻页回来笔迹还在；
//   · 换了内容（大小/时间变了）→ 指纹变了 → 不会串到旧笔迹；
//   · 目录名是哈希，不泄露文档路径。
// 随 PPT 携带：写到「文档目录\SmartSideBAR Strokes\{指纹}\」，换电脑打开同一 PPT 自动命中；
// 文件指纹对不上时按「文件名 + 页数」兜底（教师改过文件名/重新保存过）。
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SmartSideBAR.Core.Ink;

/// <summary>一条可持久化的笔画（几何 + 样式 + 压感）。</summary>
public sealed record InkStrokeRecord(
    string Kind,
    string ColorHex,
    double Width,
    List<double> Xs,
    List<double> Ys,
    List<double>? Pressures = null,
    List<List<double>>? SubPaths = null);

/// <summary>一页的墨迹文档。</summary>
public sealed record InkLayerDocument(int Version, int SlideIndex, List<InkStrokeRecord> Strokes);

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(InkLayerDocument))]
[JsonSerializable(typeof(InkStrokeRecord))]
internal sealed partial class InkJsonContext : JsonSerializerContext;

public sealed class InkLayerStore
{
    /// <summary>随 PPT 携带时的目录名（放在文档所在目录）。</summary>
    public const string PortableFolderName = "SmartSideBAR Strokes";

    private const int FormatVersion = 1;

    public InkLayerStore(string? rootDirectory = null)
    {
        RootDirectory = rootDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SmartSideBAR",
            "ink");
    }

    public string RootDirectory { get; }

    /// <summary>演示文稿指纹：路径 + 大小 + 修改时间 → 24 位十六进制哈希。</summary>
    public static string ComputeKey(string documentPath, long sizeBytes, DateTime lastWriteUtc)
    {
        var raw = $"{documentPath}|{sizeBytes}|{lastWriteUtc.Ticks}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)))
            .ToLowerInvariant()[..24];
    }

    /// <summary>兜底指纹：文件名 + 页数（文件指纹对不上时用）。</summary>
    public static string ComputeFallbackKey(string documentName, int slideCount)
    {
        var raw = $"fallback|{documentName}|{slideCount}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)))
            .ToLowerInvariant()[..24];
    }

    public string LayerDirectory(string key) => Path.Combine(RootDirectory, key);

    public string LayerPath(string key, int slideIndex)
        => Path.Combine(LayerDirectory(key), $"slide-{Math.Max(0, slideIndex):D4}.json");

    /// <summary>保存一页墨迹。失败返回 false（不影响放映主流程）。</summary>
    public bool Save(string key, int slideIndex, IReadOnlyList<InkStrokeRecord> strokes)
    {
        if (string.IsNullOrWhiteSpace(key) || slideIndex < 0) return false;
        try
        {
            var dir = LayerDirectory(key);
            Directory.CreateDirectory(dir);
            var doc = new InkLayerDocument(FormatVersion, slideIndex, [.. strokes]);
            var json = JsonSerializer.Serialize(doc, InkJsonContext.Default.InkLayerDocument);
            var path = LayerPath(key, slideIndex);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, path, overwrite: true);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    /// <summary>读一页墨迹；没有则返回空列表。</summary>
    public IReadOnlyList<InkStrokeRecord> Load(string key, int slideIndex)
    {
        try
        {
            var path = LayerPath(key, slideIndex);
            if (!File.Exists(path)) return [];
            var json = File.ReadAllText(path);
            var doc = JsonSerializer.Deserialize(json, InkJsonContext.Default.InkLayerDocument);
            return doc?.Strokes ?? [];
        }
        catch (JsonException) { return []; }
        catch (IOException) { return []; }
        catch (UnauthorizedAccessException) { return []; }
    }

    public bool HasInk(string key, int slideIndex)
    {
        try { return File.Exists(LayerPath(key, slideIndex)); }
        catch (ArgumentException) { return false; }
    }

    /// <summary>该演示中已有墨迹的页号（升序）。</summary>
    public IReadOnlyList<int> SlidesWithInk(string key)
    {
        try
        {
            var dir = LayerDirectory(key);
            if (!Directory.Exists(dir)) return [];
            return Directory.EnumerateFiles(dir, "slide-*.json")
                .Select(Path.GetFileNameWithoutExtension)
                .Select(n => int.TryParse(n?.Replace("slide-", ""), out var v) ? v : -1)
                .Where(v => v >= 0)
                .OrderBy(v => v)
                .ToArray();
        }
        catch (IOException) { return []; }
        catch (UnauthorizedAccessException) { return []; }
    }

    public bool Clear(string key, int slideIndex)
    {
        try
        {
            var path = LayerPath(key, slideIndex);
            if (!File.Exists(path)) return false;
            File.Delete(path);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    public bool ClearAll(string key)
    {
        try
        {
            var dir = LayerDirectory(key);
            if (!Directory.Exists(dir)) return false;
            Directory.Delete(dir, recursive: true);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    /// <summary>
    /// 自动清理（方案 §7.3）：保留最近 keepPresentations 个演示、且不超过 keepDays 天。
    /// 返回被删除的演示数。
    /// </summary>
    public int Cleanup(int keepPresentations, int keepDays, DateTime nowUtc)
    {
        try
        {
            if (!Directory.Exists(RootDirectory)) return 0;
            var dirs = Directory.EnumerateDirectories(RootDirectory)
                .Select(d => new DirectoryInfo(d))
                .OrderByDescending(d => d.LastWriteTimeUtc)
                .ToArray();
            var removed = 0;
            var cutoff = nowUtc.AddDays(-Math.Max(1, keepDays));
            for (var i = 0; i < dirs.Length; i++)
            {
                var tooOld = dirs[i].LastWriteTimeUtc < cutoff;
                var tooMany = i >= Math.Max(1, keepPresentations);
                if (!tooOld && !tooMany) continue;
                try { dirs[i].Delete(recursive: true); removed++; }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return removed;
        }
        catch (IOException) { return 0; }
        catch (UnauthorizedAccessException) { return 0; }
    }

    /// <summary>随 PPT 携带：把一页墨迹写到文档所在目录。</summary>
    public bool ExportToDocumentFolder(
        string key, string documentPath, int slideIndex, IReadOnlyList<InkStrokeRecord> strokes)
    {
        if (string.IsNullOrWhiteSpace(documentPath)) return false;
        try
        {
            var docDir = Path.GetDirectoryName(documentPath);
            if (string.IsNullOrWhiteSpace(docDir)) return false;
            var dir = Path.Combine(docDir, PortableFolderName, key);
            Directory.CreateDirectory(dir);
            var doc = new InkLayerDocument(FormatVersion, slideIndex, [.. strokes]);
            var json = JsonSerializer.Serialize(doc, InkJsonContext.Default.InkLayerDocument);
            var path = Path.Combine(dir, $"slide-{Math.Max(0, slideIndex):D4}.json");
            File.WriteAllText(path, json);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        catch (ArgumentException) { return false; }
    }

    /// <summary>
    /// 读随 PPT 携带的墨迹：先按文件名 + 页数兜底指纹找，找不到再按主指纹找。
    /// </summary>
    public IReadOnlyList<InkStrokeRecord> LoadPortable(
        string documentPath, int slideIndex, out string resolvedKey)
    {
        resolvedKey = string.Empty;
        try
        {
            var docDir = Path.GetDirectoryName(documentPath);
            if (string.IsNullOrWhiteSpace(docDir)) return [];
            var root = Path.Combine(docDir, PortableFolderName);
            if (!Directory.Exists(root)) return [];

            var fallback = ComputeFallbackKey(Path.GetFileName(documentPath), slideIndex + 1);
            foreach (var candidate in Directory.EnumerateDirectories(root))
            {
                var name = Path.GetFileName(candidate);
                var path = Path.Combine(candidate, $"slide-{Math.Max(0, slideIndex):D4}.json");
                if (!File.Exists(path)) continue;
                if (name != fallback && name.Length != 24) continue;
                var json = File.ReadAllText(path);
                var doc = JsonSerializer.Deserialize(json, InkJsonContext.Default.InkLayerDocument);
                if (doc is null) continue;
                resolvedKey = name;
                return doc.Strokes;
            }
            return [];
        }
        catch (IOException) { return []; }
        catch (UnauthorizedAccessException) { return []; }
        catch (JsonException) { return []; }
        catch (ArgumentException) { return []; }
    }
}
