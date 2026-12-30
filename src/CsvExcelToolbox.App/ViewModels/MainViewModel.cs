using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CsvExcelToolbox.App.Localization;
using CsvExcelToolbox.App.Services;
using CsvExcelToolbox.Core;
using CsvExcelToolbox.Core.Data;
using CsvExcelToolbox.Core.Export;
using CsvExcelToolbox.Core.Formats;
using CsvExcelToolbox.Core.Localization;
using CsvExcelToolbox.Core.Presets;
using CsvExcelToolbox.Core.Transforms;

namespace CsvExcelToolbox.App.ViewModels;

/// <summary>
/// The main window: the opened files, the steps, the previews of the original and the result, the presets and the
/// export settings. Every change rebuilds the preview after a short pause, in the background.
/// </summary>
public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    public const int PreviewRows = 1000;

    private static readonly HashSet<string> ExportSettings =
    [
        nameof(Format), nameof(CsvDelimiter), nameof(CsvEncoding), nameof(ProtectFormulas), nameof(LineEnding), nameof(SheetName), nameof(NumbersAsNumbers),
        nameof(SplitMode), nameof(RowsPerFile), nameof(SplitColumn),
    ];

    private readonly IDialogService _dialogs;
    private readonly PresetStore _presets;
    private readonly CultureInfo _dataCulture;
    private readonly Lock _refreshLock = new();
    private CancellationTokenSource? _refresh;
    private CancellationTokenSource? _export;
    private ITableSource? _table;

    public MainViewModel(IDialogService dialogs, PresetStore presets, CultureInfo dataCulture)
    {
        _dialogs = dialogs;
        _presets = presets;
        _dataCulture = dataCulture;
        Sources.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasSources));
            OnPropertyChanged(nameof(ExportBlocked));
        };
        Messages.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasMessages));
        Steps.CollectionChanged += (_, _) =>
        {
            for (var i = 0; i < Steps.Count; i++)
            {
                Steps[i].Number = i + 1;
            }
            OnPropertyChanged(nameof(HasSteps));
            UpdateTemplate();
            ScheduleRefresh();
        };
        Loc.Instance.LanguageChanged += (_, _) => UpdateTexts();
        ReloadPresets();
    }

    /// <summary>How long to wait after a change before rebuilding the preview, so typing does not rebuild on every key.</summary>
    public TimeSpan RefreshDelay { get; set; } = TimeSpan.FromMilliseconds(300);

    public ObservableCollection<SourceFileViewModel> Sources { get; } = [];

    public ObservableCollection<StepViewModel> Steps { get; } = [];

    public ObservableCollection<Preset> Presets { get; } = [];

    /// <summary>Things the user should know: warnings about the files, the steps and the last export.</summary>
    public ObservableCollection<string> Messages { get; } = [];

    public bool HasSources => Sources.Count > 0;

    public bool HasSteps => Steps.Count > 0;

    public bool HasPresets => Presets.Count > 0;

    public bool HasMessages => Messages.Count > 0;

    /// <summary>A step has an error, so the result cannot be exported.</summary>
    public bool ExportBlocked => HasSources && _table is not null && !CanExport;

    [ObservableProperty]
    public partial StepViewModel? SelectedStep { get; set; }

    /// <summary>Adds a column with the name of the file each row came from (useful when merging).</summary>
    [ObservableProperty]
    public partial bool AddSourceColumn { get; set; }

    [ObservableProperty]
    public partial string SourceColumnName { get; set; } = "Source file";

    [ObservableProperty]
    public partial IReadOnlyList<string> OriginalColumns { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<string[]> OriginalRows { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<string> ResultColumns { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<string[]> ResultRows { get; set; } = [];

    [ObservableProperty]
    public partial string OriginalSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ResultSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial long ResultRowCount { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    [NotifyPropertyChangedFor(nameof(ExportBlocked))]
    public partial bool CanExport { get; set; }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string BusyText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    // Export settings.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCsvFormat), nameof(ShowsCsvSettings), nameof(ShowsXlsxSettings))]
    public partial Choice<OutputFormat> Format { get; set; } = Choices.Formats[0];

    public bool IsCsvFormat => Format.Value == OutputFormat.Csv;

    /// <summary>A Business Suite template makes the file, and decides how it is written.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsCsvSettings), nameof(ShowsXlsxSettings))]
    public partial bool HasTemplate { get; set; }

    public bool ShowsCsvSettings => IsCsvFormat && !HasTemplate;

    public bool ShowsXlsxSettings => !IsCsvFormat && !HasTemplate;

    [ObservableProperty]
    public partial Choice<char> CsvDelimiter { get; set; } = Choices.Delimiters[0];

    [ObservableProperty]
    public partial Choice<string> CsvEncoding { get; set; } = Choices.Find(Choices.WriteEncodings, Core.Text.TextEncodings.Utf8Bom);

    [ObservableProperty]
    public partial bool ProtectFormulas { get; set; } = true;

    [ObservableProperty]
    public partial Choice<string> LineEnding { get; set; } = Choices.LineEndings[0];

    [ObservableProperty]
    public partial string SheetName { get; set; } = "Sheet1";

    [ObservableProperty]
    public partial bool NumbersAsNumbers { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSplitByRows), nameof(IsSplitByColumn))]
    public partial Choice<SplitMode> SplitMode { get; set; } = Choices.SplitModes[0];

    public bool IsSplitByRows => SplitMode.Value == Core.Export.SplitMode.RowCount;

    public bool IsSplitByColumn => SplitMode.Value == Core.Export.SplitMode.ColumnValue;

    [ObservableProperty]
    public partial decimal? RowsPerFile { get; set; } = 100_000;

    [ObservableProperty]
    public partial string? SplitColumn { get; set; }

    [ObservableProperty]
    public partial Choice<string> Language { get; set; } = Choices.Find(Choices.Languages, Loc.Instance.Language);

    [ObservableProperty]
    public partial Choice<string> Theme { get; set; } = Choices.Themes[0];

    /// <summary>Raised when the user changes the language or theme, so the application can apply and save them.</summary>
    public event EventHandler? AppearanceChanged;

    /// <summary>The task of the latest preview rebuild, for tests.</summary>
    public Task Refreshing { get; private set; } = Task.CompletedTask;

    // Files.
    [RelayCommand]
    private async Task OpenFiles()
    {
        var files = await _dialogs.PickFilesToOpenAsync();
        await AddFilesAsync(files);
    }

    /// <summary>Opens files chosen in the dialog or dropped on the window. Unsupported files and files already open are skipped.</summary>
    public async Task AddFilesAsync(IEnumerable<string> paths)
    {
        var skipped = new List<string>();
        var added = new List<SourceFileViewModel>();
        foreach (var path in paths)
        {
            if (!SourceFiles.IsSupported(path) || !File.Exists(path))
            {
                skipped.Add(System.IO.Path.GetFileName(path));
                continue;
            }
            if (Sources.Any(s => PreparedExport.SamePath(s.Path, path)) || Sources.Count >= SourceFiles.MaxFiles)
            {
                continue;
            }
            var source = new SourceFileViewModel(path);
            source.SettingsChanged += OnSourceSettingsChanged;
            Sources.Add(source);
            added.Add(source);
        }
        Status = skipped.Count > 0 ? Loc.Instance.Format("status.skipped", string.Join(", ", skipped)) : string.Empty;
        if (added.Count == 0)
        {
            return;
        }
        IsBusy = true;
        BusyText = Loc.Instance["busy.reading"];
        try
        {
            foreach (var source in added)
            {
                await source.LoadAsync(detect: true, CancellationToken.None);
            }
        }
        finally
        {
            IsBusy = false;
        }
        await RefreshNowAsync();
    }

    private async void OnSourceSettingsChanged(object? sender, EventArgs e)
    {
        if (sender is SourceFileViewModel source)
        {
            await source.LoadAsync(detect: false, CancellationToken.None);
            ScheduleRefresh();
        }
    }

    [RelayCommand]
    private void RemoveSource(SourceFileViewModel source)
    {
        source.SettingsChanged -= OnSourceSettingsChanged;
        Sources.Remove(source);
        ScheduleRefresh();
    }

    // Steps.
    [RelayCommand]
    private void AddStep(string kind)
    {
        var template = Steps.OfType<SuiteTemplateStepViewModel>().LastOrDefault();
        if (template is not null && kind == template.Kind)
        {
            // A file is for one app at a time: the template is changed in the step that is there already.
            SelectedStep = template;
            return;
        }
        var step = StepViewModel.Create(kind);
        Attach(step);
        // A template stays last, because it checks the finished rows.
        Steps.Insert(template is null ? Steps.Count : Steps.IndexOf(template), step);
        SelectedStep = step;
    }

    private void UpdateTemplate() => HasTemplate = Steps.Any(s => s is SuiteTemplateStepViewModel { Enabled: true });

    /// <summary>The step gets its columns when the preview is rebuilt, which the change of the list starts.</summary>
    private void Attach(StepViewModel step) => step.Changed += (_, _) =>
    {
        UpdateTemplate();
        ScheduleRefresh();
    };

    [RelayCommand]
    private void RemoveStep(StepViewModel step)
    {
        var index = Steps.IndexOf(step);
        Steps.Remove(step);
        if (SelectedStep is null && Steps.Count > 0)
        {
            SelectedStep = Steps[Math.Min(index, Steps.Count - 1)];
        }
    }

    [RelayCommand]
    private void MoveStepUp(StepViewModel step) => MoveStep(step, -1);

    [RelayCommand]
    private void MoveStepDown(StepViewModel step) => MoveStep(step, 1);

    private void MoveStep(StepViewModel step, int offset)
    {
        var index = Steps.IndexOf(step);
        var target = index + offset;
        if (index >= 0 && target >= 0 && target < Steps.Count)
        {
            Steps.Move(index, target);
            SelectedStep = step;
        }
    }

    [RelayCommand]
    private async Task ClearSteps()
    {
        if (Steps.Count > 0 && await _dialogs.ConfirmAsync(Loc.Instance["confirm.clearSteps.title"], Loc.Instance["confirm.clearSteps"], Loc.Instance["confirm.clearSteps.button"], danger: false))
        {
            Steps.Clear();
        }
    }

    // Preview.
    public void ScheduleRefresh()
    {
        Refreshing = RefreshAfterDelayAsync(RenewRefreshToken());
    }

    private CancellationToken RenewRefreshToken()
    {
        lock (_refreshLock)
        {
            // The previous token is cancelled but not disposed: a refresh that is still running may hold it.
            _refresh?.Cancel();
            _refresh = new CancellationTokenSource();
            return _refresh.Token;
        }
    }

    /// <summary>
    /// Shows the result of a refresh only if no newer refresh has started. Without a UI thread (in tests) refreshes
    /// finish on different threads, so checking the token and showing the result must not be interrupted.
    /// </summary>
    private void ShowIfCurrent(Action show, CancellationToken cancellationToken)
    {
        lock (_refreshLock)
        {
            if (_refresh is null || _refresh.Token != cancellationToken)
            {
                throw new OperationCanceledException(cancellationToken);
            }
            show();
        }
    }

    public void Dispose()
    {
        _refresh?.Cancel();
        _refresh?.Dispose();
        _export?.Cancel();
        _export?.Dispose();
    }

    private async Task RefreshAfterDelayAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(RefreshDelay, cancellationToken);
            await RefreshCoreAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // A newer change started another refresh.
        }
    }

    /// <summary>Rebuilds the previews now.</summary>
    public async Task RefreshNowAsync()
    {
        var task = RefreshCoreAsync(RenewRefreshToken());
        Refreshing = task;
        try
        {
            await task;
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task RefreshCoreAsync(CancellationToken cancellationToken)
    {
        var ready = Sources.Where(s => s.Table is not null).ToArray();
        if (ready.Length == 0)
        {
            _table = null;
            OriginalColumns = [];
            OriginalRows = [];
            ResultColumns = [];
            ResultRows = [];
            ResultRowCount = 0;
            CanExport = false;
            UpdateTexts();
            SetAvailableColumns([], []);
            UpdateMessages([]);
            return;
        }

        ITableSource table;
        try
        {
            table = SourceFiles.Combine(ready.Select(s => (s.Table!, s.FileName)).ToArray(), AddSourceColumn ? SourceColumnName : null);
        }
        catch (ToolboxException e)
        {
            Status = Loc.Instance.Format(e.UserMessage);
            return;
        }
        _table = table;
        OriginalColumns = table.Columns;
        OriginalRows = table.Preview.Take(PreviewRows).ToArray();

        var steps = Steps.ToArray();
        var definitions = steps.Select(s => s.ToStep()).ToArray();
        IsBusy = true;
        BusyText = Loc.Instance["busy.preview"];
        try
        {
            var context = new StepContext(_dataCulture, cancellationToken);
            var (pipeline, preview) = await Task.Run(() =>
            {
                var p = Pipeline.Build(table, definitions, context);
                return (p, p.Preview(PreviewRows, cancellationToken));
            }, cancellationToken);
            ShowIfCurrent(() =>
            {
                SetAvailableColumns(steps, pipeline.Outcomes, table.Columns);
                ResultColumns = preview.Columns;
                ResultRows = preview.Rows;
                ResultRowCount = preview.TotalRows;
                CanExport = !pipeline.HasErrors;
                UpdateTexts();
                UpdateMessages(pipeline.Outcomes.SelectMany(o => o.Warnings.Select(w => Loc.Instance.Format("message.step", o.Index + 1, Loc.Instance.Format(w)))));
            }, cancellationToken);
        }
        catch (ToolboxException e)
        {
            ShowIfCurrent(() =>
            {
                ResultColumns = [];
                ResultRows = [];
                CanExport = false;
                Status = Loc.Instance.Format(e.UserMessage);
            }, cancellationToken);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            ShowIfCurrent(() =>
            {
                CanExport = false;
                Status = Loc.Instance.Format("error.fileRead", e.Message);
            }, cancellationToken);
        }
        finally
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                IsBusy = false;
            }
        }
    }

    private void SetAvailableColumns(StepViewModel[] steps, IReadOnlyList<StepOutcome> outcomes, IReadOnlyList<string>? sourceColumns = null)
    {
        IReadOnlyList<string> columns = sourceColumns ?? [];
        for (var i = 0; i < steps.Length; i++)
        {
            var step = steps[i];
            if (!step.AvailableColumns.SequenceEqual(columns))
            {
                step.AvailableColumns = columns;
            }
            var outcome = outcomes.FirstOrDefault(o => o.Index == i);
            step.Error = outcome?.Error is { } error ? Loc.Instance.Format(error) : null;
            if (step is SuiteTemplateStepViewModel template)
            {
                template.Report = outcome?.Report;
            }
            step.Warnings = outcome is { Warnings.Count: > 0 } ? string.Join("\n", outcome.Warnings.Select(Loc.Instance.Format)) : null;
            if (outcome is not null)
            {
                columns = outcome.Columns;
            }
        }
        if (SplitColumn is null || !columns.Contains(SplitColumn))
        {
            SplitColumn = columns.Count > 0 ? columns[0] : null;
        }
        AvailableExportColumns = columns;
    }

    private void SetAvailableColumns(StepViewModel[] steps, IReadOnlyList<StepOutcome> outcomes) => SetAvailableColumns(steps, outcomes, null);

    /// <summary>The columns of the result, for choosing the column to split by.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> AvailableExportColumns { get; set; } = [];

    private void UpdateMessages(IEnumerable<string> stepMessages)
    {
        Messages.Clear();
        foreach (var source in Sources)
        {
            foreach (var warning in source.Table?.Warnings ?? [])
            {
                Messages.Add(source.FileName + ": " + Loc.Instance.Format(warning));
            }
        }
        foreach (var message in stepMessages)
        {
            Messages.Add(message);
        }
    }

    private void UpdateTexts()
    {
        OriginalSummary = _table is null ? string.Empty : Loc.Instance.Format(_table.RowCount > OriginalRows.Count ? "preview.partial" : "preview.all", OriginalRows.Count, _table.RowCount, OriginalColumns.Count);
        ResultSummary = _table is null ? string.Empty : Loc.Instance.Format(ResultRowCount > ResultRows.Count ? "preview.partial" : "preview.all", ResultRows.Count, ResultRowCount, ResultColumns.Count);
        OnPropertyChanged(nameof(ExportBlocked));
    }

    // Export.
    public ExportOptions CreateExportOptions(string target) => new()
    {
        Format = ExportFormat,
        TargetPath = target,
        Csv = new CsvWriteSettings { Delimiter = CsvDelimiter.Value, Encoding = CsvEncoding.Value, ProtectFormulas = ProtectFormulas, NewLine = LineEnding.Value },
        Xlsx = new XlsxWriteSettings { SheetName = XlsxTableWriter.SheetName(SheetName), NumbersAsNumbers = NumbersAsNumbers },
        Split = SplitMode.Value,
        RowsPerFile = (int)Math.Clamp(RowsPerFile ?? 100_000, 1, int.MaxValue),
        SplitColumn = SplitColumn ?? string.Empty,
    };

    private OutputFormat ExportFormat => HasTemplate ? OutputFormat.Csv : Format.Value;

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task Export()
    {
        if (_table is null)
        {
            return;
        }
        var stem = Sources.Count == 1 ? System.IO.Path.GetFileNameWithoutExtension(Sources[0].Path) : "merged";
        var target = await _dialogs.PickExportTargetAsync(stem + "_" + Loc.Instance["export.suffix"], ExportFormat);
        if (target is null)
        {
            return;
        }
        var options = CreateExportOptions(target);
        var table = _table;
        var steps = Steps.Select(s => s.ToStep()).ToArray();
        _export = new CancellationTokenSource();
        var token = _export.Token;
        IsBusy = true;
        BusyText = Loc.Instance["busy.export"];
        Status = string.Empty;
        PreparedExport? prepared = null;
        try
        {
            prepared = await Task.Run(() =>
            {
                var pipeline = Pipeline.Build(table, steps, new StepContext(_dataCulture, token));
                return Exporter.Prepare(pipeline, table.Files, options, token);
            }, token);
            IsBusy = false;
            if (prepared.ExistingTargets.Count > 0)
            {
                var names = string.Join("\n", prepared.ExistingTargets.Take(10).Select(System.IO.Path.GetFileName));
                var danger = prepared.SourceTargets.Count > 0;
                var confirmed = await _dialogs.ConfirmAsync(
                    Loc.Instance[danger ? "confirm.replaceSource.title" : "confirm.replace.title"],
                    Loc.Instance.Format(danger ? "confirm.replaceSource" : "confirm.replace", prepared.ExistingTargets.Count, names),
                    Loc.Instance[danger ? "confirm.replaceSource.button" : "confirm.replace.button"],
                    danger);
                if (!confirmed)
                {
                    Status = Loc.Instance["status.exportCancelled"];
                    return;
                }
            }
            prepared.Commit(replaceExisting: prepared.ExistingTargets.Count > 0);
            Status = prepared.Targets.Count == 1
                ? Loc.Instance.Format("status.exported", prepared.RowsWritten, System.IO.Path.GetFileName(prepared.Targets[0]))
                : Loc.Instance.Format("status.exportedFiles", prepared.RowsWritten, prepared.Targets.Count, System.IO.Path.GetDirectoryName(prepared.Targets[0]) ?? string.Empty);
            foreach (var warning in prepared.Warnings)
            {
                Messages.Add(Loc.Instance.Format(warning));
            }
            if (prepared.SourceTargets.Count > 0)
            {
                // A source file changed, so read it again.
                foreach (var source in Sources.Where(s => prepared.SourceTargets.Any(t => PreparedExport.SamePath(t, s.Path))))
                {
                    await source.LoadAsync(detect: false, CancellationToken.None);
                }
                await RefreshNowAsync();
            }
        }
        catch (OperationCanceledException)
        {
            Status = Loc.Instance["status.exportCancelled"];
        }
        catch (ToolboxException e)
        {
            Status = Loc.Instance.Format(e.UserMessage);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Status = Loc.Instance.Format("error.fileWrite", e.Message);
        }
        finally
        {
            prepared?.Dispose();
            IsBusy = false;
            _export?.Dispose();
            _export = null;
        }
    }

    /// <summary>Saves the mistakes that a template found, for the person who corrects them.</summary>
    [RelayCommand]
    private async Task SaveMistakes(SuiteTemplateStepViewModel step)
    {
        if (step.Report is not { } report)
        {
            return;
        }
        var target = await _dialogs.PickExportTargetAsync(System.IO.Path.GetFileNameWithoutExtension(Sources[0].Path) + "_" + Loc.Instance["template.reportName"], OutputFormat.Csv);
        if (target is null)
        {
            return;
        }
        var name = System.IO.Path.GetFileName(target);
        if (Sources.Any(s => PreparedExport.SamePath(s.Path, target)))
        {
            Status = Loc.Instance.Format("template.reportSource", name);
            return;
        }
        var exists = File.Exists(target);
        if (exists && !await _dialogs.ConfirmAsync(Loc.Instance["confirm.replace.title"], Loc.Instance.Format("confirm.replace", 1, name), Loc.Instance["confirm.replace.button"], danger: false))
        {
            return;
        }
        try
        {
            report.Save(target, new Texts(Loc.Instance.Language), exists);
            Status = Loc.Instance.Format("template.saved", name);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Status = Loc.Instance.Format("error.fileWrite", e.Message);
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        _export?.Cancel();
        _refresh?.Cancel();
        IsBusy = false;
    }

    // Presets.
    private void ReloadPresets()
    {
        Presets.Clear();
        foreach (var preset in _presets.List())
        {
            Presets.Add(preset);
        }
        OnPropertyChanged(nameof(HasPresets));
    }

    public Preset CurrentPreset(string name) => new() { Name = name, Steps = Steps.Select(s => s.ToStep()).ToArray() };

    [RelayCommand]
    private async Task SavePreset()
    {
        var name = await _dialogs.AskTextAsync(Loc.Instance["preset.save.title"], Loc.Instance["preset.save.prompt"], string.Empty);
        name = name?.Trim();
        if (string.IsNullOrEmpty(name))
        {
            return;
        }
        if (_presets.Exists(name) && !await _dialogs.ConfirmAsync(Loc.Instance["preset.replace.title"], Loc.Instance.Format("preset.replace", name), Loc.Instance["confirm.replace.button"], danger: false))
        {
            return;
        }
        try
        {
            _presets.Save(CurrentPreset(name));
            Status = Loc.Instance.Format("status.presetSaved", name);
        }
        catch (ToolboxException e)
        {
            Status = Loc.Instance.Format(e.UserMessage);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Status = Loc.Instance.Format("error.fileWrite", e.Message);
        }
        ReloadPresets();
    }

    [RelayCommand]
    private async Task ApplyPreset(Preset preset)
    {
        if (Steps.Count > 0 && !await _dialogs.ConfirmAsync(Loc.Instance["preset.apply.title"], Loc.Instance.Format("preset.apply", preset.Name), Loc.Instance["preset.apply.button"], danger: false))
        {
            return;
        }
        ReplaceSteps(preset);
        Status = Loc.Instance.Format("status.presetApplied", preset.Name);
    }

    private void ReplaceSteps(Preset preset)
    {
        Steps.Clear();
        foreach (var definition in preset.Steps)
        {
            var step = StepViewModel.FromStep(definition);
            Attach(step);
            Steps.Add(step);
        }
        SelectedStep = Steps.FirstOrDefault();
    }

    [RelayCommand]
    private async Task DeletePreset(Preset preset)
    {
        if (await _dialogs.ConfirmAsync(Loc.Instance["preset.delete.title"], Loc.Instance.Format("preset.delete", preset.Name), Loc.Instance["preset.delete.button"], danger: true))
        {
            _presets.Delete(preset.Name);
            ReloadPresets();
        }
    }

    [RelayCommand]
    private async Task ImportPreset()
    {
        var path = await _dialogs.PickPresetToImportAsync();
        if (path is null)
        {
            return;
        }
        try
        {
            if (new FileInfo(path).Length > PresetSerializer.MaxFileBytes)
            {
                throw new ToolboxException("presetTooLarge");
            }
            var preset = PresetSerializer.Deserialize(await File.ReadAllTextAsync(path));
            if (_presets.Exists(preset.Name) && !await _dialogs.ConfirmAsync(Loc.Instance["preset.replace.title"], Loc.Instance.Format("preset.replace", preset.Name), Loc.Instance["confirm.replace.button"], danger: false))
            {
                return;
            }
            _presets.Save(preset);
            ReloadPresets();
            Status = Loc.Instance.Format("status.presetImported", preset.Name);
        }
        catch (ToolboxException e)
        {
            Status = Loc.Instance.Format(e.UserMessage);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Status = Loc.Instance.Format("error.fileRead", e.Message);
        }
    }

    [RelayCommand]
    private async Task ExportPreset(Preset preset)
    {
        var path = await _dialogs.PickPresetExportTargetAsync(FileNames.Safe(preset.Name, "preset") + ".json");
        if (path is null)
        {
            return;
        }
        try
        {
            await File.WriteAllTextAsync(path, PresetSerializer.Serialize(preset));
            Status = Loc.Instance.Format("status.presetExported", System.IO.Path.GetFileName(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Status = Loc.Instance.Format("error.fileWrite", e.Message);
        }
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        switch (e.PropertyName)
        {
            case nameof(AddSourceColumn):
            case nameof(SourceColumnName):
                ScheduleRefresh();
                break;
            case nameof(Language):
                Loc.Instance.SetLanguage(Language.Value);
                AppearanceChanged?.Invoke(this, EventArgs.Empty);
                break;
            case nameof(Theme):
                AppearanceChanged?.Invoke(this, EventArgs.Empty);
                break;
            case var name when name is not null && ExportSettings.Contains(name):
                Status = string.Empty;
                break;
        }
    }
}
