using CsvExcelToolbox.Core.Data;
using CsvExcelToolbox.Core.Suite;

namespace CsvExcelToolbox.Core.Transforms;

/// <summary>What happened to one step when the pipeline was built.</summary>
/// <param name="Index">The position of the step in the list.</param>
/// <param name="Error">
/// Why the step cannot run; the step is then skipped. A template whose rows have mistakes also has an error, but it
/// runs, so that the rows that are ready can be seen. Null when all is well.
/// </param>
/// <param name="Warnings">Things to know, for example columns of a preset that this file does not have.</param>
/// <param name="Columns">The columns after the step.</param>
public sealed record StepOutcome(int Index, UserMessage? Error, IReadOnlyList<UserMessage> Warnings, IReadOnlyList<string> Columns)
{
    /// <summary>What a template found in the rows. Null for other steps, and for a template that cannot run.</summary>
    public TemplateReport? Report { get; init; }
}

/// <summary>
/// Steps applied to a source. Rows flow through the steps one at a time, so the pipeline reads the source file as it
/// goes instead of loading it; only sorting and removing duplicates need to remember more, and they do so in
/// bounded memory.
/// </summary>
public sealed class Pipeline
{
    private readonly Func<IEnumerable<string[]>> _rows;

    private Pipeline(IReadOnlyList<string> columns, Func<IEnumerable<string[]>> rows, IReadOnlyList<StepOutcome> outcomes, TemplateOutput? template)
    {
        Template = template;
        Columns = columns;
        _rows = rows;
        Outcomes = outcomes;
    }

    /// <summary>The columns of the result.</summary>
    public IReadOnlyList<string> Columns { get; }

    /// <summary>One outcome for each step, in order. Disabled steps have no outcome.</summary>
    public IReadOnlyList<StepOutcome> Outcomes { get; }

    /// <summary>The template whose file the result is, or null. The template decides how the file is written.</summary>
    public TemplateOutput? Template { get; }

    /// <summary>What the template found in the rows, or null.</summary>
    public TemplateReport? Report => Outcomes.LastOrDefault(o => o.Report is not null)?.Report;

    /// <summary>True when a step cannot run. The result is then not what the user asked for, so it must not be exported.</summary>
    public bool HasErrors => Outcomes.Any(o => o.Error is not null);

    /// <summary>Reads the result from the start.</summary>
    public IEnumerable<string[]> ReadRows() => _rows();

    /// <summary>
    /// Prepares the steps for a source. A step that cannot run is reported in <see cref="Outcomes"/> and skipped, so
    /// the preview still shows what the other steps do.
    /// </summary>
    /// <param name="source">The table to transform.</param>
    /// <param name="steps">The steps, in order. Disabled steps are left out.</param>
    /// <param name="context">The culture for comparing values, and the cancellation token.</param>
    /// <param name="onSourceRow">Called for each row read from the source, for showing progress.</param>
    public static Pipeline Build(ITableSource source, IReadOnlyList<Step> steps, StepContext context, Action? onSourceRow = null)
    {
        IReadOnlyList<string> columns = source.Columns;
        Func<IEnumerable<string[]>> rows = () => Count(source.ReadRows(context.CancellationToken), onSourceRow);
        var outcomes = new List<StepOutcome>();
        TemplateOutput? template = null;
        for (var i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            if (!step.Enabled)
            {
                continue;
            }
            context.CancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (step is SuiteTemplateStep && steps.Skip(i + 1).Any(s => s.Enabled))
                {
                    // A later step could change what the template has checked.
                    throw new ToolboxException("templateNotLast");
                }
                var bound = step.Bind(columns, rows, context);
                var upstream = rows;
                rows = () => bound.Apply(upstream());
                columns = bound.Columns;
                outcomes.Add(new StepOutcome(i, bound.Error, bound.Warnings, columns) { Report = bound.Report });
                template = bound.Report is { } report ? new TemplateOutput(report.Template, report.Language) : null;
            }
            catch (ToolboxException e)
            {
                outcomes.Add(new StepOutcome(i, e.UserMessage, [], columns));
            }
        }
        return new Pipeline(columns, rows, outcomes, template);
    }

    private static IEnumerable<string[]> Count(IEnumerable<string[]> rows, Action? onRow)
    {
        foreach (var row in rows)
        {
            onRow?.Invoke();
            yield return row;
        }
    }

    /// <summary>The first rows of the result and the number of all rows. Reads the whole result once.</summary>
    public PipelinePreview Preview(int maxRows, CancellationToken cancellationToken)
    {
        var first = new List<string[]>();
        long total = 0;
        foreach (var row in ReadRows())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (first.Count < maxRows)
            {
                first.Add(row);
            }
            total++;
        }
        return new PipelinePreview(Columns, first, total);
    }
}

/// <summary>The first rows of a result and the total number of rows.</summary>
public sealed record PipelinePreview(IReadOnlyList<string> Columns, IReadOnlyList<string[]> Rows, long TotalRows);
