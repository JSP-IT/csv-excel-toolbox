using System.IO.Compression;
using CsvExcelToolbox.App.ViewModels;
using CsvExcelToolbox.Cli;
using CsvExcelToolbox.Core.Export;
using CsvExcelToolbox.Core.Presets;
using CsvExcelToolbox.Core.Suite;
using CsvExcelToolbox.Core.Transforms;

namespace CsvExcelToolbox.App.Tests;

/// <summary>The command-line tool gives the same files as the application, and exit codes that scripts can use.</summary>
public sealed class CommandLineToolTests
{
    private static readonly string Samples = Path.Combine(LocalizationTests.RepositoryRoot(), "samples");
    private static readonly string CleanCustomers = Path.Combine(Samples, "presets", "clean-customers.json");

    private static (int Code, string Output, string Error) Run(TempFolder folder, params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = Tool.Run(["--lang=en", .. args], output, error, folder.File("presets"), TestContext.Current.CancellationToken);
        return (code, output.ToString(), error.ToString());
    }

    /// <summary>Opens files, applies a preset and exports as a person does in the window.</summary>
    private static async Task ExportInApp(TempFolder folder, string[] files, string presetFile, string target, Action<MainViewModel>? choose = null)
    {
        var vm = Factory.CreateViewModel(folder, new FakeDialogs { ExportTarget = target });
        await vm.AddFilesAsync(files);
        await vm.ApplyPresetCommand.ExecuteAsync(PresetSerializer.Deserialize(await File.ReadAllTextAsync(presetFile)));
        choose?.Invoke(vm);
        await vm.RefreshNowAsync();
        await vm.ExportCommand.ExecuteAsync(null);
        Assert.StartsWith("Exported", vm.Status, StringComparison.Ordinal);
    }

    private static string WritePreset(TempFolder folder, string name, params Step[] steps) =>
        folder.Write(name + ".json", PresetSerializer.Serialize(new Preset { Name = name, Steps = steps }));

    /// <summary>The parts of a workbook. The archive around them has the time it was written.</summary>
    private static async Task<List<(string Name, string Text)>> Parts(string workbook)
    {
        var parts = new List<(string Name, string Text)>();
        using var archive = ZipFile.OpenRead(workbook);
        foreach (var entry in archive.Entries.OrderBy(e => e.FullName, StringComparer.Ordinal))
        {
            using var reader = new StreamReader(entry.Open());
            parts.Add((entry.FullName, await reader.ReadToEndAsync()));
        }
        return parts;
    }

