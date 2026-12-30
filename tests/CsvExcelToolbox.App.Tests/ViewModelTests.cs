using CsvExcelToolbox.App.ViewModels;
using CsvExcelToolbox.Core.Export;
using CsvExcelToolbox.Core.Presets;
using CsvExcelToolbox.Core.Suite;
using CsvExcelToolbox.Core.Transforms;

namespace CsvExcelToolbox.App.Tests;

public sealed class ViewModelTests
{
    private static async Task<MainViewModel> OpenCustomers(TempFolder folder, FakeDialogs dialogs, string language = "en")
    {
        var vm = Factory.CreateViewModel(folder, dialogs, language);
        await vm.AddFilesAsync([folder.Write("customers.csv", Factory.Customers)]);
        return vm;
    }

    private static async Task Settle(MainViewModel vm)
    {
        await vm.Refreshing;
        await vm.RefreshNowAsync();
    }

    [Fact]
    public async Task Opening_a_file_detects_the_delimiter_and_shows_both_previews()
    {
        using var folder = new TempFolder();
        var vm = await OpenCustomers(folder, new FakeDialogs());

        var source = Assert.Single(vm.Sources);
        Assert.Equal(';', source.Delimiter.Value);
        Assert.Equal(["Name", "City", "Email", "Spent"], vm.OriginalColumns);
        Assert.Equal(5, vm.OriginalRows.Count);
        Assert.Equal(vm.OriginalRows, vm.ResultRows);
        Assert.Equal("5 rows · 4 columns", vm.ResultSummary);
        Assert.True(vm.CanExport);
        Assert.False(vm.ExportBlocked);
    }

