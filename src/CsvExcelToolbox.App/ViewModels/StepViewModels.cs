using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CsvExcelToolbox.App.Localization;
using CsvExcelToolbox.Core.Suite;
using CsvExcelToolbox.Core.Transforms;

namespace CsvExcelToolbox.App.ViewModels;

/// <summary>
/// An editable step. The fields are plain values that the user can change freely; <see cref="ToStep"/> turns them
/// into the step that runs. Every change raises <see cref="Changed"/>, which refreshes the preview.
/// </summary>
public abstract partial class StepViewModel : ObservableObject
{
    public static IReadOnlyList<string> Kinds { get; } = ["trim", "findReplace", "removeEmptyRows", "removeEmptyColumns", "removeDuplicates", "columns", "filter", "sort", "suiteTemplate"];

    private static readonly HashSet<string> NotChanges =
    [
        nameof(Error), nameof(Warnings), nameof(Summary), nameof(Title), nameof(AvailableColumns), nameof(HasError), nameof(HasWarnings), nameof(Number),
        nameof(SuiteTemplateStepViewModel.Report), nameof(SuiteTemplateStepViewModel.ReportText), nameof(SuiteTemplateStepViewModel.Problems),
        nameof(SuiteTemplateStepViewModel.HasReport), nameof(SuiteTemplateStepViewModel.HasProblems), nameof(SuiteTemplateStepViewModel.Note),
    ];

    protected StepViewModel(string kind)
    {
        Kind = kind;
        Loc.Instance.LanguageChanged += (_, _) => RefreshTexts();
    }

    public event EventHandler? Changed;

    public string Kind { get; }

    public string Title => Loc.Instance["step." + Kind];

    /// <summary>A short description of what the step does with its current settings.</summary>
    public abstract string Summary { get; }

    /// <summary>The position in the list, counted from 1.</summary>
    [ObservableProperty]
    public partial int Number { get; set; }

    [ObservableProperty]
    public partial bool Enabled { get; set; } = true;

    /// <summary>Why the step cannot run, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWarnings))]
    public partial string? Warnings { get; set; }

    public bool HasError => Error is not null;

    public bool HasWarnings => Warnings is not null;

    /// <summary>The columns the step receives: those of the source after the earlier steps.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> AvailableColumns { get; set; } = [];

    public abstract Step ToStep();

    public static StepViewModel Create(string kind) => kind switch
    {
        "trim" => new TrimStepViewModel(),
        "findReplace" => new FindReplaceStepViewModel(),
        "removeEmptyRows" => new SimpleStepViewModel(kind),
        "removeEmptyColumns" => new SimpleStepViewModel(kind),
        "removeDuplicates" => new RemoveDuplicatesStepViewModel(),
        "columns" => new ColumnsStepViewModel(),
        "filter" => new FilterStepViewModel(),
        "sort" => new SortStepViewModel(),
        "suiteTemplate" => new SuiteTemplateStepViewModel(),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public static StepViewModel FromStep(Step step)
    {
        StepViewModel result = step switch
        {
            TrimStep s => new TrimStepViewModel { CollapseSpaces = s.CollapseSpaces }.WithColumns(s.Columns),
            FindReplaceStep s => new FindReplaceStepViewModel { Find = s.Find, Replace = s.Replace, MatchCase = s.MatchCase, WholeCell = s.WholeCell, UseRegex = s.UseRegex }.WithColumns(s.Columns),
            RemoveEmptyRowsStep => new SimpleStepViewModel("removeEmptyRows"),
            RemoveEmptyColumnsStep => new SimpleStepViewModel("removeEmptyColumns"),
            RemoveDuplicatesStep s => new RemoveDuplicatesStepViewModel { IgnoreCase = s.IgnoreCase, IgnoreSurroundingSpaces = s.IgnoreSurroundingSpaces }.WithColumns(s.Columns),
            ColumnsStep s => ColumnsStepViewModel.From(s),
            FilterStep s => new FilterStepViewModel { Column = s.Column, Operator = Choices.Find(Choices.Operators, s.Operator), Value = s.Value, MatchCase = s.MatchCase },
            SortStep s => SortStepViewModel.From(s),
            SuiteTemplateStep s => SuiteTemplateStepViewModel.From(s),
            _ => throw new ArgumentOutOfRangeException(nameof(step)),
        };
        result.Enabled = step.Enabled;
        return result;
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(AvailableColumns))
        {
            OnAvailableColumnsChanged();
        }
        if (e.PropertyName is not null && !NotChanges.Contains(e.PropertyName))
        {
            if (e.PropertyName != nameof(Enabled))
            {
                base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(Summary)));
            }
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    protected virtual void OnAvailableColumnsChanged()
    {
    }

