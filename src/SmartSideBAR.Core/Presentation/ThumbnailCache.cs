// 缩略图缓存（方案 §5.4 / §14）。
// 位置：%LOCALAPPDATA%\SmartSideBAR\thumbs\{docHash}\ —— 只存本地，文档关闭即清理。
// 纯逻辑 + 纯托管文件 IO（不用 Win32），可直接单测。
using System.Security.Cryptography;
using System.Text;

namespace SmartSideBAR.Core.Presentation;

public sealed class ThumbnailCache
{
    public const string RootFolderName = "thumbs";

    public ThumbnailCache(string? rootDirectory = null)
    {
        RootDirectory = rootDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SmartSideBAR",
            RootFolderName);
    }

    public string RootDirectory { get; }

    /// <summary>文档键 → 安全的目录名（路径哈希，避免暴露文档路径）。</summary>
    public static string HashDocumentKey(string documentKey)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(documentKey ?? string.Empty));
        return Convert.ToHexString(bytes).ToLowerInvariant()[..24];
    }

    public string DirectoryFor(string documentKey)
        => Path.Combine(RootDirectory, HashDocumentKey(documentKey));

    public string FileFor(string documentKey, int index)
        => Path.Combine(DirectoryFor(documentKey), index.ToString("D4") + ".png");

    /// <summary>读缓存。命中返回 true。</summary>
    public bool TryRead(string documentKey, int index, out byte[] png)
    {
        png = [];
        if (index < 0) return false;
        try
        {
            var path = FileFor(documentKey, index);
            if (!File.Exists(path)) return false;
            png = File.ReadAllBytes(path);
            return png.Length > 0;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    /// <summary>写缓存。失败返回 false（缓存失败不影响放映主流程）。</summary>
    public bool Write(string documentKey, int index, byte[] png)
    {
        if (index < 0 || png is null || png.Length == 0) return false;
        try
        {
            var dir = DirectoryFor(documentKey);
            Directory.CreateDirectory(dir);
            var path = FileFor(documentKey, index);
            File.WriteAllBytes(path, png);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    /// <summary>文档关闭 → 清理该文档的全部缩略图。</summary>
    public bool Clear(string documentKey)
    {
        try
        {
            var dir = DirectoryFor(documentKey);
            if (!Directory.Exists(dir)) return false;
            Directory.Delete(dir, recursive: true);
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }
}
