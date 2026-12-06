using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using CsvExcelToolbox.App.ViewModels;

namespace CsvExcelToolbox.App.Views;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        AddHandler(DragDrop.DragEnterEvent, OnDragOver);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DragLeaveEvent, OnDragLeave);
        AddHandler(DragDrop.DropEvent, OnDrop);
    }

    private MainViewModel? ViewModel => DataContext as MainViewModel;

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        var hasFiles = e.DataTransfer.Contains(DataFormat.File);
        e.DragEffects = hasFiles ? DragDropEffects.Copy : DragDropEffects.None;
        this.FindControl<Border>("DropOverlay")!.IsVisible = hasFiles;
        e.Handled = true;
    }

    private void OnDragLeave(object? sender, DragEventArgs e) => this.FindControl<Border>("DropOverlay")!.IsVisible = false;

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        this.FindControl<Border>("DropOverlay")!.IsVisible = false;
        var paths = (e.DataTransfer.TryGetFiles() ?? []).Select(f => f.TryGetLocalPath()).OfType<string>().ToArray();
        e.Handled = true;
        if (paths.Length > 0 && ViewModel is { } vm)
        {
            await vm.AddFilesAsync(paths);
        }
    }

    private void OnAddStepClicked(object? sender, RoutedEventArgs e) => this.FindControl<DropDownButton>("AddStepButton")?.Flyout?.Hide();
}