    /// <summary>For changes inside lists, which do not change a property of the step itself.</summary>
    protected void RaiseChanged()
    {
        base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(Summary)));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    protected void RefreshTexts()
    {
        base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(Title)));
        base.OnPropertyChanged(new PropertyChangedEventArgs(nameof(Summary)));
    }

    protected static string ColumnsText(ColumnPicker picker) =>
        picker.Selected.Count == 0 ? Loc.Instance["summary.allColumns"] : string.Join(", ", picker.Selected);

    protected static string Quote(string text) => "“" + text + "”";
}

/// <summary>A column that a step uses or not.</summary>
public sealed partial class ColumnChoice : ObservableObject
{
    public ColumnChoice(string name, bool isChecked, bool isMissing)
    {
        Name = name;
        IsChecked = isChecked;
        IsMissing = isMissing;
    }

    public string Name { get; }

    /// <summary>The column is chosen but this file does not have it, for example after loading a preset.</summary>
    public bool IsMissing { get; }

    [ObservableProperty]
    public partial bool IsChecked { get; set; }
}

/// <summary>Chooses some of the available columns. Choosing none means all columns.</summary>
public sealed class ColumnPicker
{
    private readonly Action _changed;

    public ColumnPicker(Action changed) => _changed = changed;

    public ObservableCollection<ColumnChoice> Items { get; } = [];

    public IReadOnlyList<string> Selected => Items.Where(i => i.IsChecked).Select(i => i.Name).ToArray();

    /// <summary>Shows the available columns, keeping the choices. Chosen columns that are not available stay, marked missing.</summary>
    public void Sync(IReadOnlyList<string> available, IReadOnlyList<string>? selected = null)
    {
        var chosen = selected ?? Selected;
        foreach (var item in Items)
        {
            item.PropertyChanged -= OnItemChanged;
        }
        Items.Clear();
        foreach (var name in available)
        {
            Add(new ColumnChoice(name, chosen.Contains(name), false));
        }
        foreach (var name in chosen.Where(n => !available.Contains(n)))
        {
            Add(new ColumnChoice(name, true, true));
        }
    }

    private void Add(ColumnChoice choice)
    {
        choice.PropertyChanged += OnItemChanged;
        Items.Add(choice);
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e) => _changed();
}

public sealed class SimpleStepViewModel(string kind) : StepViewModel(kind)
{
    public override string Summary => Loc.Instance["summary." + Kind];

    public override Step ToStep() => Kind == "removeEmptyRows" ? new RemoveEmptyRowsStep { Enabled = Enabled } : new RemoveEmptyColumnsStep { Enabled = Enabled };
}

public sealed partial class TrimStepViewModel : StepViewModel
{
    public TrimStepViewModel()
        : base("trim") => Columns = new ColumnPicker(RaiseChanged);

    public ColumnPicker Columns { get; }

    [ObservableProperty]
    public partial bool CollapseSpaces { get; set; }

    public override string Summary => Loc.Instance.Format(CollapseSpaces ? "summary.trimCollapse" : "summary.trim", ColumnsText(Columns));

    internal TrimStepViewModel WithColumns(IReadOnlyList<string> columns)
    {
        Columns.Sync([], columns);
        return this;
    }

    protected override void OnAvailableColumnsChanged() => Columns.Sync(AvailableColumns);

    public override Step ToStep() => new TrimStep { Enabled = Enabled, Columns = Columns.Selected, CollapseSpaces = CollapseSpaces };
}

public sealed partial class FindReplaceStepViewModel : StepViewModel
{
    public FindReplaceStepViewModel()
        : base("findReplace") => Columns = new ColumnPicker(RaiseChanged);

    public ColumnPicker Columns { get; }

