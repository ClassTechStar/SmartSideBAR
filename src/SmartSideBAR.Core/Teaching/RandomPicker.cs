// 课堂随机点名（方案 §9.1 内置随机点名）。
// 纯逻辑层：不引用 Avalonia / Win32，不依赖当前时间。
// 随机源可注入：同一 seed + 同一调用顺序 → 同一结果（可测、可复盘）；
// 安全模式走系统 CSPRNG，不可预测且不受 seed 影响。
using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text;

namespace SmartSideBAR.Core.Teaching;

/// <summary>点名随机模式。</summary>
public enum PickerMode
{
    /// <summary>安全随机：系统密码学随机数发生器，不可预测、不受 seed 影响。</summary>
    Secure,

    /// <summary>确定性随机：固定 seed 可复现（复盘与单测）。</summary>
    Seeded,
}

/// <summary>可注入的随机源（单测可换成确定性实现）。</summary>
public interface IPickerRandomSource
{
    /// <summary>返回 [0, maxExclusive) 区间内的整数。</summary>
    int Next(int maxExclusive);
}

/// <summary>确定性随机源：固定种子的 <see cref="System.Random"/>。</summary>
public sealed class SeededRandomSource : IPickerRandomSource
{
    private readonly Random _random;

    /// <summary>用固定种子创建（种子按 32 位截断，与 <see cref="System.Random"/> 一致）。</summary>
    public SeededRandomSource(long seed) => _random = new Random(unchecked((int)seed));

    /// <inheritdoc />
    public int Next(int maxExclusive) => _random.Next(maxExclusive);
}

/// <summary>安全随机源：系统密码学随机数发生器，不可预测。</summary>
public sealed class SecureRandomSource : IPickerRandomSource
{
    /// <inheritdoc />
    public int Next(int maxExclusive) => RandomNumberGenerator.GetInt32(maxExclusive);
}

/// <summary>一次抽取的结果。</summary>
/// <param name="Picked">本次抽到的人（按抽取顺序）。</param>
/// <param name="RoundIndex">所属轮次（从 1 开始）。</param>
public sealed record PickRound(IReadOnlyList<StudentEntry> Picked, int RoundIndex);

/// <summary>
/// 课堂随机点名器。
/// <list type="bullet">
///   <item>一轮之内不重复：只从本轮尚未被抽到的人里选。</item>
///   <item>本轮抽完所有人后 <see cref="RoundComplete"/> 为 true；再次 <see cref="Pick"/> 会<b>自动开启新一轮</b>，
///         <see cref="RoundIndex"/> 自增；<see cref="ResetRound"/> 可显式开启新一轮（同样自增，历史保留）。</item>
///   <item><see cref="PickerMode.Seeded"/> 用固定 seed 保证可复现；<see cref="PickerMode.Secure"/> 用系统 CSPRNG，不可预测。</item>
///   <item>不保证线程安全：按课堂单线程交互使用。</item>
/// </list>
/// </summary>
public sealed class RandomPicker
{
    private readonly List<StudentEntry> _remaining = new();
    private readonly List<StudentEntry> _picked = new();
    private readonly List<HistoryRow> _history = new();
    private readonly ReadOnlyCollection<StudentEntry> _pickedView;
    private readonly IPickerRandomSource _random;

    /// <summary>
    /// 创建点名器。
    /// </summary>
    /// <param name="roster">名单（为空时 <see cref="Pick"/> 抛 InvalidOperationException）。</param>
    /// <param name="mode">随机模式。</param>
    /// <param name="seed">确定性模式的种子（安全模式忽略该值）。</param>
    /// <param name="randomSource">自定义随机源；给定后优先于 <paramref name="mode"/>（单测可注入确定性实现）。</param>
    public RandomPicker(
        StudentRoster roster,
        PickerMode mode = PickerMode.Seeded,
        long seed = 0,
        IPickerRandomSource? randomSource = null)
    {
        Roster = roster ?? throw new ArgumentNullException(nameof(roster));
        Mode = mode;
        _random = randomSource ?? (mode == PickerMode.Secure
            ? new SecureRandomSource()
            : new SeededRandomSource(seed));
        _pickedView = _picked.AsReadOnly();
        _remaining.AddRange(roster.Students);
    }

