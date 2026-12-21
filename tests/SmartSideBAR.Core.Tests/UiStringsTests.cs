// UI 国际化（方案 §10.1）测试：三语键集合一致、占位符一致、语言解析、缺键与格式化容错。
using System.Text.RegularExpressions;
using SmartSideBAR.Core.Localization;

namespace SmartSideBAR.Core.Tests;

public sealed class UiStringsTests : IDisposable
{
    public void Dispose() => UiStrings.Use(UiLanguage.ZhCn);

    [Fact]
    public void 三语键集合完全一致()
    {
        var zhCn = UiStrings.Snapshot(UiLanguage.ZhCn).Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();
        var zhTw = UiStrings.Snapshot(UiLanguage.ZhTw).Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();
        var en = UiStrings.Snapshot(UiLanguage.En).Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();

        Assert.NotEmpty(zhCn);
        Assert.Equal(zhCn, zhTw);
        Assert.Equal(zhCn, en);
        Assert.True(zhCn.Length >= 40, $"键数量不足：{zhCn.Length}");
    }

    [Fact]
    public void 三语占位符集合一致()
    {
        var zhCn = UiStrings.Snapshot(UiLanguage.ZhCn);
        var zhTw = UiStrings.Snapshot(UiLanguage.ZhTw);
        var en = UiStrings.Snapshot(UiLanguage.En);

        var placeholderKeys = 0;
        foreach (var key in zhCn.Keys)
        {
            var a = Placeholders(zhCn[key]);
            var b = Placeholders(zhTw[key]);
            var c = Placeholders(en[key]);
            Assert.Equal(a, b);
            Assert.Equal(a, c);
            if (a.Count > 0) placeholderKeys++;
        }

        Assert.True(placeholderKeys >= 5, $"带占位符的键不足 5 个：{placeholderKeys}");
    }

    [Fact]
    public void 解析_配置优先于系统文化()
    {
        Assert.Equal(UiLanguage.ZhTw, UiStrings.Resolve("zh-TW", "en-US"));
        Assert.Equal(UiLanguage.En, UiStrings.Resolve("en", "zh-CN"));
        Assert.Equal(UiLanguage.ZhCn, UiStrings.Resolve("zh-CN", "zh-TW"));
    }

    [Fact]
    public void 解析_繁体变体识别()
    {
        Assert.Equal(UiLanguage.ZhTw, UiStrings.Resolve("zh-TW", null));
        Assert.Equal(UiLanguage.ZhTw, UiStrings.Resolve("zh-Hant", null));
        Assert.Equal(UiLanguage.ZhTw, UiStrings.Resolve("zh-Hant-TW", null));
        Assert.Equal(UiLanguage.ZhCn, UiStrings.Resolve("zh-Hans", null));
        Assert.Equal(UiLanguage.ZhCn, UiStrings.Resolve("zh-CN", null));
    }

    [Fact]
    public void 解析_英文变体识别()
    {
        Assert.Equal(UiLanguage.En, UiStrings.Resolve("en", null));
        Assert.Equal(UiLanguage.En, UiStrings.Resolve("en-US", null));
        Assert.Equal(UiLanguage.En, UiStrings.Resolve("EN-gb", null));
    }

    [Fact]
    public void 解析_空配置回落到系统文化()
    {
        Assert.Equal(UiLanguage.ZhTw, UiStrings.Resolve(null, "zh-TW"));
        Assert.Equal(UiLanguage.ZhTw, UiStrings.Resolve("  ", "zh-Hant"));
        Assert.Equal(UiLanguage.En, UiStrings.Resolve(string.Empty, "en-US"));
    }

    [Fact]
    public void 解析_未知回落简体中文()
    {
        Assert.Equal(UiLanguage.ZhCn, UiStrings.Resolve("fr-FR", null));
        Assert.Equal(UiLanguage.ZhCn, UiStrings.Resolve(null, "xx-YY"));
        Assert.Equal(UiLanguage.ZhCn, UiStrings.Resolve(null, null));
    }

    [Fact]
    public void 取值_缺键返回感叹号占位不抛异常()
    {
        var text = UiStrings.Get("no.such.key");
        Assert.Equal("!no.such.key!", text);
    }

    [Fact]
    public void 格式化_正常填充占位符()
    {
        var text = UiStrings.Format("present.gotoPageFormat", 12);
        Assert.Contains("12", text);
        Assert.DoesNotContain("{0}", text);
    }

    [Fact]
    public void 格式化_占位符不匹配返回原文()
    {
        var raw = UiStrings.Snapshot(UiLanguage.ZhCn)["present.gotoPageFormat"];
        var text = UiStrings.Format("present.gotoPageFormat");
        Assert.Equal(raw, text);

        var ok = UiStrings.Format("common.ok");
        Assert.Equal("确定", ok);
    }

    [Fact]
    public void 切换语言后取到对应文本()
    {
        UiStrings.Use(UiLanguage.En);
        Assert.Equal(UiLanguage.En, UiStrings.Current);
        Assert.Equal("OK", UiStrings.Get("common.ok"));

        UiStrings.Use(UiLanguage.ZhTw);
        Assert.Equal(UiLanguage.ZhTw, UiStrings.Current);
        Assert.Equal("確定", UiStrings.Get("common.ok"));

        UiStrings.Use(UiLanguage.ZhCn);
        Assert.Equal("确定", UiStrings.Get("common.ok"));
        Assert.Contains("common.ok", UiStrings.Keys);
    }

    private static SortedSet<string> Placeholders(string? text)
    {
        var set = new SortedSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(text)) return set;
        foreach (Match m in Regex.Matches(text, @"\{\d+\}")) set.Add(m.Value);
        return set;
    }
}
