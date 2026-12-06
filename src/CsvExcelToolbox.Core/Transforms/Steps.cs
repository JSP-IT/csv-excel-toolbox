using System.IO.Hashing;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace CsvExcelToolbox.Core.Transforms;

/// <summary>Removes spaces, tabs and line breaks from the start and end of cells; optionally also repeated spaces inside them.</summary>
public sealed record TrimStep : Step
{
    /// <summary>The columns to trim; empty for all.</summary>
    public IReadOnlyList<string> Columns { get; init; } = [];

    /// <summary>Also replaces runs of whitespace inside the text with one space.</summary>
    public bool CollapseSpaces { get; init; }

    internal override BoundStep Bind(IReadOnlyList<string> columns, Func<IEnumerable<string[]>> input, StepContext context)
    {
        var indexes = ColumnLookup.RequireAll(columns, Columns);
        return new BoundStep(columns, rows => rows.Select(row =>
        {
            var result = (string[])row.Clone();
            foreach (var i in indexes)
            {
                var value = result[i].Trim();
                result[i] = CollapseSpaces ? Whitespace().Replace(value, " ") : value;
            }
            return result;
        }));
    }

    private static readonly Regex WhitespaceRegex = new(@"\s{2,}|[\t\r\n]", RegexOptions.CultureInvariant);

    private static Regex Whitespace() => WhitespaceRegex;
}

/// <summary>Replaces text in cells: anywhere in the cell, the whole cell, or with a regular expression.</summary>
public sealed record FindReplaceStep : Step
{
    /// <summary>How long one regular expression may run on one cell before the step fails, so a pathological pattern cannot hang the application.</summary>
    public static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    public string Find { get; init; } = string.Empty;

    public string Replace { get; init; } = string.Empty;

    public IReadOnlyList<string> Columns { get; init; } = [];

    public bool MatchCase { get; init; }

    /// <summary>Only cells whose whole value matches are replaced.</summary>
    public bool WholeCell { get; init; }

    /// <summary><see cref="Find"/> is a .NET regular expression and <see cref="Replace"/> may use $1 and so on.</summary>
    public bool UseRegex { get; init; }

    internal override void Validate()
    {
        if (Find.Length == 0)
        {
            throw new ToolboxException("findEmpty");
        }
        if (UseRegex)
        {
            _ = CreateRegex();
        }
    }

    internal Regex CreateRegex()
    {
        var pattern = UseRegex ? Find : Regex.Escape(Find);
        if (WholeCell)
        {
            pattern = $"^(?:{pattern})$";
        }
        try
        {
            return new Regex(pattern, (MatchCase ? RegexOptions.None : RegexOptions.IgnoreCase) | RegexOptions.CultureInvariant, RegexTimeout);
        }
        catch (ArgumentException e)
        {
            throw new ToolboxException(new UserMessage("regexInvalid", e.Message), e);
        }
    }

    internal override BoundStep Bind(IReadOnlyList<string> columns, Func<IEnumerable<string[]>> input, StepContext context)
    {
        Validate();
        var indexes = ColumnLookup.RequireAll(columns, Columns);
        var regex = CreateRegex();
        // Without a regular expression the replacement text is literal, so "$" in it stays "$".
        var replacement = UseRegex ? Replace : Replace.Replace("$", "$$", StringComparison.Ordinal);
        return new BoundStep(columns, rows => rows.Select(row =>
        {
            var result = (string[])row.Clone();
            foreach (var i in indexes)
            {
                try
                {
                    result[i] = regex.Replace(result[i], replacement);
                }
                catch (RegexMatchTimeoutException e)
                {
                    throw new ToolboxException(new UserMessage("regexTimeout"), e);
                }
            }
            return result;
        }));
    }
}

/// <summary>Removes rows where every cell is empty or only whitespace.</summary>
public sealed record RemoveEmptyRowsStep : Step
{
    internal override BoundStep Bind(IReadOnlyList<string> columns, Func<IEnumerable<string[]>> input, StepContext context) =>
        new(columns, rows => rows.Where(row => !row.All(string.IsNullOrWhiteSpace)));
}

/// <summary>Removes columns where every cell is empty or only whitespace. Reads all rows once to find them.</summary>
public sealed record RemoveEmptyColumnsStep : Step
{
    internal override BoundStep Bind(IReadOnlyList<string> columns, Func<IEnumerable<string[]>> input, StepContext context)
    {
        var used = new bool[columns.Count];
        var remaining = columns.Count;
        foreach (var row in input())
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            for (var i = 0; i < used.Length; i++)
            {
                if (!used[i] && !string.IsNullOrWhiteSpace(row[i]))
                {
                    used[i] = true;
                    remaining--;
                }
            }
            if (remaining == 0)
            {
                break;
            }
        }
        var keep = Enumerable.Range(0, columns.Count).Where(i => used[i]).ToArray();
        if (keep.Length == columns.Count)
        {
            return new BoundStep(columns, rows => rows);
        }
        return new BoundStep(keep.Select(i => columns[i]).ToArray(), rows => rows.Select(row => keep.Select(i => row[i]).ToArray()));
    }
}