    [Fact]
    public async Task Unsupported_and_repeated_files_are_skipped()
    {
        using var folder = new TempFolder();
        var vm = await OpenCustomers(folder, new FakeDialogs());
        await vm.AddFilesAsync([folder.Write("notes.docx", "x"), folder.File("customers.csv")]);
        Assert.Single(vm.Sources);
        Assert.Contains("notes.docx", vm.Status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Steps_change_the_result_but_not_the_original()
    {
        using var folder = new TempFolder();
        var vm = await OpenCustomers(folder, new FakeDialogs());

        vm.AddStepCommand.Execute("trim");
        vm.AddStepCommand.Execute("removeEmptyRows");
        vm.AddStepCommand.Execute("removeDuplicates");
        var duplicates = (RemoveDuplicatesStepViewModel)vm.Steps[2];
        duplicates.IgnoreCase = true;
        await Settle(vm);

        Assert.Equal(["Anna Virtanen", "Pekka Korhonen", "Mari Nieminen"], vm.ResultRows.Select(r => r[0]));
        Assert.Equal(5, vm.OriginalRows.Count);
        Assert.Equal([1, 2, 3], vm.Steps.Select(s => s.Number));
        Assert.Equal(["Name", "City", "Email", "Spent"], duplicates.AvailableColumns);
        Assert.Equal("3 rows · 4 columns", vm.ResultSummary);
    }

    [Fact]
    public async Task A_step_with_an_error_blocks_the_export_until_it_is_turned_off()
    {
        using var folder = new TempFolder();
        var vm = await OpenCustomers(folder, new FakeDialogs());
        vm.AddStepCommand.Execute("findReplace");
        var step = (FindReplaceStepViewModel)vm.Steps[0];
        step.UseRegex = true;
        step.Find = "(";
        await Settle(vm);

        Assert.NotNull(step.Error);
        Assert.StartsWith("The regular expression is not valid", step.Error, StringComparison.Ordinal);
        Assert.False(vm.CanExport);
        Assert.True(vm.ExportBlocked);
        Assert.False(vm.ExportCommand.CanExecute(null));

        step.Enabled = false;
        await Settle(vm);
        Assert.True(vm.CanExport);
    }

    [Fact]
    public async Task Steps_see_the_columns_left_by_the_steps_before_them()
    {
        using var folder = new TempFolder();
        var vm = await OpenCustomers(folder, new FakeDialogs());
        vm.AddStepCommand.Execute("columns");
        await Settle(vm);
        var columns = (ColumnsStepViewModel)vm.Steps[0];
        Assert.Equal(["Name", "City", "Email", "Spent"], columns.Items.Select(i => i.Source));
        columns.Items[2].Include = false;
        columns.Items[0].Name = "Customer";
        columns.MoveDownCommand.Execute(columns.Items[0]);
        vm.AddStepCommand.Execute("sort");
        await Settle(vm);

        var sort = (SortStepViewModel)vm.Steps[1];
        Assert.Equal(["City", "Customer", "Spent"], sort.AvailableColumns);
        Assert.Equal(["City", "Customer", "Spent"], vm.ResultColumns);
        Assert.Equal("City", Assert.Single(sort.Keys).Column);
        Assert.Equal(["City", "Customer", "Spent"], vm.AvailableExportColumns);
    }

    [Fact]
    public async Task Moving_and_removing_steps_renumbers_them()
    {
        using var folder = new TempFolder();
        var vm = await OpenCustomers(folder, new FakeDialogs());
        vm.AddStepCommand.Execute("trim");
        vm.AddStepCommand.Execute("filter");
        vm.AddStepCommand.Execute("sort");
        var filter = vm.Steps[1];
        vm.MoveStepUpCommand.Execute(filter);
        Assert.Equal(["filter", "trim", "sort"], vm.Steps.Select(s => s.Kind));
        Assert.Equal(1, filter.Number);
        vm.RemoveStepCommand.Execute(vm.Steps[0]);
        Assert.Equal(["trim", "sort"], vm.Steps.Select(s => s.Kind));
        Assert.Equal([1, 2], vm.Steps.Select(s => s.Number));
    }

    [Fact]
    public async Task Changing_the_reading_settings_reads_the_file_again()
    {
        using var folder = new TempFolder();
        var vm = await OpenCustomers(folder, new FakeDialogs());
        var source = vm.Sources[0];
        source.HasHeader = false;
        await Task.Delay(200, TestContext.Current.CancellationToken);
        await Settle(vm);
        Assert.Equal(["Column 1", "Column 2", "Column 3", "Column 4"], vm.OriginalColumns);
        Assert.Equal(6, vm.OriginalRows.Count);
    }

    [Fact]
    public async Task Files_are_merged_by_column_name_with_the_file_name_column()
    {
        using var folder = new TempFolder();
        var vm = Factory.CreateViewModel(folder, new FakeDialogs());
        await vm.AddFilesAsync([folder.Write("a.csv", "Name,City\nAnna,Oulu\n"), folder.Write("b.csv", "City,Phone\nTurku,040\n")]);
        vm.AddSourceColumn = true;
        vm.SourceColumnName = "File";
        await Settle(vm);

        Assert.Equal(["File", "Name", "City", "Phone"], vm.ResultColumns);
        Assert.Equal([["a.csv", "Anna", "Oulu", ""], ["b.csv", "", "Turku", "040"]], vm.ResultRows);
    }

    [Fact]
    public async Task Exporting_writes_the_result_with_the_chosen_settings()
    {
        using var folder = new TempFolder();
        var dialogs = new FakeDialogs { ExportTarget = folder.File("out.csv") };
        var vm = await OpenCustomers(folder, dialogs);
        vm.AddStepCommand.Execute("removeEmptyRows");
        vm.CsvDelimiter = Choices.Find(Choices.Delimiters, ';');
        vm.CsvEncoding = Choices.Find(Choices.WriteEncodings, "utf-8");
        vm.LineEnding = Choices.Find(Choices.LineEndings, "\n");
        await Settle(vm);

        await vm.ExportCommand.ExecuteAsync(null);

        Assert.Empty(dialogs.Confirmations);
        Assert.Equal("Exported 4 rows to out.csv.", vm.Status);
        var text = File.ReadAllText(folder.File("out.csv"));
        Assert.StartsWith("Name;City;Email;Spent\n Anna Virtanen ;Oulu;", text, StringComparison.Ordinal);
        Assert.Equal(5, text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public async Task Exporting_to_xlsx_split_by_a_column_makes_one_workbook_per_value()
    {
        using var folder = new TempFolder();
        var dialogs = new FakeDialogs { ExportTarget = folder.File("by-city.xlsx") };
        var vm = await OpenCustomers(folder, dialogs);
        vm.AddStepCommand.Execute("removeEmptyRows");
        vm.Format = Choices.Find(Choices.Formats, OutputFormat.Xlsx);
        vm.SplitMode = Choices.Find(Choices.SplitModes, SplitMode.ColumnValue);
        await Settle(vm);
        vm.SplitColumn = "City";

        await vm.ExportCommand.ExecuteAsync(null);

        Assert.True(File.Exists(folder.File("by-city_Oulu.xlsx")));
        Assert.True(File.Exists(folder.File("by-city_Helsinki.xlsx")));
        Assert.True(File.Exists(folder.File("by-city_Turku.xlsx")));
        Assert.StartsWith("Exported 4 rows to 3 files", vm.Status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Replacing_an_existing_file_asks_first()
    {
        using var folder = new TempFolder();
        var target = folder.Write("existing.csv", "keep me");
        var dialogs = new FakeDialogs { ExportTarget = target, ConfirmAnswer = false };
        var vm = await OpenCustomers(folder, dialogs);

        await vm.ExportCommand.ExecuteAsync(null);

        var (_, message, danger) = Assert.Single(dialogs.Confirmations);
        Assert.False(danger);
        Assert.Contains("existing.csv", message, StringComparison.Ordinal);
        Assert.Equal("keep me", File.ReadAllText(target));
        Assert.Equal("The export was cancelled. No files were changed.", vm.Status);
        Assert.Equal(["customers.csv", "existing.csv"], Directory.GetFiles(folder.Path).Select(Path.GetFileName).Order());
    }

    [Fact]
    public async Task Replacing_an_original_file_needs_a_stronger_confirmation()
    {
        using var folder = new TempFolder();
        var dialogs = new FakeDialogs { ExportTarget = folder.File("customers.csv") };
        var vm = await OpenCustomers(folder, dialogs);
        vm.AddStepCommand.Execute("removeEmptyRows");
        vm.CsvDelimiter = Choices.Find(Choices.Delimiters, ';');
        await Settle(vm);

        dialogs.ConfirmAnswer = false;
        await vm.ExportCommand.ExecuteAsync(null);
        Assert.True(dialogs.Confirmations[0].Danger);
        Assert.Equal("Replace an original file?", dialogs.Confirmations[0].Title);
        Assert.Equal(Factory.Customers, File.ReadAllText(folder.File("customers.csv")));

        dialogs.ConfirmAnswer = true;
        await vm.ExportCommand.ExecuteAsync(null);
        Assert.DoesNotContain(";;;", File.ReadAllText(folder.File("customers.csv")), StringComparison.Ordinal);
        // The file was read again after it changed.
        Assert.Equal(4, vm.OriginalRows.Count);
    }

    [Fact]
    public async Task Presets_are_saved_applied_exported_imported_and_deleted()
    {
        using var folder = new TempFolder();
        var dialogs = new FakeDialogs { TextAnswer = "Clean customers" };
        var vm = await OpenCustomers(folder, dialogs);
        vm.AddStepCommand.Execute("trim");
        vm.AddStepCommand.Execute("filter");
        var filter = (FilterStepViewModel)vm.Steps[1];
        filter.Column = "City";
        filter.Operator = Choices.Find(Choices.Operators, FilterOperator.Equals);
        filter.Value = "oulu";

        await vm.SavePresetCommand.ExecuteAsync(null);
        var preset = Assert.Single(vm.Presets);
        Assert.Equal("Clean customers", preset.Name);
        Assert.Equal("Saved the preset “Clean customers”.", vm.Status);

        vm.Steps.Clear();
        await vm.ApplyPresetCommand.ExecuteAsync(preset);
        Assert.Empty(dialogs.Confirmations);
        Assert.Equal(["trim", "filter"], vm.Steps.Select(s => s.Kind));
        Assert.Equal("oulu", ((FilterStepViewModel)vm.Steps[1]).Value);
        await Settle(vm);
        Assert.Equal(2, vm.ResultRows.Count);

        dialogs.PresetExportTarget = folder.File("shared.json");
        await vm.ExportPresetCommand.ExecuteAsync(preset);
        Assert.Equal("Clean customers", PresetSerializer.Deserialize(File.ReadAllText(folder.File("shared.json"))).Name);

        await vm.DeletePresetCommand.ExecuteAsync(preset);
        Assert.Empty(vm.Presets);
        Assert.True(dialogs.Confirmations[^1].Danger);

        dialogs.PresetToImport = folder.File("shared.json");
        await vm.ImportPresetCommand.ExecuteAsync(null);
        Assert.Equal("Clean customers", Assert.Single(vm.Presets).Name);
    }

    [Fact]
    public async Task Applying_a_preset_over_existing_steps_asks_first()
    {
        using var folder = new TempFolder();
        var dialogs = new FakeDialogs { ConfirmAnswer = false };
        var vm = await OpenCustomers(folder, dialogs);
        vm.AddStepCommand.Execute("sort");
        await vm.ApplyPresetCommand.ExecuteAsync(new Preset { Name = "Other", Steps = [new TrimStep()] });
        Assert.Equal(["sort"], vm.Steps.Select(s => s.Kind));
    }

    [Fact]
    public async Task Invalid_preset_files_are_refused_with_a_message()
    {
        using var folder = new TempFolder();
        var dialogs = new FakeDialogs { PresetToImport = folder.Write("bad.json", """{"name":"x","steps":[{"type":"runMacro"}]}""") };
        var vm = await OpenCustomers(folder, dialogs);
        await vm.ImportPresetCommand.ExecuteAsync(null);
        Assert.StartsWith("The preset file is not valid", vm.Status, StringComparison.Ordinal);
        Assert.Empty(vm.Presets);
    }

    [Fact]
    public async Task Warnings_about_the_files_are_shown_as_notes()
    {
        using var folder = new TempFolder();
        var vm = Factory.CreateViewModel(folder, new FakeDialogs());
        await vm.AddFilesAsync([folder.Write("broken.csv", "a,b\n1,2\nab\"c,3\n")]);
        Assert.True(vm.HasMessages);
        Assert.StartsWith("broken.csv: 1 row(s) have broken quotes", Assert.Single(vm.Messages), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Texts_follow_the_language()
    {
        using var folder = new TempFolder();
        var vm = await OpenCustomers(folder, new FakeDialogs(), "fi");
        vm.AddStepCommand.Execute("removeEmptyRows");
        await Settle(vm);
        Assert.Equal("4 riviä · 4 saraketta", vm.ResultSummary);
        Assert.Equal("Poista tyhjät rivit", vm.Steps[0].Title);

        vm.Language = Choices.Find(Choices.Languages, "en");
        Assert.Equal("4 rows · 4 columns", vm.ResultSummary);
        Assert.Equal("Remove empty rows", vm.Steps[0].Title);
    }

    [Fact]
    public void Step_view_models_round_trip_through_steps()
    {
        Step[] steps =
        [
            new TrimStep { Columns = ["A"], CollapseSpaces = true },
            new FindReplaceStep { Find = "x", Replace = "y", Columns = ["B"], MatchCase = true, WholeCell = true, UseRegex = true },
            new RemoveEmptyRowsStep { Enabled = false },
            new RemoveEmptyColumnsStep(),
            new RemoveDuplicatesStep { Columns = ["A", "B"], IgnoreCase = true, IgnoreSurroundingSpaces = true },
            new ColumnsStep { Items = [new ColumnItem { Source = "A", Name = "Alpha" }, new ColumnItem { Source = "B", Include = false }], KeepOtherColumns = false },
            new FilterStep { Column = "A", Operator = FilterOperator.LessOrEqual, Value = "5", MatchCase = true },
            new SortStep { Keys = [new SortKey { Column = "B", Descending = true, Mode = SortMode.Date }] },
        ];
        var preset = new Preset { Name = "x", Steps = steps };
        var again = new Preset { Name = "x", Steps = steps.Select(s => StepViewModel.FromStep(s).ToStep()).ToArray() };
        Assert.Equal(PresetSerializer.Serialize(preset), PresetSerializer.Serialize(again));
    }

    private const string Journeys = "Pvm;Mistä;Minne;Asia;Laji;Matka\n2.11.2026;Toimisto;Työmaa;Asennus;työajo;41\n31.11.2026;Toimisto;Työmaa;Asennus;työajo;18\n";

    private static async Task<(MainViewModel ViewModel, SuiteTemplateStepViewModel Template)> OpenJourneys(TempFolder folder, FakeDialogs dialogs)
    {
        var vm = Factory.CreateViewModel(folder, dialogs);
        await vm.AddFilesAsync([folder.Write("journeys.csv", Journeys)]);
        vm.AddStepCommand.Execute("suiteTemplate");
        var template = (SuiteTemplateStepViewModel)vm.Steps[0];
        template.Template = Choices.Find(Choices.SuiteTemplates, "mileage-tracker-journeys");
        await Settle(vm);
        return (vm, template);
    }

    [Fact]
    public async Task A_template_shows_what_it_found_and_exports_the_file_for_the_app()
    {
        using var folder = new TempFolder();
        var dialogs = new FakeDialogs { ExportTarget = folder.File("out.csv") };
        var (vm, template) = await OpenJourneys(folder, dialogs);

        Assert.Equal("Pvm", template.Fields.Single(f => f.Field.Key == "date").Source!.Column);
        Assert.Null(template.Fields.Single(f => f.Field.Key == "vehicle").Source!.Column);
        var purpose = template.Fields.Single(f => f.Field.Key == "purpose");
        Assert.Null(purpose.Source!.Column);
        purpose.Source = purpose.Options.Single(o => o.Column == "Asia");
        template.Fields.Single(f => f.Field.Key == "vehicle").Value = "Van";
        await Settle(vm);

        Assert.True(template.HasProblems);
        Assert.StartsWith("Row 3, Date “31.11.2026”: ", Assert.Single(template.Problems), StringComparison.Ordinal);
        Assert.False(vm.CanExport);
        Assert.True(vm.HasTemplate);
        Assert.False(vm.ShowsCsvSettings || vm.ShowsXlsxSettings);

        template.LeaveOut = true;
        vm.Format = Choices.Find(Choices.Formats, OutputFormat.Xlsx);
        await Settle(vm);
        await vm.ExportCommand.ExecuteAsync(null);
        Assert.Equal("Date,Vehicle,From,To,Purpose,Type,Distance km\r\n2026-11-02,Van,Toimisto,Työmaa,Asennus,business,41\r\n", await File.ReadAllTextAsync(folder.File("out.csv")));

        template.Enabled = false;
        await Settle(vm);
        Assert.False(vm.HasTemplate);
        Assert.True(vm.ShowsXlsxSettings);
        Assert.Null(template.Report);
    }

    [Fact]
    public async Task The_mistakes_of_a_template_are_saved_to_a_file()
    {
        using var folder = new TempFolder();
        var dialogs = new FakeDialogs { ExportTarget = folder.File("journeys.csv") };
        var (vm, template) = await OpenJourneys(folder, dialogs);

        // The file being read is never replaced.
        await vm.SaveMistakesCommand.ExecuteAsync(template);
        Assert.Equal(Journeys, await File.ReadAllTextAsync(folder.File("journeys.csv")));

        dialogs.ExportTarget = folder.Write("mistakes.csv", "keep me");
        dialogs.ConfirmAnswer = false;
        await vm.SaveMistakesCommand.ExecuteAsync(template);
        Assert.Equal("keep me", await File.ReadAllTextAsync(dialogs.ExportTarget));
        Assert.Single(dialogs.Confirmations);

        dialogs.ConfirmAnswer = true;
        await vm.SaveMistakesCommand.ExecuteAsync(template);
        Assert.StartsWith("Row,Column,Value,Mistake\r\n", await File.ReadAllTextAsync(dialogs.ExportTarget), StringComparison.Ordinal);
        Assert.Contains("mistakes.csv", vm.Status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_template_stays_the_last_step_and_there_is_one()
    {
        using var folder = new TempFolder();
        var (vm, template) = await OpenJourneys(folder, new FakeDialogs());
        vm.AddStepCommand.Execute("trim");
        vm.AddStepCommand.Execute("sort");
        vm.AddStepCommand.Execute("suiteTemplate");
        Assert.Equal(["trim", "sort", "suiteTemplate"], vm.Steps.Select(s => s.Kind));
        Assert.Same(template, vm.SelectedStep);

        // Moved by hand it says what is wrong.
        vm.MoveStepUpCommand.Execute(template);
        await Settle(vm);
        Assert.NotNull(template.Error);
        Assert.False(vm.CanExport);
    }

    [Fact]
    public async Task Choices_of_a_template_are_kept_in_a_step_and_cleared_with_the_app()
    {
        using var folder = new TempFolder();
        var (vm, template) = await OpenJourneys(folder, new FakeDialogs());
        var from = template.Fields.Single(f => f.Field.Key == "from");
        from.Source = from.Options.Single(o => o.Column == "Minne");
        await Settle(vm);
        // "Minne" was found for the destination, but a column chosen by hand is not taken twice by itself.
        Assert.Null(template.Fields.Single(f => f.Field.Key == "to").Source!.Column);

        var step = (SuiteTemplateStep)template.ToStep();
        Assert.Equal("Minne", step.Columns["from"]);
        var copy = (SuiteTemplateStep)StepViewModel.FromStep(step).ToStep();
        Assert.Equal(step.Columns, copy.Columns);
        Assert.Equal((step.Template, step.Language, step.Numbers, step.Dates), (copy.Template, copy.Language, copy.Numbers, copy.Dates));

        template.Template = Choices.Find(Choices.SuiteTemplates, "stock-counter-products");
        Assert.Empty(((SuiteTemplateStep)template.ToStep()).Columns);
    }
}