    [ObservableProperty]
    public partial string Find { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Replace { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool MatchCase { get; set; }

    [ObservableProperty]
    public partial bool WholeCell { get; set; }

    [ObservableProperty]
    public partial bool UseRegex { get; set; }

    public override string Summary => Find.Length == 0
        ? Loc.Instance["summary.findEmpty"]
        : Loc.Instance.Format("summary.findReplace", Quote(Find), Quote(Replace), ColumnsText(Columns));

    internal FindReplaceStepViewModel WithColumns(IReadOnlyList<string> columns)
    {
        Columns.Sync([], columns);
        return this;
    }

    protected override void OnAvailableColumnsChanged() => Columns.Sync(AvailableColumns);

    public override Step ToStep() => new FindReplaceStep
    {
        Enabled = Enabled,
        Find = Find,
        Replace = Replace,
        Columns = Columns.Selected,
        MatchCase = MatchCase,
        WholeCell = WholeCell,
        UseRegex = UseRegex,
    };
}

public sealed partial class RemoveDuplicatesStepViewModel : StepViewModel
{
    public RemoveDuplicatesStepViewModel()
        : base("removeDuplicates") => Columns = new ColumnPicker(RaiseChanged);

    public ColumnPicker Columns { get; }

    [ObservableProperty]
    public partial bool IgnoreCase { get; set; }

    [ObservableProperty]
    public partial bool IgnoreSurroundingSpaces { get; set; }

    public override string Summary => Loc.Instance.Format("summary.removeDuplicates", ColumnsText(Columns));

    internal RemoveDuplicatesStepViewModel WithColumns(IReadOnlyList<string> columns)
    {
        Columns.Sync([], columns);
        return this;
    }

    protected override void OnAvailableColumnsChanged() => Columns.Sync(AvailableColumns);

    public override Step ToStep() => new RemoveDuplicatesStep { Enabled = Enabled, Columns = Columns.Selected, IgnoreCase = IgnoreCase, IgnoreSurroundingSpaces = IgnoreSurroundingSpaces };
}

/// <summary>One column in the columns step: its new name, whether it is kept, and its place.</summary>
public sealed partial class ColumnItemViewModel : ObservableObject
{
    public ColumnItemViewModel(string source, string name, bool include)
    {
        Source = source;
        Name = name;
        Include = include;
    }

    public string Source { get; }

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial bool Include { get; set; }

    [ObservableProperty]
    public partial bool IsMissing { get; set; }
}

public sealed partial class ColumnsStepViewModel : StepViewModel
{
    public ColumnsStepViewModel()
        : base("columns")
    {
        Items.CollectionChanged += OnItemsChanged;
    }

    public ObservableCollection<ColumnItemViewModel> Items { get; } = [];

    [ObservableProperty]
    public partial bool KeepOtherColumns { get; set; } = true;

    public override string Summary
    {
        get
        {
            var renamed = Items.Count(i => i.Include && !string.IsNullOrWhiteSpace(i.Name) && i.Name.Trim() != i.Source);
            var removed = Items.Count(i => !i.Include);
            return Loc.Instance.Format("summary.columns", Items.Count(i => i.Include), renamed, removed);
        }
    }

    internal static ColumnsStepViewModel From(ColumnsStep step)
    {
        var vm = new ColumnsStepViewModel { KeepOtherColumns = step.KeepOtherColumns };
        foreach (var item in step.Items)
        {
            vm.Items.Add(new ColumnItemViewModel(item.Source, string.IsNullOrEmpty(item.Name) ? item.Source : item.Name, item.Include));
        }
        return vm;
    }

    /// <summary>Lists the available columns: new ones are added at the end, and ones this file lacks are marked.</summary>
    protected override void OnAvailableColumnsChanged()
    {
        foreach (var name in AvailableColumns.Where(n => Items.All(i => i.Source != n)))
        {
            Items.Add(new ColumnItemViewModel(name, name, KeepOtherColumns));
        }
        foreach (var item in Items)
        {
            item.IsMissing = !AvailableColumns.Contains(item.Source);
        }
    }

    [RelayCommand]
    private void MoveUp(ColumnItemViewModel item) => Move(item, -1);

    [RelayCommand]
    private void MoveDown(ColumnItemViewModel item) => Move(item, 1);

    private void Move(ColumnItemViewModel item, int offset)
    {
        var index = Items.IndexOf(item);
        var target = index + offset;
        if (index >= 0 && target >= 0 && target < Items.Count)
        {
            Items.Move(index, target);
        }
    }

    /// <summary>Starts over from the available columns with their own names.</summary>
    [RelayCommand]
    private void Reset()
    {
        Items.Clear();
        OnAvailableColumnsChanged();
    }

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (ColumnItemViewModel item in e.OldItems ?? Array.Empty<ColumnItemViewModel>())
        {
            item.PropertyChanged -= OnItemChanged;
        }
        foreach (ColumnItemViewModel item in e.NewItems ?? Array.Empty<ColumnItemViewModel>())
        {
            item.PropertyChanged += OnItemChanged;
        }
        RaiseChanged();
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ColumnItemViewModel.IsMissing))
        {
            RaiseChanged();
        }
    }

    public override Step ToStep() => new ColumnsStep
    {
        Enabled = Enabled,
        KeepOtherColumns = KeepOtherColumns,
        Items = Items.Select(i => new ColumnItem { Source = i.Source, Name = i.Name.Trim() == i.Source ? string.Empty : i.Name.Trim(), Include = i.Include }).ToArray(),
    };
}

