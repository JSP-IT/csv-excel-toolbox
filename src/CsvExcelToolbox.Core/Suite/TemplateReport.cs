using System.Globalization;
using CsvExcelToolbox.Core.Export;
using CsvExcelToolbox.Core.Formats;
using CsvExcelToolbox.Core.Localization;

namespace CsvExcelToolbox.Core.Suite;

/// <summary>A mistake in one cell.</summary>
/// <param name="Row">The row in the table that the template gets, where the headings are row 1, as in a spreadsheet.</param>
/// <param name="Column">The column of the template, with the heading it has in the file.</param>
/// <param name="Value">The start of the value in the source.</param>
/// <param name="Problem">What is wrong.</param>
public sealed record TemplateProblem(long Row, string Column, string Value, UserMessage Problem)
{
    /// <summary>The whole mistake as one message.</summary>
    public UserMessage Message => Value.Length == 0
        ? new UserMessage("templateProblem", Row, Column, Problem)
        : new UserMessage("templateProblemValue", Row, Column, Value, Problem);
}

/// <summary>Where a column of the template gets its values.</summary>
/// <param name="Field">The column of the template.</param>
/// <param name="Source">The column of the source, or null.</param>
/// <param name="Value">The value for empty cells, or null.</param>
public sealed record TemplateColumn(TemplateField Field, string? Source, string? Value);

/// <summary>What a template found in the source: the columns, the rows that are ready and the mistakes.</summary>
public sealed record TemplateReport(SuiteTemplate Template, string Language)
{
    /// <summary>The most mistakes that are kept. <see cref="ProblemCount"/> has all of them.</summary>
    public const int MaxProblems = 10_000;

    public IReadOnlyList<TemplateColumn> Columns { get; init; } = [];

    /// <summary>Columns of the source that no column of the template uses.</summary>
    public IReadOnlyList<string> UnusedColumns { get; init; } = [];

    public long ReadyRows { get; init; }

    public long RowsWithProblems { get; init; }

    /// <summary>Rows where every used cell is empty. They are left out.</summary>
    public long EmptyRows { get; init; }

    public IReadOnlyList<TemplateProblem> Problems { get; init; } = [];

    public long ProblemCount { get; init; }

    /// <summary>
    /// Writes the mistakes as a CSV file for the person who corrects them. An existing file is not replaced unless
    /// <paramref name="replaceExisting"/> is true.
    /// </summary>
    public void Save(string path, Texts texts, bool replaceExisting)
    {
        var target = Path.GetFullPath(path);
        var temp = Path.Combine(Path.GetDirectoryName(target) ?? string.Empty, $".{Path.GetFileName(target)}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new CsvTableWriter(stream, SuiteTemplate.Csv(texts.Language)))
            {
                writer.WriteHeader([texts["report.row"], texts["report.column"], texts["report.value"], texts["report.problem"]]);
                foreach (var problem in Problems)
                {
                    writer.WriteRow([problem.Row.ToString(CultureInfo.InvariantCulture), problem.Column, problem.Value, texts.Format(problem.Problem)]);
                }
                if (ProblemCount > Problems.Count)
                {
                    writer.WriteRow([string.Empty, string.Empty, string.Empty, texts.Format("report.more", ProblemCount - Problems.Count)]);
                }
                writer.Complete();
            }
            File.Move(temp, target, replaceExisting);
        }
        finally
        {
            PreparedExport.TryDelete(temp);
        }
    }
}