/// <summary>
/// Keeps the first row of each set of duplicates. Rows are compared on the chosen columns (all by default). Each
/// distinct row is remembered as a 128-bit hash, 16 bytes, so even millions of rows fit in memory.
/// </summary>
public sealed record RemoveDuplicatesStep : Step
{
    public IReadOnlyList<string> Columns { get; init; } = [];

    public bool IgnoreCase { get; init; }

    /// <summary>Ignores spaces at the start and end of the cells when comparing.</summary>
    public bool IgnoreSurroundingSpaces { get; init; }

    internal override BoundStep Bind(IReadOnlyList<string> columns, Func<IEnumerable<string[]>> input, StepContext context)
    {
        var indexes = ColumnLookup.RequireAll(columns, Columns);
        return new BoundStep(columns, rows => Distinct(rows, indexes));
    }

    private IEnumerable<string[]> Distinct(IEnumerable<string[]> rows, int[] indexes)
    {
        var seen = new HashSet<UInt128>();
        var hash = new XxHash128();
        var length = new byte[4];
        foreach (var row in rows)
        {
            hash.Reset();
            foreach (var i in indexes)
            {
                var value = row[i];
                if (IgnoreSurroundingSpaces)
                {
                    value = value.Trim();
                }
                if (IgnoreCase)
                {
                    value = value.ToUpperInvariant();
                }
                // The length goes first, so "a" + "bc" and "ab" + "c" differ.
                BitConverter.TryWriteBytes(length, value.Length);
                hash.Append(length);
                hash.Append(MemoryMarshal.AsBytes(value.AsSpan()));
            }
            if (seen.Add(hash.GetCurrentHashAsUInt128()))
            {
                yield return row;
            }
        }
    }
}

/// <summary>One column in <see cref="ColumnsStep"/>.</summary>
public sealed record ColumnItem
{
    /// <summary>The name of the column in the input.</summary>
    public string Source { get; init; } = string.Empty;

    /// <summary>The name in the output; empty keeps the source name.</summary>
    public string Name { get; init; } = string.Empty;

    public bool Include { get; init; } = true;
}

/// <summary>
/// Renames, reorders and removes columns. The output has the included items in their order. Input columns that are
/// not in the list (for example in another file) are added at the end unless <see cref="KeepOtherColumns"/> is off.
/// Items whose column does not exist are skipped with a warning, so a preset still works with a slightly different file.
/// </summary>
public sealed record ColumnsStep : Step
{
    public IReadOnlyList<ColumnItem> Items { get; init; } = [];

    public bool KeepOtherColumns { get; init; } = true;

    internal override BoundStep Bind(IReadOnlyList<string> columns, Func<IEnumerable<string[]>> input, StepContext context)
    {
        var warnings = new List<UserMessage>();
        var picked = new List<(int Index, string Name)>();
        var mentioned = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in Items)
        {
            mentioned.Add(item.Source);
            var index = -1;
            for (var i = 0; i < columns.Count; i++)
            {
                if (string.Equals(columns[i], item.Source, StringComparison.Ordinal))
                {
                    index = i;
                    break;
                }
            }
            if (index < 0)
            {
                warnings.Add(new UserMessage("columnSkipped", item.Source));
                continue;
            }
            if (item.Include)
            {
                picked.Add((index, string.IsNullOrWhiteSpace(item.Name) ? item.Source : item.Name.Trim()));
            }
        }
        if (KeepOtherColumns)
        {
            for (var i = 0; i < columns.Count; i++)
            {
                if (!mentioned.Contains(columns[i]))
                {
                    picked.Add((i, columns[i]));
                }
            }
        }
        var names = picked.Select(p => p.Name).ToArray();
        var duplicate = names.GroupBy(n => n, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            throw new ToolboxException("columnNameTwice", duplicate.Key);
        }
        if (names.Length == 0)
        {
            throw new ToolboxException("noColumnsLeft");
        }
        var map = picked.Select(p => p.Index).ToArray();
        return new BoundStep(names, rows => rows.Select(row =>
        {
            var result = new string[map.Length];
            for (var i = 0; i < map.Length; i++)
            {
                result[i] = row[map[i]];
            }
            return result;
        }), warnings);
    }
}

public enum FilterOperator
{
    Equals,
    NotEquals,
    Contains,
    DoesNotContain,
    StartsWith,
    EndsWith,
    IsEmpty,
    IsNotEmpty,
    GreaterThan,
    GreaterOrEqual,
    LessThan,
    LessOrEqual,
    MatchesRegex,
}

/// <summary>
/// Keeps the rows whose cell in a column matches a condition. Greater and less than compare numbers as numbers and
/// dates as dates when both sides are numbers or dates, and otherwise compare text.
/// </summary>
public sealed record FilterStep : Step
{
    public string Column { get; init; } = string.Empty;

