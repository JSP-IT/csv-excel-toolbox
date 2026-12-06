using System.Globalization;

namespace CsvExcelToolbox.Core.Data;

/// <summary>
/// Rows of a table that can be read from the start as many times as needed. Sources read their file again on every
/// pass instead of keeping all rows in memory, so large files use little memory.
/// </summary>
public interface ITableSource
{
    /// <summary>The unique column names. Every row has exactly this many cells.</summary>
    IReadOnlyList<string> Columns { get; }

    /// <summary>The number of data rows, without the header row.</summary>
    long RowCount { get; }

    /// <summary>The first rows, for showing the original data.</summary>
    IReadOnlyList<string[]> Preview { get; }

    /// <summary>Problems found while reading, such as malformed quotes or formulas without a saved value.</summary>
    IReadOnlyList<UserMessage> Warnings { get; }

    /// <summary>The files this source reads. They are never written to without the user's confirmation.</summary>
    IReadOnlyList<string> Files { get; }

    /// <summary>Reads all rows from the start.</summary>
    IEnumerable<string[]> ReadRows(CancellationToken cancellationToken);
}

/// <summary>Column names: unique, never empty.</summary>
public static class ColumnNames
{
    /// <summary>The name of a column without a heading, counted from 1. Kept in English so presets work in every language.</summary>
    public static string Generated(int index) => string.Create(CultureInfo.InvariantCulture, $"Column {index + 1}");

    /// <summary>
    /// Makes headings usable as column names: empty headings get a generated name and repeated ones a number,
    /// for example "Amount (2)".
    /// </summary>
    public static IReadOnlyList<string> MakeUnique(IReadOnlyList<string?> headings, int count)
    {
        var names = new string[count];
        var used = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < count; i++)
        {
            var heading = i < headings.Count ? headings[i]?.Trim() : null;
            var name = string.IsNullOrEmpty(heading) ? Generated(i) : heading;
            var candidate = name;
            for (var n = 2; !used.Add(candidate); n++)
            {
                candidate = string.Create(CultureInfo.InvariantCulture, $"{name} ({n})");
            }
            names[i] = candidate;
        }
        return names;
    }

    /// <summary>Generated names for a table without headings.</summary>
    public static IReadOnlyList<string> Generate(int count) => Enumerable.Range(0, count).Select(Generated).ToArray();
}

/// <summary>Rows that fit the columns: short rows are padded with empty cells and long rows cut.</summary>
internal static class Rows
{
    public static string[] Fit(string[] row, int width)
    {
        if (row.Length == width)
        {
            return row;
        }
        var fitted = new string[width];
        Array.Copy(row, fitted, Math.Min(row.Length, width));
        for (var i = row.Length; i < width; i++)
        {
            fitted[i] = string.Empty;
        }
        return fitted;
    }
}
