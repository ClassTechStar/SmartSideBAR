// UI 国际化（方案 §10.1）：三语（简中/繁中/英文）字符串入口。
// 约定：缺键不抛异常，返回 "!key!"，让问题在界面与诊断里都能被看见；
// 占位符不匹配时同样不抛异常，返回原始文本。
using System.Globalization;

namespace SmartSideBAR.Core.Localization;

/// <summary>支持的界面语言。</summary>
public enum UiLanguage
{
    /// <summary>简体中文（默认）。</summary>
    ZhCn = 0,

    /// <summary>繁体中文。</summary>
    ZhTw = 1,

    /// <summary>英文。</summary>
    En = 2,
}

/// <summary>界面文案入口：按当前语言取文案，缺键不抛异常。</summary>
public static class UiStrings
{
    /// <summary>当前语言，默认简体中文。</summary>
    public static UiLanguage Current { get; private set; } = UiLanguage.ZhCn;

    /// <summary>切换当前语言。</summary>
    public static void Use(UiLanguage language) => Current = language;

    /// <summary>当前语言的键集合。</summary>
    public static IReadOnlyCollection<string> Keys => Table(Current).Keys;

    /// <summary>取当前语言的文本；键不存在时返回 "!key!"（不抛异常）。</summary>
    public static string Get(string key)
    {
        if (Table(Current).TryGet(key, out var text)) return text;
        return "!" + (key ?? string.Empty) + "!";
    }

    /// <summary>
    /// 取文本后用 string.Format 填占位符；占位符与参数不匹配时
    /// 捕获 FormatException 并返回原始文本（不让异常冒到界面层）。
    /// </summary>
    public static string Format(string key, params object?[] args)
    {
        var text = Get(key);
        try
        {
            return string.Format(CultureInfo.CurrentCulture, text, args ?? Array.Empty<object?>());
        }
        catch (FormatException)
        {
            return text;
        }
    }

    /// <summary>取指定语言的完整键值表（供测试与诊断用）。</summary>
    public static IReadOnlyDictionary<string, string> Snapshot(UiLanguage language) => Table(language).Entries;

    /// <summary>
    /// 解析界面语言：configured 非空时按配置解析（配置优先于系统文化）；
    /// 为空时按 systemCulture 解析。无法识别时回落简体中文。
    /// 匹配忽略大小写，兼容 zh-Hant / zh-Hans / zh-TW / zh-CN / en-US 等变体。
    /// </summary>
    public static UiLanguage Resolve(string? configured, string? systemCulture)
    {
        if (!string.IsNullOrWhiteSpace(configured)) return Parse(configured) ?? UiLanguage.ZhCn;
        return Parse(systemCulture) ?? UiLanguage.ZhCn;
    }

    private static StringTable Table(UiLanguage language) => language switch
    {
        UiLanguage.ZhTw => StringTables.ZhTw,
        UiLanguage.En => StringTables.En,
        _ => StringTables.ZhCn,
    };

    private static UiLanguage? Parse(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;

        var t = tag.Trim().Replace('_', '-').ToLowerInvariant();
        if (t.StartsWith("zh", StringComparison.Ordinal))
        {
            // 繁体标记（Hant / 台港澳门）优先，其余 zh-* 归简体
            if (t.Contains("hant", StringComparison.Ordinal)
                || t.Contains("tw", StringComparison.Ordinal)
                || t.Contains("hk", StringComparison.Ordinal)
                || t.Contains("mo", StringComparison.Ordinal))
            {
                return UiLanguage.ZhTw;
            }

            return UiLanguage.ZhCn;
        }

        if (t.StartsWith("en", StringComparison.Ordinal)) return UiLanguage.En;
        return null;
    }
}
