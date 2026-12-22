// 内置随机点名核心逻辑测试（方案 §9.1）：确定性、安全随机、一轮不重复、轮次语义、历史导出。
using SmartSideBAR.Core.Teaching;

namespace SmartSideBAR.Core.Tests;

public sealed class RandomPickerTests
{
    private static StudentRoster MakeRoster(int count)
        => StudentRoster.FromEntries(Enumerable.Range(1, count)
            .Select(i => new StudentEntry($"学生{i:00}", i % 2 == 0 ? "一组" : "二组")));

    private static List<string> Sequence(RandomPicker picker, int times)
    {
        var list = new List<string>();
        for (var i = 0; i < times; i++)
        {
            foreach (var entry in picker.Pick().Picked) list.Add(entry.Name);
        }

        return list;
    }

    [Fact]
    public void 同种子两次构造抽取结果一致()
    {
        var a = new RandomPicker(MakeRoster(20), PickerMode.Seeded, seed: 20240101L);
        var b = new RandomPicker(MakeRoster(20), PickerMode.Seeded, seed: 20240101L);

        for (var i = 0; i < 10; i++)
        {
            var pa = a.Pick();
            var pb = b.Pick();
            Assert.Equal(pa.Picked.Count, pb.Picked.Count);
            for (var k = 0; k < pa.Picked.Count; k++)
            {
                Assert.Equal(pa.Picked[k].Name, pb.Picked[k].Name);
            }
        }

        Assert.Equal(string.Join(",", Sequence(a, 5)), string.Join(",", Sequence(b, 5)));
    }

    [Fact]
    public void 不同种子可得到不同序列()
    {
        // 50 人抽 20 次，两条序列完全相同的概率约 50^-20，可忽略。
        var a = new RandomPicker(MakeRoster(50), PickerMode.Seeded, seed: 1L);
        var b = new RandomPicker(MakeRoster(50), PickerMode.Seeded, seed: 2L);

        Assert.NotEqual(string.Join(",", Sequence(a, 20)), string.Join(",", Sequence(b, 20)));
    }

    [Fact]
    public void 安全随机不受种子影响()
    {
        // 同 seed 的两个安全点名器结果不一致（两条 30 人序列全等的概率约 30^-100）。
        var a = new RandomPicker(MakeRoster(30), PickerMode.Secure, seed: 42L);
        var b = new RandomPicker(MakeRoster(30), PickerMode.Secure, seed: 42L);

        var seqA = Sequence(a, 100);
        var seqB = Sequence(b, 100);
        Assert.Equal(100, seqA.Count);
        Assert.NotEqual(string.Join(",", seqA), string.Join(",", seqB));
    }

    [Fact]
    public void 安全随机连续抽取不抛异常()
    {
        var picker = new RandomPicker(MakeRoster(30), PickerMode.Secure) { Count = 3 };
        for (var i = 0; i < 100; i++)
        {
            var round = picker.Pick();
            Assert.Equal(3, round.Picked.Count);
            Assert.Equal(3, round.Picked.Select(e => e.Name).Distinct().Count());
        }
    }

    [Fact]
    public void 一轮之内不重复()
    {
        var picker = new RandomPicker(MakeRoster(8), PickerMode.Seeded, seed: 7L);
        var names = new List<string>();

        for (var i = 0; i < 8; i++)
        {
            var round = picker.Pick();
            Assert.Single(round.Picked);
            names.Add(round.Picked[0].Name);
            Assert.Equal(i + 1, picker.AlreadyPicked.Count);
            // 只有最后一人抽完时本轮才算结束。
            Assert.Equal(i == 7, picker.RoundComplete);
        }

        Assert.Equal(8, names.Distinct().Count());
        Assert.True(picker.RoundComplete);
    }

    [Fact]
    public void 一次抽多人不重复()
    {
        var picker = new RandomPicker(MakeRoster(6), PickerMode.Seeded, seed: 11L) { Count = 3 };

        var round = picker.Pick();

        Assert.Equal(3, round.Picked.Count);
        Assert.Equal(3, round.Picked.Select(e => e.Name).Distinct().Count());
        Assert.Equal(3, picker.AlreadyPicked.Count);
        Assert.Equal(1, round.RoundIndex);
    }