    [Fact]
    public async Task Csv_is_the_same_as_from_the_application()
    {
        using var folder = new TempFolder();
        var customers = Path.Combine(Samples, "customers.csv");
        await ExportInApp(folder, [customers], CleanCustomers, folder.File("app.csv"));

        var (code, output, error) = Run(folder, "--preset", CleanCustomers, "--output", folder.File("tool.csv"), "--culture", "fi-FI", customers);

        Assert.Equal(0, code);
        Assert.Equal(await File.ReadAllBytesAsync(folder.File("app.csv")), await File.ReadAllBytesAsync(folder.File("tool.csv")));
        Assert.Matches(@"^Exported \d+ rows to .*tool\.csv\.\s*$", output);
        // The sample has a formula, which is protected as in the application, and a note tells about it.
        Assert.Contains("apostrophe", error, StringComparison.Ordinal);
        Assert.Contains("'=HYPERLINK", await File.ReadAllTextAsync(folder.File("tool.csv")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Merged_and_split_workbooks_are_the_same_as_from_the_application()
    {
        using var folder = new TempFolder();
        string[] files = [Path.Combine(Samples, "sales-2025.csv"), Path.Combine(Samples, "sales-2026.csv")];
        var preset = WritePreset(folder, "by-date", new SortStep { Keys = [new SortKey { Column = "Date" }] });
        Directory.CreateDirectory(folder.File("app"));
        Directory.CreateDirectory(folder.File("tool"));
        await ExportInApp(folder, files, preset, folder.File("app/sales.xlsx"), vm =>
        {
            vm.AddSourceColumn = true;
            vm.SourceColumnName = "File";
            vm.Format = Choices.Find(Choices.Formats, OutputFormat.Xlsx);
            vm.SplitMode = Choices.Find(Choices.SplitModes, SplitMode.ColumnValue);
            vm.SplitColumn = "Region";
        });

        var (code, output, _) = Run(
            folder, "-p", preset, "-o", folder.File("tool/sales.xlsx"), "--culture=fi-FI", "--source-column", "File", "--split-column", "Region", Path.Combine(Samples, "sales-202?.csv"));

        Assert.Equal(0, code);
        Assert.Contains(" files in ", output, StringComparison.Ordinal);
        var names = Directory.GetFiles(folder.File("app")).Select(Path.GetFileName).Order().ToArray();
        Assert.Contains("sales_North.xlsx", names);
        Assert.Equal(names, Directory.GetFiles(folder.File("tool")).Select(Path.GetFileName).Order());
        foreach (var name in names)
        {
            Assert.Equal(await Parts(Path.Combine(folder.File("app"), name!)), await Parts(Path.Combine(folder.File("tool"), name!)));
        }
    }

    [Fact]
    public async Task Reading_and_writing_settings_are_those_of_the_application()
    {
        using var folder = new TempFolder();
        var preset = WritePreset(folder, "nothing");
        var target = folder.File("out.csv");

        var (code, _, _) = Run(
            folder, "-p", preset, "-o", target, "--no-header", "--read-delimiter", "pipe", "--delimiter", ";", "--encoding", "utf-8", "--line-ending", "lf", "--split-rows", "1", folder.Write("a.txt", "1|2\n3|4\n"));

        Assert.Equal(0, code);
        Assert.Equal("Column 1;Column 2\n1;2\n", await File.ReadAllTextAsync(folder.File("out_001.csv")));
        Assert.Equal("Column 1;Column 2\n3;4\n", await File.ReadAllTextAsync(folder.File("out_002.csv")));
        Assert.False(File.Exists(target));
    }

    [Fact]
    public void A_preset_saved_in_the_application_is_found_by_its_name()
    {
        using var folder = new TempFolder();
        new PresetStore(folder.File("presets")).Save(new Preset { Name = "Monthly report", Steps = [new TrimStep()] });
        var file = folder.Write("a.csv", "Name\n Anna \n");

        Assert.Equal(0, Run(folder, "--preset", "Monthly report", "--output", folder.File("b.csv"), file).Code);
        Assert.Contains("\r\nAnna\r\n", File.ReadAllText(folder.File("b.csv")), StringComparison.Ordinal);

        var (code, _, error) = Run(folder, "--preset", "Weekly report", "--output", folder.File("c.csv"), file);
        Assert.Equal(1, code);
        Assert.StartsWith("Weekly report: There is no such preset", error, StringComparison.Ordinal);
    }

    [Fact]
    public void Existing_files_are_replaced_only_when_asked_and_files_being_read_never()
    {
        using var folder = new TempFolder();
        var preset = WritePreset(folder, "trim", new TrimStep());
        var file = folder.Write("a.csv", "Name\n Anna \n");
        var target = folder.Write("b.csv", "keep me");

        var (code, _, error) = Run(folder, "-p", preset, "-o", target, file);
        Assert.Equal(1, code);
        Assert.Contains("--overwrite", error, StringComparison.Ordinal);
        Assert.Equal("keep me", File.ReadAllText(target));

        Assert.Equal(0, Run(folder, "-p", preset, "-o", target, "--overwrite", file).Code);
        Assert.Contains("Anna", File.ReadAllText(target), StringComparison.Ordinal);

        Assert.Equal(1, Run(folder, "-p", preset, "-o", file, "--overwrite", file).Code);
        Assert.Equal("Name\n Anna \n", File.ReadAllText(file));
        Assert.Equal(["a.csv", "b.csv", "trim.json"], Directory.GetFiles(folder.Path).Select(Path.GetFileName).Order());
    }

    [Fact]
    public void Refused_input_gives_exit_code_1_and_names_the_problem()
    {
        using var folder = new TempFolder();
        var file = folder.Write("a.csv", "Name\nAnna\n");
        var target = folder.File("out.csv");
        var filter = WritePreset(folder, "filter", new TrimStep(), new FilterStep { Column = "City", Operator = FilterOperator.IsEmpty });
        var trim = WritePreset(folder, "trim", new TrimStep());

        Assert.Equal("Step 2: There is no column “City”.", Refused(filter, file));
        Assert.Equal(folder.File("missing.csv") + ": The file was not found.", Refused(trim, folder.File("missing.csv")));
        Assert.StartsWith(folder.File("a.pdf") + ": Not a CSV or Excel file", Refused(trim, folder.Write("a.pdf", "x")), StringComparison.Ordinal);
        Assert.StartsWith(folder.File("bad.xlsx") + ": The file is not an Excel workbook", Refused(trim, folder.Write("bad.xlsx", "x")), StringComparison.Ordinal);
        Assert.StartsWith(folder.File("bad.json") + ": The preset file is not valid", Refused(folder.Write("bad.json", """{"name":"x","steps":[{"type":"runMacro"}]}"""), file), StringComparison.Ordinal);
        Assert.False(File.Exists(target));

        string Refused(string preset, string input)
        {
            var (code, output, error) = Run(folder, "-p", preset, "-o", target, input);
            Assert.Equal(1, code);
            Assert.Empty(output);
            return error.Trim();
        }
    }

    [Theory]
    [InlineData("Give at least one", "-p", "p.json", "-o", "o.csv")]
    [InlineData("Give the preset", "-o", "o.csv", "a.csv")]
    [InlineData("Give the file to write", "-p", "p.json", "a.csv")]
    [InlineData("The output must be", "-p", "p.json", "-o", "o.txt", "a.csv")]
    [InlineData("Unknown option: --colour", "--colour", "a.csv")]
    [InlineData("Unknown option: --overwrite=no", "--overwrite=no", "a.csv")]
    [InlineData("The option --output needs a value", "a.csv", "--output")]
    [InlineData("The option --preset needs a value", "--preset", "--output", "o.csv", "a.csv")]
    [InlineData("The option --delimiter cannot be “x”", "--delimiter", "x")]
    [InlineData("The option --encoding cannot be “ascii”", "--encoding", "ascii")]
    [InlineData("The option --lang cannot be “sv”", "--lang", "sv")]
    [InlineData("Unknown culture: xx-QQ", "--culture", "xx-QQ")]
    [InlineData("The option --template cannot be “payroll”", "--template", "payroll")]
    [InlineData("The option --template-language cannot be “sv”", "--template-language", "sv")]
    [InlineData("--template-language needs --template", "-p", "p.json", "--template-language", "fi", "-o", "o.csv", "a.csv")]
    [InlineData("Rows per file must be", "--split-rows", "0")]
    [InlineData("Use only one of", "--split-rows", "5", "--split-column", "City")]
    public void Wrong_arguments_give_exit_code_2(string message, params string[] args)
    {
        using var folder = new TempFolder();
        var (code, output, error) = Run(folder, args);
        Assert.Equal(2, code);
        Assert.Empty(output);
        Assert.StartsWith(message, error, StringComparison.Ordinal);
        Assert.Contains("--help", error, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Templates))]
    public void The_examples_of_the_templates_are_what_the_tool_writes(string template, string language)
    {
        using var folder = new TempFolder();
        var examples = Path.Combine(Samples, "suite-templates", template);
        var target = folder.File("out.csv");
        var (code, _, error) = Run(folder, "--template", template, "--template-language", language, "--culture", "fi-FI", "-o", target, Path.Combine(examples, "source.csv"));
        Assert.True(code == 0, error);
        // The files that the apps have accepted. A change here means a new version of the template: see docs/suite-templates.md.
        var version = SuiteTemplates.Find(template)!.Version;
        Assert.Equal(File.ReadAllText(Path.Combine(examples, $"v{version}-{language}.csv")), File.ReadAllText(target));
        Assert.Equal(File.ReadAllBytes(Path.Combine(examples, $"v{version}-{language}.csv")), File.ReadAllBytes(target));
    }

    public static TheoryData<string, string> Templates => [.. SuiteTemplates.All.SelectMany(t => new TheoryDataRow<string, string>[] { (t.Id, "en"), (t.Id, "fi") })];

    [Fact]
    public async Task A_template_gives_the_same_file_as_the_application()
    {
        using var folder = new TempFolder();
        var source = Path.Combine(Samples, "suite-templates", "mileage-tracker-journeys", "source.csv");
        var preset = WritePreset(folder, "journeys", new TrimStep(), new SuiteTemplateStep { Template = "mileage-tracker-journeys", Language = "fi" });
        await ExportInApp(folder, [source], preset, folder.File("app.csv"));

        Assert.Equal(0, Run(folder, "-p", preset, "-o", folder.File("tool.csv"), source).Code);
        Assert.Equal(await File.ReadAllBytesAsync(folder.File("app.csv")), await File.ReadAllBytesAsync(folder.File("tool.csv")));
    }

    [Fact]
    public void Mistakes_found_by_a_template_are_told_and_saved_and_nothing_is_written()
    {
        using var folder = new TempFolder();
        var source = Path.Combine(Samples, "suite-templates", "journeys-with-mistakes.csv");
        var target = folder.File("out.csv");
        var report = folder.File("mistakes.csv");
        string[] args = ["--template", "mileage-tracker-journeys", "--report", report, "-o", target, source];

        var (code, output, error) = Run(folder, args);

        Assert.Equal(1, code);
        Assert.Empty(output);
        Assert.Contains("Row 4, Date “2026-11-31”: ", error, StringComparison.Ordinal);
        Assert.Contains("Row 6, Purpose: A value is needed.", error, StringComparison.Ordinal);
        Assert.Contains("mistakes.csv", error, StringComparison.Ordinal);
        Assert.False(File.Exists(target));
        Assert.StartsWith("Row,Column,Value,Mistake\r\n4,Date,2026-11-31,", File.ReadAllText(report), StringComparison.Ordinal);

        // The list is not replaced without asking, and it never replaces the file being read.
        File.WriteAllText(report, "keep me");
        Assert.Contains("--overwrite", Run(folder, args).Error, StringComparison.Ordinal);
        Assert.Equal("keep me", File.ReadAllText(report));
        var copy = folder.Write("copy.csv", File.ReadAllText(source));
        Assert.Equal(1, Run(folder, "--template", "mileage-tracker-journeys", "--report", copy, "-o", target, "--overwrite", copy).Code);
        Assert.Equal(File.ReadAllText(source), File.ReadAllText(copy));
        Assert.Equal(1, Run(folder, "--template", "mileage-tracker-journeys", "--report", target, "-o", target, source).Code);
        Assert.False(File.Exists(target));
    }

    [Fact]
    public void A_template_is_not_combined_with_settings_that_it_decides()
    {
        using var folder = new TempFolder();
        var file = folder.Write("a.csv", "Name\nCoffee\n");
        string[] args = ["--template", "stock-counter-products", "-o", folder.File("out.csv"), file];

        var (code, _, error) = Run(folder, ["--delimiter", "tab", .. args]);
        Assert.Equal(1, code);
        Assert.Contains("--delimiter", error, StringComparison.Ordinal);
        Assert.Equal(1, Run(folder, "--template", "stock-counter-products", "-o", folder.File("out.xlsx"), file).Code);
        Assert.Equal(1, Run(folder, "-p", WritePreset(folder, "trim", new TrimStep()), "--report", folder.File("r.csv"), "-o", folder.File("out.csv"), file).Code);
        Assert.Equal(["a.csv", "trim.json"], Directory.GetFiles(folder.Path).Select(Path.GetFileName).Order());

        Assert.Equal(0, Run(folder, args).Code);
        Assert.Equal("Name\r\nCoffee\r\n", File.ReadAllText(folder.File("out.csv")));
    }

    [Fact]
    public void Help_and_messages_are_in_both_languages()
    {
        using var folder = new TempFolder();
        using var output = new StringWriter();
        using var error = new StringWriter();
        Assert.Equal(0, Tool.Run(["--help", "--lang", "fi"], output, error, folder.Path, TestContext.Current.CancellationToken));
        Assert.Contains("Esimerkkejä:", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("Examples:", Run(folder, "--help").Output, StringComparison.Ordinal);
        Assert.Matches(@"^csv-toolbox \d+\.\d+\.\d+\s*$", Run(folder, "--version").Output);

        // The language is followed also when it comes after the argument that is wrong.
        Assert.Equal(2, Tool.Run(["--colour", "--lang", "fi"], output, error, folder.Path, TestContext.Current.CancellationToken));
        Assert.StartsWith("Tuntematon valitsin: --colour", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Stopping_writes_nothing()
    {
        using var folder = new TempFolder();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var preset = WritePreset(folder, "trim", new TrimStep());
        var file = folder.Write("a.csv", "Name\nAnna\n");
        Assert.Equal(1, Tool.Run(["-p", preset, "-o", folder.File("b.csv"), file], output, error, folder.Path, new CancellationToken(canceled: true)));
        Assert.Equal(["a.csv", "trim.json"], Directory.GetFiles(folder.Path).Select(Path.GetFileName).Order());
    }

    [Fact]
    public void The_tool_has_no_network_and_no_window()
    {
        var names = new[] { typeof(Tool).Assembly, typeof(Exporter).Assembly }
            .SelectMany(a => a.GetReferencedAssemblies().Select(r => r.Name ?? string.Empty))
            .ToArray();
        Assert.NotEmpty(names);
        Assert.DoesNotContain(names, n => n == "CsvExcelToolbox" || n.StartsWith("Avalonia", StringComparison.Ordinal) || n.StartsWith("System.Net", StringComparison.Ordinal));
    }
}
