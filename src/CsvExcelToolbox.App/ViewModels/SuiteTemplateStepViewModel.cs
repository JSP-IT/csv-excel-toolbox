using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CsvExcelToolbox.App.Localization;
using CsvExcelToolbox.Core.Suite;
using CsvExcelToolbox.Core.Transforms;

namespace CsvExcelToolbox.App.ViewModels;

/// <summary>A column of the source in the list of choices. No column means that the column of the template is not used.</summary>
public sealed record SourceOption(string? Column, string Label);

/// <summary>One column of a template: where its values come from.</summary>
public sealed partial class TemplateFieldViewModel(TemplateField field) : ObservableObject
{
    public TemplateField Field { get; } = field;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SourceName), nameof(ValueName))]
    public partial string Heading { get; set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<SourceOption> Options { get; set; } = [];

    /// <summary>The chosen option. Null only while the list of options changes.</summary>
    [ObservableProperty]
    public partial SourceOption? Source { get; set; }

    /// <summary>The value for empty cells.</summary>
    [ObservableProperty]
    public partial string Value { get; set; } = string.Empty;

    public bool IsRequired => Field.Required;

    /// <summary>The names of the controls for screen readers.</summary>
    public string SourceName => Loc.Instance.Format("template.source", Heading);

    public string ValueName => Loc.Instance.Format("template.valueOf", Heading);

    internal void RefreshTexts()
    {
        OnPropertyChanged(nameof(SourceName));
        OnPropertyChanged(nameof(ValueName));
    }
}

/// <summary>The settings of a Business Suite template and what it found in the rows.</summary>
public sealed partial class SuiteTemplateStepViewModel : StepViewModel
{
    /// <summary>How many mistakes are shown. All of them can be saved to a file.</summary>
    public const int ShownProblems = 100;

    /// <summary>The columns the user or a preset has chosen, by the key of the field; empty for none. The others are found by their headings.</summary>
    private readonly Dictionary<string, string> _chosen = [];
    private bool _syncing;

    public SuiteTemplateStepViewModel()
        : base("suiteTemplate")
    {
        FileLanguage = Choices.Find(Choices.Languages, Loc.Instance.Language);
        CreateFields();
        Loc.Instance.LanguageChanged += (_, _) =>
        {
            Sync();
            foreach (var field in Fields)
            {
                field.RefreshTexts();
            }
            ShowReport();
        };
    }

    public ObservableCollection<TemplateFieldViewModel> Fields { get; } = [];

    [ObservableProperty]
    public partial Choice<string> Template { get; set; } = Choices.SuiteTemplates[0];

    [ObservableProperty]
    public partial Choice<string> FileLanguage { get; set; }

    [ObservableProperty]
    public partial Choice<TemplateNumbers> Numbers { get; set; } = Choices.TemplateNumbers[0];

    [ObservableProperty]
    public partial Choice<TemplateDates> Dates { get; set; } = Choices.TemplateDates[0];

    [ObservableProperty]
    public partial bool LeaveOut { get; set; }

    /// <summary>What the template found in the rows, or null when it could not run.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReport), nameof(HasProblems))]
    public partial TemplateReport? Report { get; set; }

    [ObservableProperty]
    public partial string ReportText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial IReadOnlyList<string> Problems { get; set; } = [];

    public bool HasReport => Report is not null;

    public bool HasProblems => Report is { ProblemCount: > 0 };

    public string Note => Loc.Instance.Format(Definition.Note);

    public override string Summary => Loc.Instance.Format("summary.suiteTemplate", Template.Label, FileLanguage.Label);

    private SuiteTemplate Definition => SuiteTemplates.Find(Template.Value)!;

