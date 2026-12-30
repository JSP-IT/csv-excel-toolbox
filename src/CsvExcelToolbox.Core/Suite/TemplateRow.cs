using System.IO.Hashing;
using System.Runtime.InteropServices;

namespace CsvExcelToolbox.Core.Suite;

/// <summary>The values of one row by the keys of the columns, for the rules of a template.</summary>
internal sealed class TemplateRow(SuiteTemplate template)
{
    private readonly Dictionary<string, object> _values = [];
    private readonly HashSet<string> _filled = [];

    public List<(TemplateField Field, UserMessage Problem)> Problems { get; } = [];

    /// <summary>The source has nothing in the column.</summary>
    public bool IsEmpty(string key) => !_filled.Contains(key);

    public bool HasProblem(string key) => Problems.Any(p => p.Field.Key == key);

    public string Text(string key) => _values.GetValueOrDefault(key) as string ?? string.Empty;

    /// <summary>The key of the word, or null.</summary>
    public string? Word(string key) => (_values.GetValueOrDefault(key) as TemplateWord)?.Key;

    public decimal? Number(string key) => _values.GetValueOrDefault(key) as decimal?;

    public DateOnly? Date(string key) => _values.GetValueOrDefault(key) as DateOnly?;

    public void Fail(string key, UserMessage problem) => Problems.Add((template.Find(key)!, problem));

    internal void Clear()
    {
        _values.Clear();
        _filled.Clear();
        Problems.Clear();
    }

    internal void Set(string key, object? value)
    {
        _filled.Add(key);
        if (value is not null)
        {
            _values[key] = value;
        }
    }
}

/// <summary>Turns rows of the source into rows of the template, one at a time. A reader is for one pass over the rows.</summary>
internal sealed class TemplateReader(SuiteTemplateStep step, SuiteTemplate template, IReadOnlyList<(TemplateColumn Column, int Index)> columns, DateOnly today)
{
    private const int ShownCharacters = 60;

    private readonly TemplateRow _row = new(template);
    private readonly Dictionary<UInt128, long> _seen = [];
    private readonly Dictionary<string, Dictionary<string, TemplateWord>> _words = columns
        .Where(c => c.Column.Field.Kind == TemplateFieldKind.Choice)
        .ToDictionary(c => c.Column.Field.Key, c => Words(c.Column.Field));

    /// <summary>The row in the table that the template gets. The headings are row 1.</summary>
    public long Number { get; private set; } = 1;

    /// <summary>The mistakes of the latest row.</summary>
    public IEnumerable<TemplateProblem> Problems(string[] source) => _row.Problems.Select(p => new TemplateProblem(
        Number,
        p.Field.Heading(step.Language),
        Shown(columns.Where(c => c.Column.Field == p.Field).Select(c => Raw(source, c)).FirstOrDefault(string.Empty)),
        p.Problem));

    /// <summary>The row for the file, or null if it is empty or has mistakes. An empty row has no mistakes.</summary>
    public string[]? Read(string[] source)
    {
        Number++;
        _row.Clear();
        // A row that has data only in columns that are not used is not empty: the user has to know that it cannot be read.
        if (source.All(string.IsNullOrWhiteSpace))
        {
            return null;
        }
        var result = new string[columns.Count];
        for (var i = 0; i < columns.Count; i++)
        {
            result[i] = Value(columns[i].Column.Field, Raw(source, columns[i]));
        }
        foreach (var group in template.OneOf.Where(g => g.All(_row.IsEmpty)))
        {
            // The first column of the group that the file has.
            var key = group.FirstOrDefault(k => columns.Any(c => c.Column.Field.Key == k), group[0]);
            if (!_row.HasProblem(key))
            {
                _row.Fail(key, new UserMessage("templateRequired"));
            }
        }
        template.Rules?.Invoke(_row);
        if (_row.Problems.Count > 0)
        {
            return null;
        }
        if (template.Unique?.Invoke(_row) is { } unique)
        {
            var hash = XxHash128.HashToUInt128(MemoryMarshal.AsBytes(unique.Value.AsSpan()));
            if (!_seen.TryAdd(hash, Number))
            {
                _row.Fail(unique.Field, new UserMessage("templateDuplicate", _seen[hash]));
                return null;
            }
        }
        return result;
    }