    [Fact]
    public void 抽完自动开启新一轮()
    {
        var picker = new RandomPicker(MakeRoster(3), PickerMode.Seeded, seed: 5L);
        picker.Pick();
        picker.Pick();
        picker.Pick();
        Assert.True(picker.RoundComplete);
        Assert.Equal(1, picker.RoundIndex);

        var round = picker.Pick();

        Assert.Equal(2, picker.RoundIndex);
        Assert.Equal(2, round.RoundIndex);
        Assert.False(picker.RoundComplete);
        Assert.Single(picker.AlreadyPicked);
    }

    [Fact]
    public void 抽取人数越界抛异常()
    {
        var picker = new RandomPicker(MakeRoster(3), PickerMode.Seeded, seed: 1L);

        picker.Count = 0;
        Assert.Throws<ArgumentOutOfRangeException>(() => picker.Pick());

        picker.Count = 4;
        Assert.Throws<ArgumentOutOfRangeException>(() => picker.Pick());

        // 恰好等于名单人数时允许抽取。
        picker.Count = 3;
        Assert.Equal(3, picker.Pick().Picked.Count);
    }

    [Fact]
    public void 空名单抽取抛InvalidOperation()
    {
        var picker = new RandomPicker(StudentRoster.Empty);

        var ex = Assert.Throws<InvalidOperationException>(() => picker.Pick());

        Assert.Contains("名单为空", ex.Message);
    }

    [Fact]
    public void ResetRound清空已抽并开启新一轮()
    {
        var picker = new RandomPicker(MakeRoster(5), PickerMode.Seeded, seed: 3L);
        picker.Pick();
        picker.Pick();
        Assert.Equal(2, picker.AlreadyPicked.Count);
        Assert.Equal(1, picker.RoundIndex);

        picker.ResetRound();

        Assert.Empty(picker.AlreadyPicked);
        Assert.Equal(2, picker.RoundIndex);
        Assert.False(picker.RoundComplete);

        // 新一轮所有人重新可抽。
        picker.Count = 5;
        var round = picker.Pick();
        Assert.Equal(5, round.Picked.Count);
        Assert.Equal(2, round.RoundIndex);
    }

    [Fact]
    public void 导出历史含表头与全部记录()
    {
        var roster = StudentRoster.FromEntries(new[]
        {
            new StudentEntry("张,三", "一组"),
            new StudentEntry("李四", "二组"),
        });
        var picker = new RandomPicker(roster, PickerMode.Seeded, seed: 9L);
        picker.Pick();  // 第 1 轮 第 1 个
        picker.Pick();  // 第 1 轮 第 2 个（名单抽完）
        picker.Pick();  // 自动进入第 2 轮 第 1 个

        var csv = picker.ExportHistory();
        var lines = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal("轮次,序号,姓名,分组", lines[0]);
        Assert.Equal(3, lines.Length - 1);
        Assert.StartsWith("1,1,", lines[1]);
        Assert.StartsWith("1,2,", lines[2]);
        Assert.StartsWith("2,1,", lines[3]);
        Assert.Contains("张,三", csv);
        Assert.Contains("李四", csv);
        Assert.Contains("一组", csv);
        Assert.Contains("二组", csv);
    }

    [Fact]
    public void 导出历史对含逗号的姓名加引号()
    {
        var roster = StudentRoster.FromEntries(new[] { new StudentEntry("张,三") });
        var picker = new RandomPicker(roster, PickerMode.Seeded, seed: 4L);
        picker.Pick();

        var csv = picker.ExportHistory();

        Assert.Contains("\"张,三\"", csv);
        Assert.DoesNotContain(",张,三,", csv);
    }

    [Fact]
    public void 可注入自定义随机源()
    {
        var picker = new RandomPicker(MakeRoster(3), PickerMode.Seeded, seed: 1L, new FixedRandomSource());

        var round = picker.Pick();

        Assert.Single(round.Picked);
        Assert.Equal("学生01", round.Picked[0].Name);
    }

    /// <summary>固定返回 0 的随机源（测试可断言确定性）。</summary>
    private sealed class FixedRandomSource : IPickerRandomSource
    {
        public int Next(int maxExclusive) => 0;
    }
}