    internal static SuiteTemplateStepViewModel From(SuiteTemplateStep step)
    {
        var vm = new SuiteTemplateStepViewModel
        {
            Template = Choices.Find(Choices.SuiteTemplates, step.Template),
            FileLanguage = Choices.Find(Choices.Languages, step.Language),
            Numbers = Choices.Find(Choices.TemplateNumbers, step.Numbers),
            Dates = Choices.Find(Choices.TemplateDates, step.Dates),
            LeaveOut = step.LeaveOutInvalidRows,
        };
        foreach (var (key, column) in step.Columns)
        {
            vm._chosen[key] = column;
        }
        foreach (var field in vm.Fields)
        {
            field.Value = step.Values.GetValueOrDefault(field.Field.Key, string.Empty);
        }
        vm.Sync();
        return vm;
    }

    protected override void OnAvailableColumnsChanged() => Sync();

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(Template) when Fields.Count > 0:
                _chosen.Clear();
                CreateFields();
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(Note)));
                break;
            case nameof(FileLanguage) when Fields.Count > 0:
                Sync();
                break;
            case nameof(Report):
                ShowReport();
                break;
        }
        base.OnPropertyChanged(e);
    }

    private void CreateFields()
    {
        Fields.Clear();
        foreach (var field in Definition.Fields)
        {
            var vm = new TemplateFieldViewModel(field);
            vm.PropertyChanged += OnFieldChanged;
            Fields.Add(vm);
        }
        Sync();
    }

    private void OnFieldChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_syncing || sender is not TemplateFieldViewModel field)
        {
            return;
        }
        if (e.PropertyName == nameof(TemplateFieldViewModel.Source) && field.Source is { } source)
        {
            _chosen[field.Field.Key] = source.Column ?? string.Empty;
            // A column that was found for another field by its heading may now be taken.
            Sync();
            RaiseChanged();
        }
        else if (e.PropertyName == nameof(TemplateFieldViewModel.Value))
        {
            RaiseChanged();
        }
    }

    /// <summary>Shows the columns of the source and which of them each field uses.</summary>
    private void Sync()
    {
        _syncing = true;
        try
        {
            var none = new SourceOption(null, Loc.Instance["template.none"]);
            foreach (var column in Settings().Match(AvailableColumns))
            {
                var field = Fields.First(f => f.Field.Key == column.Field.Key);
                field.Heading = column.Field.Heading(FileLanguage.Value);
                SourceOption[] options = [none, .. AvailableColumns.Select(c => new SourceOption(c, c))];
                if (column.Source is { } missing && !AvailableColumns.Contains(missing))
                {
                    options = [.. options, new SourceOption(missing, $"{missing} ({Loc.Instance["field.missing"]})")];
                }
                if (!field.Options.SequenceEqual(options))
                {
                    field.Options = options;
                }
                field.Source = field.Options.First(o => o.Column == column.Source);
            }
        }
        finally
        {
            _syncing = false;
        }
    }

    private void ShowReport()
    {
        var loc = Loc.Instance;
        Problems = Report?.Problems.Take(ShownProblems).Select(p => loc.Format(p.Message)).ToArray() ?? [];
        if (Report is not { } report)
        {
            ReportText = string.Empty;
            return;
        }
        var lines = new List<string> { loc.Format("template.ready", report.ReadyRows) };
        if (report.RowsWithProblems > 0)
        {
            lines.Add(loc.Format("template.mistakes", report.RowsWithProblems, report.ProblemCount));
        }
        if (report.EmptyRows > 0)
        {
            lines.Add(loc.Format("template.empty", report.EmptyRows));
        }
        if (report.ProblemCount > ShownProblems)
        {
            lines.Add(loc.Format("template.more", ShownProblems));
        }
        ReportText = string.Join("\n", lines);
    }

    private SuiteTemplateStep Settings() => new()
    {
        Enabled = Enabled,
        Template = Template.Value,
        Language = FileLanguage.Value,
        Columns = new Dictionary<string, string>(_chosen),
        Values = Fields.Where(f => !string.IsNullOrWhiteSpace(f.Value)).ToDictionary(f => f.Field.Key, f => f.Value.Trim()),
        Numbers = Numbers.Value,
        Dates = Dates.Value,
        LeaveOutInvalidRows = LeaveOut,
    };

    public override Step ToStep() => Settings();
}
