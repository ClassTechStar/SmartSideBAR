// 课堂名单模型与导入解析（方案 §9.1 内置随机点名）。
// 纯逻辑层：不引用 Avalonia / Win32，不依赖当前时间；导入规则全部由单测覆盖。
using System.Collections.ObjectModel;
using System.Text;

namespace SmartSideBAR.Core.Teaching;

/// <summary>名单条目（一名学生）。</summary>
/// <param name="Name">姓名；导入时不允许为空。</param>
/// <param name="Group">分组名；null 表示未分组。</param>
/// <param name="Seat">座位号；0 表示未知（导入不推断座位号，学号列被忽略）。</param>
public sealed record StudentEntry(string Name, string? Group = null, int Seat = 0);

/// <summary>
/// 课堂名单（可分组）。纯数据 + 导入解析，不含 UI 与平台依赖。
/// 列语义为"姓名 + 分组"：学号列被忽略（学号不是分组，也不是座位号）。
/// CSV 支持带引号字段、双引号转义（""）、UTF-8 BOM 与 CRLF；首行含"姓名"字样时视为表头并跳过。
/// </summary>
public sealed class StudentRoster
{
    private readonly ReadOnlyCollection<StudentEntry> _students;
    private readonly ReadOnlyCollection<string> _groups;

    private StudentRoster(StudentEntry[] students, string[] groups)
    {
        _students = Array.AsReadOnly(students);
        _groups = Array.AsReadOnly(groups);
    }

    /// <summary>名单条目（按导入顺序）。</summary>
    public IReadOnlyList<StudentEntry> Students => _students;

    /// <summary>分组名：去重，按首次出现顺序排列。</summary>
    public IReadOnlyList<string> Groups => _groups;

    /// <summary>名单人数。</summary>
    public int Count => _students.Count;

    /// <summary>空名单（无学生、无分组）。</summary>
    public static StudentRoster Empty { get; } = new([], []);

    /// <summary>由条目构造名单：忽略姓名为空的条目；分组去重（按首次出现顺序）。</summary>
    public static StudentRoster FromEntries(IEnumerable<StudentEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var list = new List<StudentEntry>();
        foreach (var entry in entries)
        {
            if (entry is null) continue;
            if (string.IsNullOrWhiteSpace(entry.Name)) continue;
            list.Add(new StudentEntry(entry.Name.Trim(), Clean(entry.Group), entry.Seat));
        }

        return list.Count == 0 ? Empty : new StudentRoster(list.ToArray(), BuildGroups(list));
    }

