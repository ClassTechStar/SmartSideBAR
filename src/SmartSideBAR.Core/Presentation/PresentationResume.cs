// 续上次页（方案 §7.4 / ICC IsNotifyPreviousPage）：记住每个演示文稿的上次页号。
// 纯逻辑 + 极简本地存储（一个 JSON 文件）。
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SmartSideBAR.Core.Presentation;

public sealed record PresentationResumeEntry(string DocumentKey, int SlideIndex, DateTime UpdatedUtc);

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(List<PresentationResumeEntry>))]
internal sealed partial class PresentationResumeContext : JsonSerializerContext;

public sealed class PresentationResumeStore
{
    public const int DefaultMaxEntries = 40;

    private readonly string _path;
    private readonly int _maxEntries;

    public PresentationResumeStore(string? path = null, int maxEntries = DefaultMaxEntries)
    {
        _path = path ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SmartSideBAR",
            "presentation-resume.json");
        _maxEntries = Math.Max(1, maxEntries);
    }

    /// <summary>记录某演示文稿的上次页号（0 基）。</summary>
    public void Record(string documentKey, int slideIndex, DateTime nowUtc)
    {
        if (string.IsNullOrWhiteSpace(documentKey)) return;
        var entries = Load().ToList();
        entries.RemoveAll(e => string.Equals(e.DocumentKey, documentKey, StringComparison.OrdinalIgnoreCase));
        entries.Insert(0, new PresentationResumeEntry(documentKey, Math.Max(0, slideIndex), nowUtc));
        if (entries.Count > _maxEntries) entries = entries.Take(_maxEntries).ToList();
        Save(entries);
    }

    /// <summary>取上次页号；没有记录返回 null。</summary>
    public int? LastSlide(string documentKey)
    {
        var entry = Load().FirstOrDefault(e =>
            string.Equals(e.DocumentKey, documentKey, StringComparison.OrdinalIgnoreCase));
        return entry?.SlideIndex;
    }

    private List<PresentationResumeEntry> Load()
    {
        try
        {
            if (!File.Exists(_path)) return [];
            var json = File.ReadAllText(_path);
            return JsonSerializer.Deserialize(json, PresentationResumeContext.Default.ListPresentationResumeEntry)
                ?? [];
        }
        catch (JsonException) { return []; }
        catch (IOException) { return []; }
        catch (UnauthorizedAccessException) { return []; }
    }

    private void Save(List<PresentationResumeEntry> entries)
    {
        try
        {
            var dir = Path.GetDirectoryName(_path);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
            var json = JsonSerializer.Serialize(entries, PresentationResumeContext.Default.ListPresentationResumeEntry);
            File.WriteAllText(_path, json);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
