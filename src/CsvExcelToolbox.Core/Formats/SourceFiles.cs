using CsvExcelToolbox.Core.Data;

namespace CsvExcelToolbox.Core.Formats;

/// <summary>Which files can be opened, and how several of them become one table.</summary>
public static class SourceFiles
{
    /// <summary>The most files opened together.</summary>
    public const int MaxFiles = 100;

    public static bool IsExcel(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".xlsx" or ".xlsm";

    public static bool IsSupported(string path) =>
        IsExcel(path) || Path.GetExtension(path).ToLowerInvariant() is ".csv" or ".tsv" or ".txt";

    /// <summary>One file as it is, or several files merged by column name.</summary>
    /// <param name="tables">The opened files with their names.</param>
    /// <param name="sourceColumn">A column to add for the name of the file each row came from, or null.</param>
    public static ITableSource Combine(IReadOnlyList<(ITableSource Source, string Name)> tables, string? sourceColumn) =>
        tables.Count == 1 && sourceColumn is null ? tables[0].Source : new MergedSource(tables, sourceColumn);
}
