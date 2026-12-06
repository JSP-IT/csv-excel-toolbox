using CsvExcelToolbox.Core.Data;

namespace CsvExcelToolbox.Core.Formats;

/// <summary>
/// Several tables one after another. Columns are matched by name: the result has every column of every file, in
/// the order they first appear, and cells a file does not have are empty. Optionally a column tells which file each
/// row came from.
/// </summary>
public sealed class MergedSource : ITableSource
{
    private const int PreviewRows = 1000;

    private readonly IReadOnlyList<(ITableSource Source, string Name)> _parts;
    private readonly int[][] _maps;
    private readonly bool _addSourceColumn;

    public MergedSource(IReadOnlyList<(ITableSource Source, string Name)> parts, string? sourceColumn)
    {
        if (parts.Count == 0)
        {
            throw new ArgumentException("At least one source is needed.", nameof(parts));
        }
        _parts = parts;
        _addSourceColumn = !string.IsNullOrWhiteSpace(sourceColumn);
        var columns = new List<string>();
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        if (_addSourceColumn)
        {
            columns.Add(sourceColumn!.Trim());
            index[columns[0]] = 0;
        }
        _maps = new int[parts.Count][];
        for (var p = 0; p < parts.Count; p++)
        {
            var map = new int[parts[p].Source.Columns.Count];
            for (var c = 0; c < map.Length; c++)
            {
                var name = parts[p].Source.Columns[c];
                if (!index.TryGetValue(name, out var target))
                {
                    target = columns.Count;
                    columns.Add(name);
                    index[name] = target;
                }
                map[c] = target;
            }
            _maps[p] = map;
        }
        if (columns.Count > CsvSource.MaxColumns)
        {
            throw new ToolboxException("tooManyColumns", CsvSource.MaxColumns);
        }
        Columns = columns;
        RowCount = parts.Sum(p => p.Source.RowCount);
        Preview = parts.SelectMany((p, i) => p.Source.Preview.Select(r => Map(r, i))).Take(PreviewRows).ToArray();
        Warnings = parts.SelectMany(p => p.Source.Warnings).ToArray();
        Files = parts.SelectMany(p => p.Source.Files).Distinct(StringComparer.Ordinal).ToArray();
    }

    public IReadOnlyList<string> Columns { get; }

    public long RowCount { get; }

    public IReadOnlyList<string[]> Preview { get; }

    public IReadOnlyList<UserMessage> Warnings { get; }

    public IReadOnlyList<string> Files { get; }

    public IEnumerable<string[]> ReadRows(CancellationToken cancellationToken)
    {
        for (var i = 0; i < _parts.Count; i++)
        {
            foreach (var row in _parts[i].Source.ReadRows(cancellationToken))
            {
                yield return Map(row, i);
            }
        }
    }

    private string[] Map(string[] row, int part)
    {
        var result = new string[Columns.Count];
        Array.Fill(result, string.Empty);
        if (_addSourceColumn)
        {
            result[0] = _parts[part].Name;
        }
        var map = _maps[part];
        for (var c = 0; c < map.Length && c < row.Length; c++)
        {
            result[map[c]] = row[c];
        }
        return result;
    }
}

/// <summary>Rows already in memory, used for tests and for the result of transformations.</summary>
public sealed class MemorySource(IReadOnlyList<string> columns, IReadOnlyList<string[]> rows) : ITableSource
{
    public IReadOnlyList<string> Columns { get; } = columns;

    public long RowCount => rows.Count;

    public IReadOnlyList<string[]> Preview => rows;

    public IReadOnlyList<UserMessage> Warnings => [];

    public IReadOnlyList<string> Files => [];

    public IEnumerable<string[]> ReadRows(CancellationToken cancellationToken)
    {
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return Rows.Fit(row, Columns.Count);
        }
    }
}