public sealed partial class FilterStepViewModel : StepViewModel
{
    public FilterStepViewModel()
        : base("filter")
    {
    }

    [ObservableProperty]
    public partial string Column { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NeedsValue))]
    public partial Choice<FilterOperator> Operator { get; set; } = Choices.Operators[0];

    [ObservableProperty]
    public partial string Value { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool MatchCase { get; set; }

    public bool NeedsValue => Operator.Value is not (FilterOperator.IsEmpty or FilterOperator.IsNotEmpty);

    public override string Summary => Column.Length == 0
        ? Loc.Instance["summary.filterNoColumn"]
        : Loc.Instance.Format("summary.filter", Column, Operator.Label.ToLower(Loc.Instance.Culture), NeedsValue ? Quote(Value) : string.Empty).TrimEnd();

    protected override void OnAvailableColumnsChanged()
    {
        if (Column.Length == 0 && AvailableColumns.Count > 0)
        {
            Column = AvailableColumns[0];
        }
    }

    public override Step ToStep() => new FilterStep { Enabled = Enabled, Column = Column, Operator = Operator.Value, Value = Value, MatchCase = MatchCase };
}

public sealed partial class SortKeyViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string Column { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool Descending { get; set; }

    [ObservableProperty]
    public partial Choice<SortMode> Mode { get; set; } = Choices.SortModes[0];
}

public sealed partial class SortStepViewModel : StepViewModel
{
    public SortStepViewModel()
        : base("sort")
    {
        Keys.CollectionChanged += (_, e) =>
        {
            foreach (SortKeyViewModel key in e.NewItems ?? Array.Empty<SortKeyViewModel>())
            {
                key.PropertyChanged += (_, _) => RaiseChanged();
            }
            RaiseChanged();
        };
    }

    public ObservableCollection<SortKeyViewModel> Keys { get; } = [];

    public override string Summary => Keys.Count == 0
        ? Loc.Instance["summary.sortNoKeys"]
        : Loc.Instance.Format("summary.sort", string.Join(", ", Keys.Select(k => k.Column + " " + (k.Descending ? "↓" : "↑"))));

    internal static SortStepViewModel From(SortStep step)
    {
        var vm = new SortStepViewModel();
        foreach (var key in step.Keys)
        {
            vm.Keys.Add(new SortKeyViewModel { Column = key.Column, Descending = key.Descending, Mode = Choices.Find(Choices.SortModes, key.Mode) });
        }
        return vm;
    }

    protected override void OnAvailableColumnsChanged()
    {
        if (Keys.Count == 0 && AvailableColumns.Count > 0)
        {
            Keys.Add(new SortKeyViewModel { Column = AvailableColumns[0] });
        }
    }

    [RelayCommand]
    private void AddKey() => Keys.Add(new SortKeyViewModel { Column = AvailableColumns.FirstOrDefault(c => Keys.All(k => k.Column != c)) ?? (AvailableColumns.Count > 0 ? AvailableColumns[0] : string.Empty) });

    [RelayCommand]
    private void RemoveKey(SortKeyViewModel key) => Keys.Remove(key);

    public override Step ToStep() => new SortStep
    {
        Enabled = Enabled,
        Keys = Keys.Where(k => k.Column.Length > 0).Select(k => new SortKey { Column = k.Column, Descending = k.Descending, Mode = k.Mode.Value }).ToArray(),
    };
}