    /// <summary>名单。</summary>
    public StudentRoster Roster { get; }

    /// <summary>随机模式。</summary>
    public PickerMode Mode { get; }

    /// <summary>本次抽取人数（默认 1）；越界时由 <see cref="Pick"/> 抛 ArgumentOutOfRangeException。</summary>
    public int Count { get; set; } = 1;

    /// <summary>当前轮次（从 1 开始，每开启一轮自增）。</summary>
    public int RoundIndex { get; private set; } = 1;

    /// <summary>本轮已抽到的人（按抽取顺序）。</summary>
    public IReadOnlyList<StudentEntry> AlreadyPicked => _pickedView;

    /// <summary>本轮是否已把所有人抽完（空名单恒为 false）。</summary>
    public bool RoundComplete => Roster.Count > 0 && _remaining.Count == 0;

    /// <summary>
    /// 抽取 <see cref="Count"/> 人（同一轮内不重复）。
    /// </summary>
    /// <exception cref="InvalidOperationException">名单为空。</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <see cref="Count"/> 小于 1，或超过本轮剩余人数。
    /// </exception>
    public PickRound Pick()
    {
        if (Roster.Count == 0) throw new InvalidOperationException("名单为空，无法随机点名");
        if (Count < 1) throw new ArgumentOutOfRangeException(nameof(Count), Count, "抽取人数必须大于等于 1");

        // 本轮抽完 → 自动开启新一轮（RoundIndex 自增）。
        if (_remaining.Count == 0) StartNewRound();

        if (Count > _remaining.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(Count),
                Count,
                $"本轮剩余人数不足：剩余 {_remaining.Count} 人，本次请求 {Count} 人");
        }

        var picked = new List<StudentEntry>(Count);
        for (var i = 0; i < Count; i++)
        {
            var index = _random.Next(_remaining.Count);
            var entry = _remaining[index];
            _remaining.RemoveAt(index);
            _picked.Add(entry);
            _history.Add(new HistoryRow(RoundIndex, _picked.Count, entry));
            picked.Add(entry);
        }

        return new PickRound(picked.AsReadOnly(), RoundIndex);
    }

    /// <summary>
    /// 显式开启新一轮：清空本轮已抽记录，<see cref="RoundIndex"/> 自增（历史保留，可继续导出）。
    /// </summary>
    public void ResetRound() => StartNewRound();

    /// <summary>
    /// 导出抽取历史为 CSV 文本（表头：<c>轮次,序号,姓名,分组</c>）。
    /// 姓名/分组含逗号、引号或换行时按 CSV 规则加引号。
    /// </summary>
    public string ExportHistory()
    {
        var sb = new StringBuilder();
        sb.Append("轮次,序号,姓名,分组\r\n");
        foreach (var row in _history)
        {
            sb.Append(row.Round).Append(',')
                .Append(row.Sequence).Append(',')
                .Append(CsvField(row.Entry.Name)).Append(',')
                .Append(CsvField(row.Entry.Group)).Append("\r\n");
        }

        return sb.ToString();
    }

    private void StartNewRound()
    {
        RoundIndex++;
        _picked.Clear();
        _remaining.Clear();
        _remaining.AddRange(Roster.Students);
    }

    private static readonly char[] CsvSpecial = [',', '"', '\r', '\n'];

    private static string CsvField(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        if (value.IndexOfAny(CsvSpecial) < 0) return value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    /// <summary>历史一行：轮次 + 轮内序号 + 被抽到的人。</summary>
    private readonly record struct HistoryRow(int Round, int Sequence, StudentEntry Entry);
}
