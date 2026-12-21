// 课堂设置锁凭据（方案 §8 / §14）：PBKDF2-HMAC-SHA256 加盐哈希。
// 只保存盐 + 哈希, 绝不落明文 PIN; 哈希串自带迭代次数, 以后调参数不会让旧哈希失效。
using System.Globalization;
using System.Security.Cryptography;

namespace SmartSideBAR.Core.Security;

/// <summary>
/// PIN 凭据工具 (纯逻辑, 无 UI / 无平台依赖)。
/// <para>
/// 哈希串格式（自描述, 可整体落盘）: <c>pbkdf2-sha256$&lt;iterations&gt;$&lt;saltBase64&gt;$&lt;hashBase64&gt;</c>
/// </para>
/// <list type="bullet">
///   <item><c>pbkdf2-sha256</c>: 算法标识, 固定前缀。</item>
///   <item><c>&lt;iterations&gt;</c>: 十进制迭代次数; 解析时以串内为准, 调参数不会让旧哈希失效。</item>
///   <item><c>&lt;saltBase64&gt;</c>: 16 字节随机盐的 Base64。</item>
///   <item><c>&lt;hashBase64&gt;</c>: 32 字节派生密钥的 Base64。</item>
/// </list>
/// </summary>
public static class PinCredential
{
    /// <summary>默认迭代次数 (100000)。</summary>
    public const int DefaultIterations = 100_000;

    /// <summary>PIN 最少位数。</summary>
    public const int MinPinLength = 4;

    /// <summary>PIN 最多位数。</summary>
    public const int MaxPinLength = 8;

    /// <summary>盐长度 (字节)。</summary>
    public const int SaltSizeBytes = 16;

    /// <summary>派生密钥长度 (字节)。</summary>
    public const int HashSizeBytes = 32;

    /// <summary>迭代次数下限 (再低挡不住离线穷举)。</summary>
    private const int MinIterations = 1_000;

    /// <summary>迭代次数上限 (再高解锁延迟不可接受)。</summary>
    private const int MaxIterations = 10_000_000;

    private const string Algorithm = "pbkdf2-sha256";
    private const string AlgorithmPrefix = Algorithm + "$";

    /// <summary>PIN 是否为 4~8 位纯 ASCII 数字。</summary>
    public static bool IsValidPinFormat(string? pin)
    {
        if (string.IsNullOrEmpty(pin)) return false;
        if (pin.Length < MinPinLength || pin.Length > MaxPinLength) return false;
        foreach (var c in pin)
        {
            if (c is < '0' or > '9') return false;
        }
        return true;
    }

    /// <summary>
    /// 生成随机盐 + 派生哈希。
    /// 返回的 <c>Hash</c> 是自描述串（含盐与迭代次数）, 可整体落盘;
    /// 返回的 <c>Salt</c> 是同一份盐的 Base64, 仅供需要分开存储的调用方使用。
    /// </summary>
    public static (string Salt, string Hash) Create(string pin, int iterations = DefaultIterations)
    {
        if (string.IsNullOrEmpty(pin)) throw new ArgumentException("PIN 不能为空", nameof(pin));

        var iter = NormalizeIterations(iterations);
        var salt = RandomNumberGenerator.GetBytes(SaltSizeBytes);
        var hash = Derive(pin, salt, iter);
        var saltB64 = Convert.ToBase64String(salt);
        return (saltB64, string.Concat(AlgorithmPrefix, iter.ToString(CultureInfo.InvariantCulture), "$", saltB64, "$", Convert.ToBase64String(hash)));
    }

    /// <summary>
    /// 校验 PIN。
    /// <para>
    /// 若传入的 <paramref name="hash"/> 是自描述串, 则以串内的迭代次数与盐为准（入参被忽略）,
    /// 这样以后调高迭代次数也不会让旧哈希失效; 否则退回"盐与哈希分开存"的格式（用入参 salt + iterations）。
    /// </para>
    /// 比较使用固定时间算法, 避免时序侧信道。
    /// </summary>
    public static bool Verify(string pin, string salt, string hash, int iterations = DefaultIterations)
    {
        if (string.IsNullOrEmpty(pin)) return false;

        byte[] saltBytes;
        byte[] expected;
        int iter;

        if (TryParse(hash, out var parsed))
        {
            iter = parsed.Iterations;
            saltBytes = parsed.Salt;
            expected = parsed.Hash;
        }
        else
        {
            iter = NormalizeIterations(iterations);
            if (!TryFromBase64(salt, out saltBytes)) return false;
            if (!TryFromBase64(hash, out expected)) return false;
        }

        if (saltBytes.Length == 0 || expected.Length == 0) return false;

        byte[] actual;
        try { actual = Derive(pin, saltBytes, iter); }
        catch (ArgumentException) { return false; }

        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    /// <summary>读取自描述串里的迭代次数; 不是该格式则返回 null。</summary>
    public static int? ReadIterations(string? hash)
        => TryParse(hash, out var parsed) ? parsed.Iterations : null;

    // .NET 10 起 Rfc2898DeriveBytes 的构造函数已过时 (SYSLIB0060), 改用静态 Pbkdf2。
    private static byte[] Derive(string pin, byte[] salt, int iterations)
        => Rfc2898DeriveBytes.Pbkdf2(pin.AsSpan(), salt, iterations, HashAlgorithmName.SHA256, HashSizeBytes);

    /// <summary>解析 pbkdf2-sha256$&lt;iterations&gt;$&lt;saltB64&gt;$&lt;hashB64&gt;。</summary>
    private static bool TryParse(string? value, out (int Iterations, byte[] Salt, byte[] Hash) parsed)
    {
        parsed = default;
        if (string.IsNullOrWhiteSpace(value)) return false;
        if (!value.StartsWith(AlgorithmPrefix, StringComparison.Ordinal)) return false;

        var parts = value.Split('$');
        if (parts.Length != 4) return false;
        if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var iter)) return false;
        if (iter < MinIterations || iter > MaxIterations) return false;
        if (!TryFromBase64(parts[2], out var salt)) return false;
        if (!TryFromBase64(parts[3], out var hash)) return false;

        parsed = (iter, salt, hash);
        return true;
    }

    private static bool TryFromBase64(string? value, out byte[] data)
    {
        data = [];
        if (string.IsNullOrWhiteSpace(value)) return false;
        try
        {
            data = Convert.FromBase64String(value);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static int NormalizeIterations(int iterations) => Math.Clamp(iterations, MinIterations, MaxIterations);
}
