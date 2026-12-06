using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using CsvExcelToolbox.App.Localization;
using CsvExcelToolbox.Core.Export;

namespace CsvExcelToolbox.App.Services;

/// <summary>The dialogs of the desktop application: the system file pickers and simple message windows.</summary>
public sealed class DialogService(Window owner) : IDialogService
{
    private static Loc L => Loc.Instance;

    private static FilePickerFileType Tables => new(L["filetype.tables"]) { Patterns = ["*.csv", "*.tsv", "*.txt", "*.xlsx", "*.xlsm"] };

    private static FilePickerFileType Csv => new(L["filetype.csv"]) { Patterns = ["*.csv"], MimeTypes = ["text/csv"] };

    private static FilePickerFileType Xlsx => new(L["filetype.xlsx"]) { Patterns = ["*.xlsx"], MimeTypes = ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"] };

    private static FilePickerFileType PresetFiles => new(L["filetype.preset"]) { Patterns = ["*.json"], MimeTypes = ["application/json"] };

    private static FilePickerFileType All => new(L["filetype.all"]) { Patterns = ["*"] };

    public async Task<IReadOnlyList<string>> PickFilesToOpenAsync()
    {
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = L["dialog.open.title"],
            AllowMultiple = true,
            FileTypeFilter = [Tables, All],
        });
        return files.Select(f => f.TryGetLocalPath()).OfType<string>().ToArray();
    }

    public async Task<string?> PickExportTargetAsync(string suggestedName, OutputFormat format)
    {
        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = L["dialog.export.title"],
            SuggestedFileName = suggestedName,
            DefaultExtension = format == OutputFormat.Csv ? "csv" : "xlsx",
            FileTypeChoices = [format == OutputFormat.Csv ? Csv : Xlsx],
            // The application asks itself, and says more clearly when an original file would be replaced.
            ShowOverwritePrompt = false,
        });
        return file?.TryGetLocalPath();
    }

    public async Task<string?> PickPresetToImportAsync()
    {
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = L["dialog.importPreset.title"],
            AllowMultiple = false,
            FileTypeFilter = [PresetFiles],
        });
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public async Task<string?> PickPresetExportTargetAsync(string suggestedName)
    {
        var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = L["dialog.exportPreset.title"],
            SuggestedFileName = suggestedName,
            DefaultExtension = "json",
            FileTypeChoices = [PresetFiles],
            ShowOverwritePrompt = true,
        });
        return file?.TryGetLocalPath();
    }

    public async Task<bool> ConfirmAsync(string title, string message, string confirm, bool danger)
    {
        var window = CreateDialog(title);
        var confirmButton = new Button { Content = confirm, Classes = { danger ? "danger" : "accent" } };
        // A destructive choice is never the default: Enter cancels.
        var cancelButton = new Button { Content = L["dialog.cancel"], IsDefault = danger, IsCancel = true };
        confirmButton.IsDefault = !danger;
        confirmButton.Click += (_, _) => window.Close(true);
        cancelButton.Click += (_, _) => window.Close(false);
        window.Content = Layout(new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap, MaxWidth = 460 }, confirmButton, cancelButton);
        return await window.ShowDialog<bool?>(owner) == true;
    }

    public async Task<string?> AskTextAsync(string title, string prompt, string initial)
    {
        var window = CreateDialog(title);
        var box = new TextBox { Text = initial, MaxLength = 100, Width = 360 };
        var ok = new Button { Content = L["dialog.ok"], Classes = { "accent" }, IsDefault = true };
        var cancel = new Button { Content = L["dialog.cancel"], IsCancel = true };
        ok.Click += (_, _) => window.Close(box.Text);
        cancel.Click += (_, _) => window.Close(null);
        var body = new StackPanel { Spacing = 6, Children = { new TextBlock { Text = prompt }, box } };
        window.Content = Layout(body, ok, cancel);
        window.Opened += (_, _) => box.Focus();
        return await window.ShowDialog<string?>(owner);
    }

    private static Window CreateDialog(string title) => new()
    {
        Title = title,
        SizeToContent = SizeToContent.WidthAndHeight,
        CanResize = false,
        ShowInTaskbar = false,
        WindowStartupLocation = WindowStartupLocation.CenterOwner,
        MinWidth = 360,
    };

    private static StackPanel Layout(Control body, Button primary, Button secondary)
    {
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { secondary, primary } };
        return new StackPanel { Margin = new Avalonia.Thickness(20), Spacing = 18, Children = { body, buttons } };
    }
}
