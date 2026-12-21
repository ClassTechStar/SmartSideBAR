// 课件扫描器（S4）：列出文件夹里最近的课件文件（按修改时间倒序）。
// 纯逻辑：目录/文件由调用方提供路径；扫描失败不抛（返回空），避免面板刷新崩溃。
namespace SmartSideBAR.Core.Teaching;

public sealed record CoursewareFile(string Name, string Path, DateTime Modified, long Size);

public static class CoursewareScanner
{
    /// <summary>课件扩展名白名单（PPT / 文档 / PDF）。</summary>
    public static readonly IReadOnlyList<string> Extensions =
        [".pptx", ".ppt", ".pdf", ".docx", ".doc", ".xlsx", ".xls"];

    public const int DefaultMaxCount = 12;

    /// <summary>扫描目录中的课件，按最后修改时间倒序返回前 maxCount 个。</summary>
    public static IReadOnlyList<CoursewareFile> Scan(string? directory, int maxCount = DefaultMaxCount)
    {
        if (string.IsNullOrWhiteSpace(directory) || maxCount <= 0) return [];
        try
        {
            if (!Directory.Exists(directory)) return [];
            var files = new List<CoursewareFile>();
            foreach (var path in Directory.EnumerateFiles(directory))
            {
                var name = Path.GetFileName(path);
                if (string.IsNullOrEmpty(name)) continue;
                if (!Extensions.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase)) continue;
                try
                {
                    var info = new FileInfo(path);
                    files.Add(new CoursewareFile(name, path, info.LastWriteTime, info.Length));
                }
                catch
                {
                    // 单个文件权限/占用异常跳过
                }
            }
            return files
                .OrderByDescending(f => f.Modified)
                .ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                .Take(maxCount)
                .ToArray();
        }
        catch
        {
            return [];
        }
    }

    /// <summary>默认课件目录：桌面（用户最常放课件的位置）。</summary>
    public static string DefaultDirectory()
    {
        try { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); }
        catch { return string.Empty; }
    }
}
