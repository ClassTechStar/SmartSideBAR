// 名单导入与解析测试：纯文本 / CSV 规则、表头、引号转义、BOM、CRLF、分组过滤。
using SmartSideBAR.Core.Teaching;

namespace SmartSideBAR.Core.Tests;

public sealed class StudentRosterTests
{
    [Fact]
    public void 纯文本解析三种写法()
    {
        var roster = StudentRoster.ParseText("张五\n李六,三组\n王七 四组\n");

        Assert.Equal(3, roster.Count);
        Assert.Equal("张五", roster.Students[0].Name);
        Assert.Null(roster.Students[0].Group);
        Assert.Equal("李六", roster.Students[1].Name);
        Assert.Equal("三组", roster.Students[1].Group);
        Assert.Equal("王七", roster.Students[2].Name);
        Assert.Equal("四组", roster.Students[2].Group);
    }

    [Fact]
    public void 纯文本忽略空行与注释行()
    {
        var roster = StudentRoster.ParseText("# 名单\n\n张五\n   \n  # 注释\n李六,一组\n");

        Assert.Equal(2, roster.Count);
        Assert.Equal("张五", roster.Students[0].Name);
        Assert.Equal("李六", roster.Students[1].Name);
        Assert.Equal("一组", roster.Students[1].Group);
    }

    [Fact]
    public void Csv解析引号字段与双引号转义()
    {
        var csv = "姓名,学号,分组\r\n\"张,三\",001,一组\r\n\"李\"\"四\",002,二组\r\n";

        var roster = StudentRoster.ParseCsv(csv);

        Assert.Equal(2, roster.Count);
        Assert.Equal("张,三", roster.Students[0].Name);
        Assert.Equal("一组", roster.Students[0].Group);
        Assert.Equal("李\"四", roster.Students[1].Name);
        Assert.Equal("二组", roster.Students[1].Group);
    }

    [Fact]
    public void Csv跳过表头且容忍BOM与CRLF()
    {
        var csv = "\uFEFF姓名,学号,分组\r\n张五,001,一组\r\n";

        var roster = StudentRoster.ParseCsv(csv);

        Assert.Single(roster.Students);
        Assert.Equal("张五", roster.Students[0].Name);
        Assert.Equal("一组", roster.Students[0].Group);
    }

    [Fact]
    public void 学号列被忽略不当成分组()
    {
        // 有学号列但没有分组列 → 分组为空（学号不是分组）。
        var roster = StudentRoster.ParseCsv("姓名,学号,分组\n张五,001\n");

        Assert.Single(roster.Students);
        Assert.Equal("张五", roster.Students[0].Name);
        Assert.Null(roster.Students[0].Group);
    }

    [Fact]
    public void 纯文本与Csv对同一内容结果一致()
    {
        const string content = "姓名,学号,分组\n张三,001,一组\n李四,002,二组\n";

        var fromText = StudentRoster.ParseText(content);
        var fromCsv = StudentRoster.ParseCsv(content);

        Assert.Equal(fromCsv.Count, fromText.Count);
        for (var i = 0; i < fromCsv.Count; i++)
        {
            Assert.Equal(fromCsv.Students[i].Name, fromText.Students[i].Name);
            Assert.Equal(fromCsv.Students[i].Group, fromText.Students[i].Group);
        }

        Assert.Equal(fromCsv.Groups, fromText.Groups);
    }

    [Fact]
    public void 分组过滤正确()
    {
        var roster = StudentRoster.FromEntries(new[]
        {
            new StudentEntry("张三", "一组"),
            new StudentEntry("李四", "二组"),
            new StudentEntry("王五", "一组"),
            new StudentEntry("赵六"),
        });

        var first = roster.InGroup("一组");
        Assert.Equal(2, first.Count);
        Assert.All(first.Students, s => Assert.Equal("一组", s.Group));

        Assert.Equal(4, roster.InGroup(null).Count);
        Assert.Equal(4, roster.InGroup("").Count);
        Assert.Empty(roster.InGroup("没有这个组").Students);
    }

    [Fact]
    public void 分组去重且按首次出现顺序()
    {
        var roster = StudentRoster.FromEntries(new[]
        {
            new StudentEntry("张三", "二组"),
            new StudentEntry("李四", "一组"),
            new StudentEntry("王五", "二组"),
            new StudentEntry("赵六"),
        });

        Assert.Equal(new[] { "二组", "一组" }, roster.Groups);
    }

    [Fact]
    public void 空输入返回空名单()
    {
        Assert.Same(StudentRoster.Empty, StudentRoster.ParseText(""));
        Assert.Same(StudentRoster.Empty, StudentRoster.ParseCsv(""));
        Assert.Empty(StudentRoster.Empty.Students);
        Assert.Empty(StudentRoster.Empty.Groups);
        Assert.Empty(StudentRoster.ParseText("   \n # 注释 \n").Students);
        Assert.Empty(StudentRoster.ParseCsv("\uFEFF").Students);
    }

    [Fact]
    public void 构造名单忽略空姓名与空分组()
    {
        var roster = StudentRoster.FromEntries(new[]
        {
            new StudentEntry("张三", "一组"),
            new StudentEntry("   "),
            new StudentEntry("李四", " "),
        });

        Assert.Equal(2, roster.Count);
        Assert.Equal("张三", roster.Students[0].Name);
        Assert.Equal("李四", roster.Students[1].Name);
        Assert.Null(roster.Students[1].Group);
        Assert.Single(roster.Groups);
    }

    [Fact]
    public void 导入不推断座位号()
    {
        var roster = StudentRoster.ParseCsv("姓名,学号,分组\n张五,001,一组\n");

        Assert.Equal(0, roster.Students[0].Seat);
    }
}