    public FilterOperator Operator { get; init; } = FilterOperator.Equals;

    public string Value { get; init; } = string.Empty;

    public bool MatchCase { get; init; }

    internal override void Validate()
    {
        if (!Enum.IsDefined(Operator))
        {
            throw new ToolboxException("filterOperatorInvalid");
        }
        if (Operator == FilterOperator.MatchesRegex)
        {
            _ = CreateRegex();
        }
    }

    private Regex CreateRegex()
    {
        try
        {
            return new Regex(Value, (MatchCase ? RegexOptions.None : RegexOptions.IgnoreCase) | RegexOptions.CultureInvariant, FindReplaceStep.RegexTimeout);
        }
        catch (ArgumentException e)
        {
            throw new ToolboxException(new UserMessage("regexInvalid", e.Message), e);
        }
    }

    internal override BoundStep Bind(IReadOnlyList<string> columns, Func<IEnumerable<string[]>> input, StepContext context)
    {
        Validate();
        var index = ColumnLookup.Require(columns, Column);
        var comparison = MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var comparer = new ValueComparer(context.Culture, SortMode.Auto, !MatchCase);
        var regex = Operator == FilterOperator.MatchesRegex ? CreateRegex() : null;
        Func<string, bool> test = Operator switch
        {
            FilterOperator.Equals => v => string.Equals(v, Value, comparison),
            FilterOperator.NotEquals => v => !string.Equals(v, Value, comparison),
            FilterOperator.Contains => v => v.Contains(Value, comparison),
            FilterOperator.DoesNotContain => v => !v.Contains(Value, comparison),
            FilterOperator.StartsWith => v => v.StartsWith(Value, comparison),
            FilterOperator.EndsWith => v => v.EndsWith(Value, comparison),
            FilterOperator.IsEmpty => string.IsNullOrWhiteSpace,
            FilterOperator.IsNotEmpty => v => !string.IsNullOrWhiteSpace(v),
            FilterOperator.GreaterThan => v => v.Length > 0 && comparer.Compare(v, Value) > 0,
            FilterOperator.GreaterOrEqual => v => v.Length > 0 && comparer.Compare(v, Value) >= 0,
            FilterOperator.LessThan => v => v.Length > 0 && comparer.Compare(v, Value) < 0,
            FilterOperator.LessOrEqual => v => v.Length > 0 && comparer.Compare(v, Value) <= 0,
            FilterOperator.MatchesRegex => v => regex!.IsMatch(v),
            _ => throw new ToolboxException("filterOperatorInvalid"),
        };
        return new BoundStep(columns, rows => rows.Where(row =>
        {
            try
            {
                return test(row[index]);
            }
            catch (RegexMatchTimeoutException e)
            {
                throw new ToolboxException(new UserMessage("regexTimeout"), e);
            }
        }));
    }
}

public enum SortMode
{
    /// <summary>Numbers as numbers, dates as dates, other text alphabetically.</summary>
    Auto,
    Text,
    Number,
    Date,
}

public sealed record SortKey
{
    public string Column { get; init; } = string.Empty;

    public bool Descending { get; init; }

    public SortMode Mode { get; init; } = SortMode.Auto;
}

/// <summary>
/// Sorts rows by one or more columns. The sort is stable: rows with equal keys keep their order. Empty cells always
/// come last. Large tables are sorted in parts on disk and merged, so sorting uses bounded memory.
/// </summary>
public sealed record SortStep : Step
{
    public IReadOnlyList<SortKey> Keys { get; init; } = [];

    internal override void Validate()
    {
        if (Keys.Count == 0)
        {
            throw new ToolboxException("sortNoKeys");
        }
        if (Keys.Any(k => !Enum.IsDefined(k.Mode)))
        {
            throw new ToolboxException("sortModeInvalid");
        }
    }

    internal override BoundStep Bind(IReadOnlyList<string> columns, Func<IEnumerable<string[]>> input, StepContext context)
    {
        Validate();
        var keys = Keys.Select(k => (Index: ColumnLookup.Require(columns, k.Column), k.Descending, Comparer: new ValueComparer(context.Culture, k.Mode, ignoreCase: true))).ToArray();
        var comparer = Comparer<string[]>.Create((a, b) =>
        {
            foreach (var (index, descending, valueComparer) in keys)
            {
                var x = a[index];
                var y = b[index];
                // Empty cells last, whatever the direction.
                var xEmpty = string.IsNullOrWhiteSpace(x);
                var yEmpty = string.IsNullOrWhiteSpace(y);
                if (xEmpty != yEmpty)
                {
                    return xEmpty ? 1 : -1;
                }
                var c = valueComparer.Compare(x, y);
                if (c != 0)
                {
                    return descending ? -c : c;
                }
            }
            return 0;
        });
        return new BoundStep(columns, rows => ExternalSorter.Sort(rows, comparer, context));
    }
}