    /// <summary>
    /// 从纯文本解析：每行一个学生。逗号分隔为 <c>姓名,学号,分组</c>（学号被忽略）或 <c>姓名,分组</c>；
    /// 空白分隔为 <c>姓名 分组</c>（第二段直接是分组）；空行与 <c>#</c> 注释行被忽略。
    /// </summary>
    public static StudentRoster ParseText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return Empty;
        return Build(RosterReader.ReadTextRows(text.TrimStart('\uFEFF')));
    }

    /// <summary>
    /// 从 CSV 解析：带引号字段（<c>"张,三"</c>）、双引号转义（<c>""</c>）、UTF-8 BOM 与 CRLF 均容忍；
    /// 列顺序为 姓名,学号,分组，<b>学号列被忽略</b>；首行含"姓名"字样时视为表头并跳过。
    /// </summary>
    public static StudentRoster ParseCsv(string csv)
    {
        if (string.IsNullOrWhiteSpace(csv)) return Empty;
        return Build(RosterReader.ReadCsvRows(csv.TrimStart('\uFEFF')));
    }

    /// <summary>按组过滤；组名为 null 或空白时返回全部成员。</summary>
    public StudentRoster InGroup(string? group)
    {
        var key = group?.Trim();
        if (string.IsNullOrEmpty(key)) return this;

        var list = new List<StudentEntry>();
        foreach (var student in _students)
        {
            if (string.Equals(student.Group, key, StringComparison.Ordinal)) list.Add(student);
        }

        return list.Count == 0 ? Empty : new StudentRoster(list.ToArray(), BuildGroups(list));
    }

    /// <summary>把行集合折成名单：先定列映射（表头优先，否则按列数推断），再逐行取姓名与分组。</summary>
    private static StudentRoster Build(List<RosterReader.Row> rows)
    {
        if (rows.Count == 0) return Empty;

        var data = rows;
        string[]? header = null;
        if (!data[0].OwnGroup && RosterReader.IsHeaderRow(data[0].Fields))
        {
            header = data[0].Fields;
            data = data.GetRange(1, data.Count - 1);
        }

        var maxCols = 0;
        foreach (var row in data)
        {
            if (!row.OwnGroup && row.Fields.Length > maxCols) maxCols = row.Fields.Length;
        }

        var (nameIdx, groupIdx) = RosterReader.ResolveColumns(header, maxCols);

        var entries = new List<StudentEntry>();
        foreach (var row in data)
        {
            string? name;
            string? group = null;
            if (row.OwnGroup)
            {
                // 文本空白分隔行：第二段直接是分组（无学号概念）。
                name = row.Fields.Length > 0 ? Clean(row.Fields[0]) : null;
                if (row.Fields.Length > 1) group = Clean(row.Fields[1]);
            }
            else
            {
                name = nameIdx >= 0 && nameIdx < row.Fields.Length ? Clean(row.Fields[nameIdx]) : null;
                if (groupIdx >= 0 && groupIdx < row.Fields.Length) group = Clean(row.Fields[groupIdx]);
            }

            if (name is null) continue;
            entries.Add(new StudentEntry(name, group));
        }

        return entries.Count == 0 ? Empty : new StudentRoster(entries.ToArray(), BuildGroups(entries));
    }

    /// <summary>分组名：去重 + 首次出现顺序。</summary>
    private static string[] BuildGroups(IReadOnlyList<StudentEntry> students)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var list = new List<string>();
        foreach (var student in students)
        {
            if (string.IsNullOrEmpty(student.Group)) continue;
            if (seen.Add(student.Group)) list.Add(student.Group);
        }

        return list.ToArray();
    }

    /// <summary>去空白；空白视为"没有值"（分组等可空字段用 null 表示）。</summary>
    private static string? Clean(string? value)
    {
        if (value is null) return null;
        var trimmed = value.Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }
}

/// <summary>名单导入的底层读取器：切行、切 CSV 字段、判表头、定列映射。</summary>
internal static class RosterReader
{
    /// <summary>一行：字段数组 + 是否自带分组（文本空白分隔行自带，逗号行走列映射）。</summary>
    internal readonly record struct Row(string[] Fields, bool OwnGroup);

    /// <summary>读取 CSV 行（逗号分隔，支持引号与字段内换行）。</summary>
    internal static List<Row> ReadCsvRows(string csv)
    {
        var rows = new List<Row>();
        foreach (var fields in SplitRecords(csv))
        {
            if (fields.Length == 0) continue;

            var trimmed = new string[fields.Length];
            var any = false;
            for (var i = 0; i < fields.Length; i++)
            {
                trimmed[i] = fields[i].Trim();
                if (trimmed[i].Length > 0) any = true;
            }

            if (!any) continue;
            if (trimmed[0].StartsWith('#')) continue;
            rows.Add(new Row(trimmed, false));
        }

        return rows;
    }

