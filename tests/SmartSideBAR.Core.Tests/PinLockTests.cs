// 课堂设置锁（方案 §8 / §14）测试：PIN 哈希格式、锁定策略、文件持久化。
// 全部文件操作落在自建临时目录, 不触碰真实 APPDATA。
using System.Text.Json;
using SmartSideBAR.Core.Security;

namespace SmartSideBAR.Core.Tests;

public sealed class PinLockTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ssb-pin-tests-" + Guid.NewGuid().ToString("N")[..8]);

    private static readonly DateTimeOffset T0 = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    public PinLockTests() => Directory.CreateDirectory(_dir);

    private string StorePath => Path.Combine(_dir, "settings-lock.json");

    [Fact]
    public void 默认迭代次数为十万()
    {
        Assert.Equal(100_000, PinCredential.DefaultIterations);
    }

    [Fact]
    public void 合法格式通过非法格式被拒()
    {
        Assert.True(PinCredential.IsValidPinFormat("1234"));
        Assert.True(PinCredential.IsValidPinFormat("12345678"));
        Assert.False(PinCredential.IsValidPinFormat("123"));        // 少于 4 位
        Assert.False(PinCredential.IsValidPinFormat("123456789"));  // 多于 8 位
        Assert.False(PinCredential.IsValidPinFormat("12a4"));       // 含字母
        Assert.False(PinCredential.IsValidPinFormat("12 4"));       // 含空格
        Assert.False(PinCredential.IsValidPinFormat(""));
        Assert.False(PinCredential.IsValidPinFormat(null));
    }

    [Fact]
    public void 正确Pin校验通过错误Pin失败()
    {
        var (salt, hash) = PinCredential.Create("2468");
        Assert.StartsWith("pbkdf2-sha256$", hash);
        Assert.True(PinCredential.Verify("2468", salt, hash));
        Assert.False(PinCredential.Verify("1357", salt, hash));
    }

    [Fact]
    public void 哈希串自带迭代次数换参数不误判()
    {
        var (salt, hash) = PinCredential.Create("1357", 1_000);
        Assert.Contains("$1000$", hash);
        Assert.Equal(1_000, PinCredential.ReadIterations(hash));

        // 入参迭代次数不同, 但以串内为准 → 结论不变
        Assert.True(PinCredential.Verify("1357", salt, hash, 100_000));
        Assert.False(PinCredential.Verify("2468", salt, hash, 100_000));
    }

    [Fact]
    public void 每次生成盐不同()
    {
        var (salt1, hash1) = PinCredential.Create("1234", 1_000);
        var (salt2, hash2) = PinCredential.Create("1234", 1_000);
        Assert.NotEqual(salt1, salt2);
        Assert.NotEqual(hash1, hash2);
        // 盐不同 → 同一 PIN 的哈希也不同, 但都还能校验通过
        Assert.True(PinCredential.Verify("1234", salt1, hash1));
        Assert.True(PinCredential.Verify("1234", salt2, hash2));
    }

    [Fact]
    public void 失败未达阈值不锁定()
    {
        var policy = new PinLockPolicy();
        var d = policy.RegisterFailure(4, T0);
        Assert.False(d.Locked);
        Assert.Null(d.LockUntil);
        Assert.Contains("还可尝试", d.Reason);
    }

    [Fact]
    public void 失败达到阈值锁定六十秒()
    {
        var policy = new PinLockPolicy();
        Assert.Equal(5, policy.MaxAttempts);
        Assert.Equal(TimeSpan.FromSeconds(60), policy.LockoutDuration);

        var d = policy.RegisterFailure(5, T0);
        Assert.True(d.Locked);
        Assert.Equal(T0.AddSeconds(60), d.LockUntil);
        Assert.Contains("锁定", d.Reason);
    }

    [Fact]
    public void 锁定期内为锁定到期后解锁()
    {
        var policy = new PinLockPolicy();
        var lockUntil = T0.AddSeconds(60);
        Assert.True(policy.IsLocked(T0, lockUntil));
        Assert.True(policy.IsLocked(T0.AddSeconds(59), lockUntil));
        Assert.False(policy.IsLocked(T0.AddSeconds(60), lockUntil));
        Assert.False(policy.IsLocked(T0.AddSeconds(61), lockUntil));
        Assert.False(policy.IsLocked(T0, null)); // 从未锁定
    }

    [Fact]
    public void 十分钟无活动需重新锁定()
    {
        var policy = new PinLockPolicy();
        Assert.Equal(TimeSpan.FromMinutes(10), policy.IdleRelock);
        Assert.True(policy.ShouldRelock(T0.AddMinutes(-10), T0));
        Assert.True(policy.ShouldRelock(T0.AddMinutes(-30), T0));
        Assert.False(policy.ShouldRelock(T0.AddMinutes(-9), T0));
        Assert.False(policy.ShouldRelock(T0, T0));
    }

    [Fact]
    public void 存储写入后能验证通过()
    {
        var store = new PinStore(StorePath);
        Assert.False(store.IsConfigured);

        Assert.True(store.TrySetPin("2468", out var setError));
        Assert.Null(setError);
        Assert.True(store.IsConfigured);

        Assert.True(store.TryVerify("2468", out var verifyError));
        Assert.Null(verifyError);
    }

    [Fact]
    public void 存储错误Pin验证失败()
    {
        var store = new PinStore(StorePath);
        store.TrySetPin("2468", out _);
        Assert.False(store.TryVerify("1357", out var error));
        Assert.NotNull(error);
    }

    [Fact]
    public void 存储非法Pin被拒()
    {
        var store = new PinStore(StorePath);
        Assert.False(store.TrySetPin("12", out var error));
        Assert.NotNull(error);
        Assert.False(store.IsConfigured);
    }

    [Fact]
    public void 存储只落盐和哈希不落明文()
    {
        var store = new PinStore(StorePath);
        store.TrySetPin("2468", out _);

        var raw = File.ReadAllText(StorePath);
        using var doc = JsonDocument.Parse(raw);
        Assert.False(doc.RootElement.TryGetProperty("pin", out _));   // 没有明文字段
        Assert.DoesNotContain(@"""2468""", raw);                      // 值里也不含明文 PIN
        Assert.StartsWith("pbkdf2-sha256$", doc.RootElement.GetProperty("hash").GetString()!);
        Assert.NotEmpty(doc.RootElement.GetProperty("salt").GetString()!);
    }

    [Fact]
    public void 存储清除后未配置()
    {
        var store = new PinStore(StorePath);
        store.TrySetPin("2468", out _);
        Assert.True(store.IsConfigured);

        Assert.True(store.Clear());
        Assert.False(store.IsConfigured);
        Assert.False(store.TryVerify("2468", out _));
    }

    [Fact]
    public void 存储文件损坏按未配置处理()
    {
        File.WriteAllText(StorePath, "{ 这不是合法 JSON ");
        var store = new PinStore(StorePath);

        Assert.False(store.IsConfigured);
        Assert.False(store.TryVerify("2468", out var error));
        Assert.NotNull(error);
    }

    [Fact]
    public void 存储文件缺失按未配置处理()
    {
        var store = new PinStore(Path.Combine(_dir, "not-exist.json"));
        Assert.False(store.IsConfigured);
        Assert.False(store.TryVerify("2468", out _));
    }

    [Fact]
    public void 分离存储的盐与哈希按入参迭代次数校验()
    {
        var (salt, composite) = PinCredential.Create("2468", 1_000);
        var rawHash = composite.Split('$')[3];

        Assert.True(PinCredential.Verify("2468", salt, rawHash, 1_000));
        Assert.False(PinCredential.Verify("1357", salt, rawHash, 1_000));
        // 老格式没有自带迭代次数: 次数给错就校验不过
        Assert.False(PinCredential.Verify("2468", salt, rawHash, 2_000));
    }

    [Fact]
    public void 存储默认路径在AppData下()
    {
        var expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SmartSideBAR", "settings-lock.json");
        Assert.Equal(expected, PinStore.DefaultPath());
        Assert.DoesNotContain("config.json", PinStore.DefaultPath());
    }

    [Fact]
    public void 存储写入不残留临时文件()
    {
        var store = new PinStore(StorePath);
        store.TrySetPin("2468", out _);
        Assert.True(File.Exists(StorePath));
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp"));
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* 临时目录清理尽力而为 */ }
    }
}
