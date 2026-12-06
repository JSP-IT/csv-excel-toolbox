using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CsvExcelToolbox.App.ViewModels;
using CsvExcelToolbox.App.Views;

namespace CsvExcelToolbox.App.Tests;

public sealed class WindowTests
{
    private static (MainWindow Window, MainViewModel ViewModel) Show(string language = "en")
    {
        var app = (App)Application.Current!;
        var window = app.CreateMainWindow(out var vm);
        vm.RefreshDelay = TimeSpan.Zero;
        vm.Language = Choices.Find(Choices.Languages, language);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, vm);
    }

    private static IEnumerable<string> Texts(Visual root) =>
        root.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text ?? string.Empty);

    [Fact]
    public Task The_start_screen_invites_to_drop_files() => HeadlessApp.Session.Dispatch(() =>
    {
        var (window, _) = Show();
        Assert.True(window.FindControl<Border>("DropHint")!.IsVisible);
        Assert.Contains("Drop CSV or Excel files here", Texts(window));
        window.Close();
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Opened_files_show_in_the_tables() => HeadlessApp.Session.Dispatch(async () =>
    {
        using var folder = new TempFolder();
        var (window, vm) = Show();
        await vm.AddFilesAsync([folder.Write("customers.csv", Factory.Customers)]);
        Dispatcher.UIThread.RunJobs();

        var table = window.FindControl<TableView>("ResultTable")!;
        Assert.Equal(["Name", "City", "Email", "Spent"], table.Columns.Select(c => c.Header as string));
        Assert.Equal(5, table.ItemCount);
        Assert.False(window.FindControl<Border>("DropHint")!.IsVisible);
        Assert.Contains("customers.csv", Texts(window));
        window.Close();
        return true;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Choosing_a_step_shows_its_settings() => HeadlessApp.Session.Dispatch(async () =>
    {
        using var folder = new TempFolder();
        var (window, vm) = Show();
        await vm.AddFilesAsync([folder.Write("customers.csv", Factory.Customers)]);
        vm.AddStepCommand.Execute("findReplace");
        await vm.RefreshNowAsync();
        Dispatcher.UIThread.RunJobs();

        var editor = window.FindControl<ContentControl>("StepEditor")!;
        Assert.Contains(editor.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Replace with");
        Assert.Contains(editor.GetVisualDescendants().OfType<CheckBox>(), c => c.Content as string == "Spent");
        window.Close();
        return true;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task The_language_can_be_changed_while_running() => HeadlessApp.Session.Dispatch(() =>
    {
        var (window, vm) = Show();
        vm.Language = Choices.Find(Choices.Languages, "fi");
        Dispatcher.UIThread.RunJobs();
        Assert.Contains("Pudota CSV- tai Excel-tiedostoja tähän", Texts(window));
        Assert.Equal("CSV- ja Excel-työkalut", window.Title);
        vm.Language = Choices.Find(Choices.Languages, "en");
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("CSV and Excel Toolbox", window.Title);
        window.Close();
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task Files_can_be_dropped_on_the_window() => HeadlessApp.Session.Dispatch(async () =>
    {
        using var folder = new TempFolder();
        var (window, vm) = Show();
        var path = folder.Write("dropped.csv", "A,B\n1,2\n");
        var data = new DataTransfer();
        var file = await window.StorageProvider.TryGetFileFromPathAsync(path);
        Assert.NotNull(file);
        data.Add(DataTransferItem.CreateFile(file));

        window.DragDrop(new Point(600, 400), RawDragEventType.DragEnter, data, DragDropEffects.Copy);
        Assert.True(window.FindControl<Border>("DropOverlay")!.IsVisible);
        window.DragDrop(new Point(600, 400), RawDragEventType.Drop, data, DragDropEffects.Copy);
        for (var i = 0; i < 100 && (vm.Sources.Count == 0 || vm.Sources.Any(s => s.Table is null)); i++)
        {
            await Task.Delay(20);
            Dispatcher.UIThread.RunJobs();
        }
        await vm.Refreshing;

        Assert.Equal("dropped.csv", Assert.Single(vm.Sources).FileName);
        Assert.False(window.FindControl<Border>("DropOverlay")!.IsVisible);
        window.Close();
        return true;
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task The_window_renders() => HeadlessApp.Session.Dispatch(() =>
    {
        var (window, _) = Show();
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        Assert.True(frame!.PixelSize.Width >= 1040);
        window.Close();
    }, TestContext.Current.CancellationToken);

    [Fact]
    public Task The_theme_can_be_changed() => HeadlessApp.Session.Dispatch(() =>
    {
        var (window, vm) = Show();
        vm.Theme = Choices.Find(Choices.Themes, "dark");
        Assert.Equal(Avalonia.Styling.ThemeVariant.Dark, Application.Current!.RequestedThemeVariant);
        vm.Theme = Choices.Find(Choices.Themes, "system");
        Assert.Equal(Avalonia.Styling.ThemeVariant.Default, Application.Current!.RequestedThemeVariant);
        window.Close();
    }, TestContext.Current.CancellationToken);
}
