using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;
using CsvExcelToolbox.App.ViewModels;
using CsvExcelToolbox.App.Views;
using CsvExcelToolbox.Core.Export;
using CsvExcelToolbox.Core.Transforms;

namespace CsvExcelToolbox.App.Tests;

/// <summary>
/// Renders the screenshots of the documentation from the sample files. Runs only when the environment variable
/// CSV_TOOLBOX_SCREENSHOTS names the output folder: the command is in CONTRIBUTING.md.
/// The English screenshots also get Finnish versions with the same steps and the Finnish twins of the sample files
/// (products-fi.xlsx) in the subfolder <c>fi</c> under the same file names.
/// </summary>
public sealed class Screenshots
{
    private static string? Output => Environment.GetEnvironmentVariable("CSV_TOOLBOX_SCREENSHOTS");

    private static string Samples
    {
        get
        {
            var folder = new DirectoryInfo(AppContext.BaseDirectory);
            while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "samples")))
            {
                folder = folder.Parent;
            }
            return Path.Combine(folder!.FullName, "samples");
        }
    }

    private static async Task<(MainWindow Window, MainViewModel ViewModel)> Open(string language, string theme, params string[] files)
    {
        var app = (App)Application.Current!;
        var window = app.CreateMainWindow(out var vm);
        vm.RefreshDelay = TimeSpan.Zero;
        vm.Language = Choices.Find(Choices.Languages, language);
        vm.Theme = Choices.Find(Choices.Themes, theme);
        window.Show();
        if (files.Length > 0)
        {
            await vm.AddFilesAsync(files.Select(f => Path.Combine(Samples, f)));
        }
        return (window, vm);
    }

    private static async Task Save(MainWindow window, MainViewModel vm, string name, string folder = "")
    {
        await vm.Refreshing;
        await vm.RefreshNowAsync();
        for (var i = 0; i < 5; i++)
        {
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(30);
        }
        using var frame = window.CaptureRenderedFrame()!;
        var output = Path.Combine(Output!, folder);
        Directory.CreateDirectory(output);
        frame.Save(Path.Combine(output, name), Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        window.Close();
    }

    [Fact]
    public Task Render() => HeadlessApp.Session.Dispatch(async () =>
    {
        Assert.SkipWhen(string.IsNullOrEmpty(Output), "Set CSV_TOOLBOX_SCREENSHOTS to render the screenshots.");

        // 1. The start screen.
        var (window, vm) = await Open("en", "light");
        await Save(window, vm, "start.png");

        await CleanCustomers("en", "");

        // 3. Merging two years of sales in Finnish (the Finnish twins of the sales samples), split into workbooks by region.
        (window, vm) = await Open("fi", "light", "sales-2025-fi.csv", "sales-2026-fi.csv");
        // The table scrolls sideways and down: 23 px more height makes the last visible row whole, so the horizontal
        // scroll bar, drawn over the rows, does not cover a half row.
        window.Height = 883;
        vm.AddSourceColumn = true;
        vm.SourceColumnName = "Tiedosto";
        vm.AddStepCommand.Execute("sort");
        await vm.RefreshNowAsync();
        ((SortStepViewModel)vm.Steps[0]).Keys[0].Column = "Päivämäärä";
        vm.Format = Choices.Find(Choices.Formats, OutputFormat.Xlsx);
        vm.SplitMode = Choices.Find(Choices.SplitModes, SplitMode.ColumnValue);
        vm.SplitColumn = "Alue";
        await Save(window, vm, "merge-split-fi.png");

        await WorkbookDark("en", "");
        await JourneysWithMistakes("en", "");

        // The Finnish versions of the English screenshots, with the same steps and the Finnish twins of the files.
        (window, vm) = await Open("fi", "light");
        await Save(window, vm, "start.png", "fi");
        await CleanCustomers("fi", "fi");
        await JourneysWithMistakes("fi", "fi");
        vm = await WorkbookDark("fi", "fi");

        vm.Theme = Choices.Find(Choices.Themes, "system");
        return true;
    }, TestContext.Current.CancellationToken);

    /// <summary>2. Cleaning a customer list exported from Finnish Excel.</summary>
    private static async Task CleanCustomers(string language, string folder)
    {
        var (window, vm) = await Open(language, "light", "customers.csv");
        vm.AddStepCommand.Execute("trim");
        ((TrimStepViewModel)vm.Steps[0]).CollapseSpaces = true;
        vm.AddStepCommand.Execute("removeEmptyRows");
        vm.AddStepCommand.Execute("removeDuplicates");
        await vm.RefreshNowAsync();
        var duplicates = (RemoveDuplicatesStepViewModel)vm.Steps[2];
        duplicates.IgnoreCase = true;
        duplicates.Columns.Items.Single(c => c.Name == "Sähköposti").IsChecked = true;
        vm.AddStepCommand.Execute("sort");
        await vm.RefreshNowAsync();
        var sort = (SortStepViewModel)vm.Steps[3];
        sort.Keys[0].Column = "Ostot €";
        sort.Keys[0].Descending = true;
        sort.Keys[0].Mode = Choices.Find(Choices.SortModes, SortMode.Number);
        vm.SelectedStep = duplicates;
        await Save(window, vm, "clean-customers.png", folder);
    }

    /// <summary>5. Journeys for Mileage Tracker, with mistakes to correct: journeys-with-mistakes.csv, or its Finnish twin.</summary>
    private static async Task JourneysWithMistakes(string language, string folder)
    {
        var (window, vm) = await Open(language, "light", "suite-templates/journeys-with-mistakes" + (language == "fi" ? "-fi" : "") + ".csv");
        // High enough for the list of mistakes and the settings under it.
        window.Height = 1240;
        vm.AddStepCommand.Execute("suiteTemplate");
        await vm.RefreshNowAsync();
        ((SuiteTemplateStepViewModel)vm.Steps[0]).Template = Choices.Find(Choices.SuiteTemplates, "mileage-tracker-journeys");
        await Save(window, vm, "suite-template.png", folder);
    }

    /// <summary>
    /// 4. A workbook with formulas, filtered, in the dark theme: products.xlsx, or its Finnish twin products-fi.xlsx.
    /// Returns the view model of the closed window.
    /// </summary>
    private static async Task<MainViewModel> WorkbookDark(string language, string folder)
    {
        var fi = language == "fi";
        var inStock = fi ? "Varastossa" : "In stock";
        var (window, vm) = await Open(language, "dark", fi ? "products-fi.xlsx" : "products.xlsx");
        vm.AddStepCommand.Execute("filter");
        await vm.RefreshNowAsync();
        var filter = (FilterStepViewModel)vm.Steps[0];
        filter.Column = inStock;
        filter.Operator = Choices.Find(Choices.Operators, FilterOperator.GreaterThan);
        filter.Value = "0";
        vm.AddStepCommand.Execute("columns");
        await vm.RefreshNowAsync();
        var columns = (ColumnsStepViewModel)vm.Steps[1];
        columns.Items.Single(i => i.Source == (fi ? "Varaston arvo" : "Stock value")).Include = false;
        columns.Items.Single(i => i.Source == inStock).Name = fi ? "Saldo" : "Stock";
        vm.SelectedStep = filter;
        await Save(window, vm, "workbook-dark.png", folder);
        return vm;
    }
}
