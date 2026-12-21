// 课堂设置锁的本地持久化（方案 §8 / §14）。
// 文件落在 %APPDATA%\SmartSideBAR\settings-lock.json, 只存盐 + 哈希, 绝不存明文 PIN;
// 也不写进主配置 config.json（那个文件可导出/导入）。
using System.Text;
using System.Text.Json;

namespace SmartSideBAR.Core.Security;

/// <summary>
/// 课堂设置锁的本地存储。构造函数可注入路径, 便于测试用临时目录（禁止指向真实 APPDATA）。
/// </summary>
public sealed class PinStore
{
    /// <summary>文件名 (位于 %APPDATA%\SmartSideBAR 下)。</summary>
    public const string FileName = "settings-lock.json";

    private const int FileVersion = 1;

    private readonly int _iterations;

    /// <summary>构造存储。<paramref name="path"/> 为 null 时用默认 APPDATA 路径。</summary>
    public PinStore(string? path = null, int iterations = PinCredential.DefaultIterations)
    {
        FilePath = string.IsNullOrWhiteSpace(path) ? DefaultPath() : path!;
        _iterations = iterations;
    }

    /// <summary>锁文件完整路径。</summary>
    public string FilePath { get; }

    /// <summary>默认路径: %APPDATA%\SmartSideBAR\settings-lock.json。</summary>
    public static string DefaultPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SmartSideBAR", FileName);

    /// <summary>是否已设置 PIN（文件存在且可解析）。文件损坏按未配置处理。</summary>
    public bool IsConfigured => TryRead(out var cred) && cred is not null;

    /// <summary>校验 PIN。未设置 / 文件损坏 / PIN 错误都返回 false 并给出中文原因。</summary>
    public bool TryVerify(string pin, out string? error)
    {
        error = null;

        if (!PinCredential.IsValidPinFormat(pin))
        {
            error = "PIN 格式非法（需 4~8 位数字）";
            return false;
        }

        if (!TryRead(out var cred) || cred is null)
        {
            error = "尚未设置课堂设置锁";
            return false;
        }

        if (!PinCredential.Verify(pin, cred.Value.Salt, cred.Value.Hash, _iterations))
        {
            error = "PIN 错误";
            return false;
        }

        return true;
    }

    /// <summary>设置（覆盖）PIN。只落盐 + 哈希, 落盘走临时文件 + 原子替换。</summary>
    public bool TrySetPin(string pin, out string? error)
    {
        error = null;

        if (!PinCredential.IsValidPinFormat(pin))
        {
            error = "PIN 格式非法（需 4~8 位数字）";
            return false;
        }

        var (salt, hash) = PinCredential.Create(pin, _iterations);
        var tmp = FilePath + ".tmp";

        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            File.WriteAllText(tmp, BuildJson(salt, hash), new UTF8Encoding(false));
            File.Move(tmp, FilePath, overwrite: true);
            return true;
        }
        catch (Exception)
        {
            TryDelete(tmp);
            error = "写入课堂设置锁失败";
            return false;
        }
    }

    /// <summary>清除已设置的 PIN。文件本来就不存在也算成功。</summary>
    public bool Clear()
    {
        try
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
            TryDelete(FilePath + ".tmp");
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>读锁文件; 文件缺失 / 损坏 / 读失败一律按"未配置"处理, 不抛异常。</summary>
    private bool TryRead(out (string Salt, string Hash)? credential)
    {
        credential = null;
        try
        {
            if (!File.Exists(FilePath)) return false;

            using var doc = JsonDocument.Parse(File.ReadAllText(FilePath));
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return false;
            if (!doc.RootElement.TryGetProperty("salt", out var saltEl) || saltEl.ValueKind != JsonValueKind.String) return false;
            if (!doc.RootElement.TryGetProperty("hash", out var hashEl) || hashEl.ValueKind != JsonValueKind.String) return false;

            credential = (saltEl.GetString()!, hashEl.GetString()!);
            return true;
        }
        catch (Exception)
        {
            credential = null;
            return false;
        }
    }

    /// <summary>手写 JSON, 不走反射序列化（也避免把任何敏感字段写进去）。</summary>
    private static string BuildJson(string salt, string hash)
    {
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteNumber("version", FileVersion);
            writer.WriteString("salt", salt);
            writer.WriteString("hash", hash);
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception)
        {
            // 临时文件清理尽力而为
        }
    }
}
