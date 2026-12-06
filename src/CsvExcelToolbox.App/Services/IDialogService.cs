using CsvExcelToolbox.Core.Export;

namespace CsvExcelToolbox.App.Services;

/// <summary>The dialogs the application shows. The view models use this interface, so they can be tested without windows.</summary>
public interface IDialogService
{
    /// <summary>Lets the user choose CSV and Excel files. Returns local paths; empty when cancelled.</summary>
    Task<IReadOnlyList<string>> PickFilesToOpenAsync();

    /// <summary>Lets the user choose where to export. Returns null when cancelled.</summary>
    Task<string?> PickExportTargetAsync(string suggestedName, OutputFormat format);

    /// <summary>Lets the user choose a preset file to import. Returns null when cancelled.</summary>
    Task<string?> PickPresetToImportAsync();

    /// <summary>Lets the user choose where to save a preset file. Returns null when cancelled.</summary>
    Task<string?> PickPresetExportTargetAsync(string suggestedName);

    /// <summary>Asks a yes or no question. <paramref name="danger"/> shows the confirming button as destructive.</summary>
    Task<bool> ConfirmAsync(string title, string message, string confirm, bool danger);

    /// <summary>Asks for a line of text. Returns null when cancelled.</summary>
    Task<string?> AskTextAsync(string title, string prompt, string initial);
}
