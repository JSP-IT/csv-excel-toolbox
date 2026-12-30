using CsvExcelToolbox.Core.Localization;
using CsvExcelToolbox.Core.Transforms;

namespace CsvExcelToolbox.Core.Suite;

/// <summary>
/// Makes the file that another Business Suite app imports: chooses and names the columns, writes dates, numbers and
/// words as the app reads them, and checks every value against the limits of the app. Always the last step.
/// </summary>
public sealed record SuiteTemplateStep : Step
{
    /// <summary>The <see cref="SuiteTemplate.Id"/> of the template.</summary>
    public string Template { get; init; } = string.Empty;

    /// <summary>The language of the file, "en" or "fi": its headings, words, delimiter and decimal separator.</summary>
    public string Language { get; init; } = "en";

    /// <summary>
    /// The column of the source for each column of the template, by <see cref="TemplateField.Key"/>. Empty for none.
    /// The ones that are not here are found by their headings.
    /// </summary>
    public IReadOnlyDictionary<string, string> Columns { get; init; } = new Dictionary<string, string>();

    /// <summary>Values for empty cells and for columns that the source does not have, by <see cref="TemplateField.Key"/>.</summary>
    public IReadOnlyDictionary<string, string> Values { get; init; } = new Dictionary<string, string>();

    public TemplateNumbers Numbers { get; init; }

    public TemplateDates Dates { get; init; }

    /// <summary>Rows with mistakes are left out. Otherwise one mistake is enough to prevent the export.</summary>
    public bool LeaveOutInvalidRows { get; init; }

    internal override void Validate() => _ = Known();

    private SuiteTemplate Known()
    {
        var template = SuiteTemplates.Find(Template) ?? throw new ToolboxException("templateUnknown", Template);
        if (!Texts.Languages.Contains(Language))
        {
            throw new ToolboxException("templateLanguage", Language);
        }
        foreach (var key in Columns.Keys.Concat(Values.Keys).Where(k => template.Find(k) is null))
        {
            throw new ToolboxException("templateField", key);
        }
        return template;
    }

    /// <summary>Which columns of the source the template uses. For showing the choices before the step runs.</summary>
    public IReadOnlyList<TemplateColumn> Match(IReadOnlyList<string> columns)
    {
        var template = Known();
        var taken = new HashSet<string>(Columns.Values, StringComparer.Ordinal);
        var found = new Dictionary<string, string>();
        // The names of the app itself come before the other names.
        foreach (var names in new Func<TemplateField, IEnumerable<string>>[] { f => [f.English, f.Finnish], f => f.Aliases })
        {
            foreach (var field in template.Fields.Where(f => !Columns.ContainsKey(f.Key) && !found.ContainsKey(f.Key)))
            {
                var plain = names(field).Select(TemplateValues.Plain).ToHashSet(StringComparer.Ordinal);
                if (columns.FirstOrDefault(c => !taken.Contains(c) && plain.Contains(TemplateValues.Plain(c))) is { } column)
                {
                    found[field.Key] = column;
                    taken.Add(column);
                }
            }
        }
        return template.Fields.Select(f => new TemplateColumn(
            f,
            Columns.TryGetValue(f.Key, out var chosen) ? (chosen.Length == 0 ? null : chosen) : found.GetValueOrDefault(f.Key),
            Values.TryGetValue(f.Key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null)).ToArray();
    }

    internal override BoundStep Bind(IReadOnlyList<string> columns, Func<IEnumerable<string[]>> input, StepContext context)
    {
        var template = Known();
        // Only the columns that have something are written: a missing column means "leave as it is" to some of the apps.
        var used = Match(columns)
            .Where(c => c.Source is not null || c.Value is not null)
            .Select(c => (Column: c, Index: c.Source is null ? -1 : ColumnLookup.Require(columns, c.Source)))
            .ToArray();
        RequireColumns(template, used.Select(c => c.Column.Field.Key).ToHashSet());

        TemplateReader Reader() => new(this, template, used, context.Today);

        var report = Check(template, columns, used, Reader(), input(), context.CancellationToken);
        var warnings = new List<UserMessage>();
        if (report.UnusedColumns.Count > 0)
        {
            warnings.Add(new UserMessage("templateUnused", string.Join(", ", report.UnusedColumns)));
        }
        if (LeaveOutInvalidRows && report.RowsWithProblems > 0)
        {
            warnings.Add(new UserMessage("templateLeftOut", report.RowsWithProblems));
        }
        if (report.ReadyRows > template.MaxRows)
        {
            warnings.Add(new UserMessage("templateManyRows", report.ReadyRows, template.MaxRows));
        }
        var error = report.RowsWithProblems > 0 && !LeaveOutInvalidRows
            ? new UserMessage("templateRefused", report.RowsWithProblems, report.RowsWithProblems + report.ReadyRows)
            : report.ReadyRows == 0 ? new UserMessage("templateNoRows") : null;

        IEnumerable<string[]> Rows(IEnumerable<string[]> rows)
        {
            var reader = Reader();
            return rows.Select(reader.Read).OfType<string[]>();
        }

        return new BoundStep(used.Select(c => c.Column.Field.Heading(Language)).ToArray(), Rows, warnings) { Error = error, Report = report };
    }

    private void RequireColumns(SuiteTemplate template, HashSet<string> present)
    {
        foreach (var field in template.Fields.Where(f => f.Required && !present.Contains(f.Key)))
        {
            throw new ToolboxException("templateColumnRequired", field.Heading(Language));
        }
        foreach (var group in template.OneOf.Where(g => !g.Any(present.Contains)))
        {
            throw new ToolboxException("templateColumnOneOf", string.Join(", ", group.Select(k => template.Find(k)!.Heading(Language))));
        }
    }

    private TemplateReport Check(
        SuiteTemplate template, IReadOnlyList<string> columns, (TemplateColumn Column, int Index)[] used, TemplateReader reader, IEnumerable<string[]> rows, CancellationToken cancellationToken)
    {
        var problems = new List<TemplateProblem>();
        long ready = 0, invalid = 0, empty = 0, count = 0;
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (reader.Read(row) is not null)
            {
                ready++;
                continue;
            }
            var before = count;
            foreach (var problem in reader.Problems(row))
            {
                count++;
                if (problems.Count < TemplateReport.MaxProblems)
                {
                    problems.Add(problem);
                }
            }
            if (count == before)
            {
                empty++;
            }
            else
            {
                invalid++;
            }
        }
        var sources = used.Select(c => c.Column.Source).OfType<string>().ToHashSet(StringComparer.Ordinal);
        return new TemplateReport(template, Language)
        {
            Columns = used.Select(c => c.Column).ToArray(),
            UnusedColumns = columns.Where(c => !sources.Contains(c)).ToArray(),
            ReadyRows = ready,
            RowsWithProblems = invalid,
            EmptyRows = empty,
            Problems = problems,
            ProblemCount = count,
        };
    }
}