    /// <summary>读取纯文本行：逗号行走 CSV 切分，其余按空白切分（姓名 + 分组）。</summary>
    internal static List<Row> ReadTextRows(string text)
    {
        var rows = new List<Row>();
        foreach (var raw in SplitLines(text))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;

            if (line.IndexOf(',') >= 0)
            {
                var records = SplitRecords(line);
                if (records.Count == 0) continue;
                var fields = records[0];
                if (fields.Length == 0) continue;
                rows.Add(new Row(fields, false));
                continue;
            }

            var tokens = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0) continue;
            rows.Add(new Row(tokens, true));
        }

        return rows;
    }

    /// <summary>首行是否表头（含"姓名"字样）。</summary>
    internal static bool IsHeaderRow(string[] fields)
    {
        foreach (var field in fields)
        {
            if (field.Contains("姓名", StringComparison.Ordinal)) return true;
        }

        return false;
    }

    /// <summary>
    /// 定列映射：有表头按表头名定位，否则按列数推断 —— 三列（姓名,学号,分组）取第 1、3 列，
    /// 两列取第 1、2 列；表头声明了学号列但没有分组列时分组为空（学号不是分组）。
    /// </summary>
    internal static (int NameIdx, int GroupIdx) ResolveColumns(string[]? header, int maxCols)
    {
        if (header is null || header.Length == 0)
        {
            return (0, maxCols >= 3 ? 2 : maxCols == 2 ? 1 : -1);
        }

        var nameIdx = -1;
        var groupIdx = -1;
        var idIdx = -1;
        for (var i = 0; i < header.Length; i++)
        {
            var title = header[i].Trim();
            if (nameIdx < 0 && title.Contains("姓名", StringComparison.Ordinal))
            {
                nameIdx = i;
                continue;
            }

            if (groupIdx < 0 && IsGroupTitle(title))
            {
                groupIdx = i;
                continue;
            }

            if (idIdx < 0 && IsIdTitle(title)) idIdx = i;
        }

        if (nameIdx < 0) nameIdx = 0;
        if (groupIdx < 0)
        {
            groupIdx = idIdx >= 0
                ? idIdx + 1
                : maxCols >= 3 ? 2 : maxCols == 2 ? 1 : -1;
        }

        return (nameIdx, groupIdx);
    }

    /// <summary>表头是否为分组列。</summary>
    private static bool IsGroupTitle(string title) =>
        title.Contains("分组", StringComparison.Ordinal) ||
        title.Contains("小组", StringComparison.Ordinal) ||
        title.Contains("班级", StringComparison.Ordinal) ||
        title is "组" or "组别" or "组号" or "所在组";

    /// <summary>表头是否为学号列（学号列被忽略，不当作分组）。</summary>
    private static bool IsIdTitle(string title) =>
        title.Contains("学号", StringComparison.Ordinal) ||
        title.Contains("考号", StringComparison.Ordinal) ||
        title.Contains("学籍号", StringComparison.Ordinal) ||
        title is "编号" or "序号" or "id";

    /// <summary>按行切分文本（\r\n / \n / \r 都算换行）。</summary>
    private static IEnumerable<string> SplitLines(string text)
    {
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c != '\r' && c != '\n') continue;
            yield return text[start..i];
            if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
            start = i + 1;
        }

        if (start < text.Length) yield return text[start..];
    }

    /// <summary>
    /// CSV 切分：引号字段、双引号转义（""）、字段内换行、CRLF。
    /// </summary>
    private static List<string[]> SplitRecords(string text)
    {
        var rows = new List<string[]>();
        var row = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i += 2;
                        continue;
                    }

                    inQuotes = false;
                    i++;
                    continue;
                }

                field.Append(c);
                i++;
                continue;
            }

            if (c == '"')
            {
                inQuotes = true;
                i++;
                continue;
            }

            if (c == ',')
            {
                row.Add(field.ToString());
                field.Clear();
                i++;
                continue;
            }

            if (c == '\r' || c == '\n')
            {
                i++;
                if (c == '\r' && i < text.Length && text[i] == '\n') i++;
                row.Add(field.ToString());
                field.Clear();
                rows.Add(row.ToArray());
                row = new List<string>();
                continue;
            }

            field.Append(c);
            i++;
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row.ToArray());
        }

        return rows;
    }
}
