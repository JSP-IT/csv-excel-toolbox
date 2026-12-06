using System.Globalization;
using Avalonia;
using Avalonia.Headless;
using CsvExcelToolbox.App.Localization;
using CsvExcelToolbox.App.Services;
using CsvExcelToolbox.App.ViewModels;
using CsvExcelToolbox.Core.Export;
using CsvExcelToolbox.Core.Presets;

namespace CsvExcelToolbox.App.Tests;

/// <summary>Dialogs that answer as the test says, and remember what they were asked.</summary>
internal sealed class FakeDialogs : IDialogService
{
    public Queue<IReadOnlyList<string>> FilesToOpen { get; } = new();

    public string? ExportTarget { get; set; }

    public string? PresetToImport { get; set; }

    public string? PresetExportTarget { get; set; }

    public bool ConfirmAnswer { get; set; } = true;

    public string? TextAnswer { get; set; }

    public List<(string Title, string Message, bool Danger)> Confirmations { get; } = [];

    public Task<IReadOnlyList<string>> PickFilesToOpenAsync() => Task.FromResult(FilesToOpen.Count > 0 ? FilesToOpen.Dequeue() : []);

    public Task<string?> PickExportTargetAsync(string suggestedName, OutputFormat format) => Task.FromResult(ExportTarget);

    public Task<string?> PickPresetToImportAsync() => Task.FromResult(PresetToImport);

    public Task<string?> PickPresetExportTargetAsync(string suggestedName) => Task.FromResult(PresetExportTarget);

    public Task<bool> ConfirmAsync(string title, string message, string confirm, bool danger)
    {
        Confirmations.Add((title, message, danger));
        return Task.FromResult(ConfirmAnswer);
    }

    public Task<string?> AskTextAsync(string title, string prompt, string initial) => Task.FromResult(TextAnswer);
}

/// <summary>A folder that is deleted after the test.</summary>
internal sealed class TempFolder : IDisposable
{
    public TempFolder()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "csv-excel-toolbox-app-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public string Write(string name, string text)
    {
        var path = File(name);
        System.IO.File.WriteAllText(path, text);
        return path;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}

internal static class Factory
{
    public static MainViewModel CreateViewModel(TempFolder folder, FakeDialogs dialogs, string language = "en")
    {
        Loc.Instance.SetLanguage(language);
        return new MainViewModel(dialogs, new PresetStore(System.IO.Path.Combine(folder.Path, "presets")), CultureInfo.GetCultureInfo("fi-FI"))
        {
            RefreshDelay = TimeSpan.Zero,
        };
    }

    public const string Customers = "Name;City;Email;Spent\n Anna Virtanen ;Oulu;anna@example.com;120,50\nPekka Korhonen;Helsinki;pekka@example.com;80\nanna virtanen;oulu;ANNA@example.com;120,50\n;;;\nMari Nieminen;Turku;mari@example.com;300\n";
}

/// <summary>The application without a screen, for tests that need windows and rendering.</summary>
public static class HeadlessApp
{
    private static readonly Lazy<HeadlessUnitTestSession> LazySession = new(() =>
    {
        App.DataFolder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "csv-excel-toolbox-app-tests", "data-" + Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
        return HeadlessUnitTestSession.StartNew(typeof(HeadlessApp));
    });

    public static HeadlessUnitTestSession Session => LazySession.Value;

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseSkia()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
