using System.Globalization;
using System.Text.Json.Serialization;
using CsvExcelToolbox.Core.Suite;

namespace CsvExcelToolbox.Core.Transforms;

/// <summary>
/// One transformation. Steps are plain data, so they can be saved in presets; <see cref="Bind"/> checks them against
/// the columns they receive and prepares the work.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(TrimStep), "trim")]
[JsonDerivedType(typeof(FindReplaceStep), "findReplace")]
[JsonDerivedType(typeof(RemoveEmptyRowsStep), "removeEmptyRows")]
[JsonDerivedType(typeof(RemoveEmptyColumnsStep), "removeEmptyColumns")]
[JsonDerivedType(typeof(RemoveDuplicatesStep), "removeDuplicates")]
[JsonDerivedType(typeof(ColumnsStep), "columns")]
[JsonDerivedType(typeof(FilterStep), "filter")]
[JsonDerivedType(typeof(SortStep), "sort")]
[JsonDerivedType(typeof(SuiteTemplateStep), "suiteTemplate")]
public abstract record Step
{
    /// <summary>Disabled steps are kept in the list but skipped.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>
    /// Checks the step against the columns it receives and returns the prepared work. Steps that need to see all
    /// rows first (such as removing empty columns) read <paramref name="input"/> here.
    /// </summary>
    /// <exception cref="ToolboxException">The step cannot run, for example because a column is missing.</exception>
    internal abstract BoundStep Bind(IReadOnlyList<string> columns, Func<IEnumerable<string[]>> input, StepContext context);

    /// <summary>Checks the values of the step itself, for example before saving a preset.</summary>
    internal virtual void Validate()
    {
    }
}

/// <summary>What steps need besides the rows.</summary>
public sealed record StepContext(CultureInfo Culture, CancellationToken CancellationToken)
{
    /// <summary>Folder for the temporary files of sorting large tables. Null for the system temporary folder.</summary>
    public string? TempFolder { get; init; }

    /// <summary>The last day that a template accepts for something that has happened.</summary>
    public DateOnly Today { get; init; } = DateOnly.FromDateTime(DateTime.Today);

    /// <summary>The most rows sorted in memory at once.</summary>
    internal int SortChunkRows { get; init; } = 250_000;

    /// <summary>The most characters sorted in memory at once (about 128 MB).</summary>
    internal long SortChunkCharacters { get; init; } = 64L * 1024 * 1024;
}

/// <summary>A step ready to run.</summary>
internal sealed class BoundStep(IReadOnlyList<string> columns, Func<IEnumerable<string[]>, IEnumerable<string[]>> apply, IReadOnlyList<UserMessage>? warnings = null)
{
    public IReadOnlyList<string> Columns { get; } = columns;

    public IReadOnlyList<UserMessage> Warnings { get; } = warnings ?? [];

    /// <summary>Why the result must not be exported, although the step can show it.</summary>
    public UserMessage? Error { get; init; }

    /// <summary>What a template found in the rows.</summary>
    public TemplateReport? Report { get; init; }

    public IEnumerable<string[]> Apply(IEnumerable<string[]> rows) => apply(rows);
}

internal static class ColumnLookup
{
    /// <summary>The index of a column, or an error naming the missing column.</summary>
    public static int Require(IReadOnlyList<string> columns, string name)
    {
        for (var i = 0; i < columns.Count; i++)
        {
            if (string.Equals(columns[i], name, StringComparison.Ordinal))
            {
                return i;
            }
        }
        throw new ToolboxException("columnMissing", name);
    }

    /// <summary>The indexes of the named columns, or of all columns when the list is empty.</summary>
    public static int[] RequireAll(IReadOnlyList<string> columns, IReadOnlyList<string>? names) =>
        names is null || names.Count == 0 ? Enumerable.Range(0, columns.Count).ToArray() : names.Select(n => Require(columns, n)).ToArray();
}