    /// <summary>The cell, or the value for empty cells.</summary>
    private static string Raw(string[] source, (TemplateColumn Column, int Index) column)
    {
        var cell = column.Index < 0 ? string.Empty : source[column.Index].Trim();
        return cell.Length == 0 ? column.Column.Value?.Trim() ?? string.Empty : cell;
    }

    private static string Shown(string value)
    {
        var line = new string(value.Take(ShownCharacters).Select(c => char.IsControl(c) ? ' ' : c).ToArray());
        return value.Length > ShownCharacters ? line + "…" : line;
    }

    private string Value(TemplateField field, string raw)
    {
        if (raw.Length == 0)
        {
            if (field.Required || field.RequiredWhenPresent)
            {
                _row.Fail(field.Key, new UserMessage("templateRequired"));
            }
            return string.Empty;
        }
        (object? value, string text, UserMessage? problem) = field.Kind switch
        {
            TemplateFieldKind.Date => Date(field, raw),
            TemplateFieldKind.Number => Decimal(field, raw),
            TemplateFieldKind.Choice => Word(field, raw),
            TemplateFieldKind.Codes => Codes(field, raw),
            _ => Text(field, raw),
        };
        _row.Set(field.Key, problem is null ? value : null);
        if (problem is not null)
        {
            _row.Fail(field.Key, problem);
        }
        return text;
    }

    private (object?, string, UserMessage?) Date(TemplateField field, string raw)
    {
        var (value, problem) = TemplateValues.Date(raw, field, step.Dates, today);
        return (value, value is { } day ? TemplateValues.Write(day) : string.Empty, problem);
    }

    private (object?, string, UserMessage?) Decimal(TemplateField field, string raw)
    {
        var (value, problem) = TemplateValues.Number(raw, field, step.Numbers);
        return (value, value is { } number ? TemplateValues.Write(number, field, step.Language) : string.Empty, problem);
    }

    private (object?, string, UserMessage?) Word(TemplateField field, string raw)
    {
        var words = _words[field.Key];
        return words.TryGetValue(raw, out var word) || words.TryGetValue(TemplateValues.Plain(raw), out word)
            ? (word, word.Text(step.Language), null)
            : (null, string.Empty, new UserMessage("templateWord", string.Join(", ", field.Words.Select(w => w.Text(step.Language)))));
    }

    private static (object?, string, UserMessage?) Codes(TemplateField field, string raw)
    {
        var codes = raw.Split(['|', ' ', ',', ';', '\n', '\r', '\t', '\u00a0'], StringSplitOptions.RemoveEmptyEntries).Distinct().ToArray();
        // A decimal comma would split the number, so the whole cell is looked at first.
        var problem = TemplateValues.IsScientific(raw) || codes.Any(TemplateValues.IsScientific) ? new UserMessage("templateScientific")
            : codes.Any(c => c.Any(char.IsControl)) ? new UserMessage("templateControl")
            : codes.Length > field.MaxCodes || codes.Any(c => c.Length > field.MaxLength) ? new UserMessage("templateCodes", field.MaxCodes, field.MaxLength)
            : null;
        var text = string.Join("|", codes);
        return (text, text, problem);
    }

    private static (object?, string, UserMessage?) Text(TemplateField field, string raw)
    {
        var text = field.LineBreaks ? raw : raw.ReplaceLineEndings(" ").Replace('\t', ' ');
        var problem = text.Any(c => char.IsControl(c) && !(field.LineBreaks && c is '\n' or '\r' or '\t')) ? new UserMessage("templateControl")
            : text.Length > field.MaxLength ? new UserMessage("templateTooLong", field.MaxLength)
            : field.IsCode && TemplateValues.IsScientific(text) ? new UserMessage("templateScientific")
            : field.Check?.Invoke(text);
        return (text, text, problem);
    }

    private static Dictionary<string, TemplateWord> Words(TemplateField field)
    {
        var words = new Dictionary<string, TemplateWord>(StringComparer.Ordinal);
        foreach (var word in field.Words)
        {
            foreach (var text in new[] { word.English, word.Finnish }.Concat(word.Others))
            {
                // "+" and "-" have no letters.
                var plain = TemplateValues.Plain(text);
                words[plain.Length == 0 ? text : plain] = word;
            }
        }
        return words;
    }
}
