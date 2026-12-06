using System.Globalization;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using CsvExcelToolbox.App.Localization;
using CsvExcelToolbox.App.Services;
using CsvExcelToolbox.App.ViewModels;
using CsvExcelToolbox.App.Views;
using CsvExcelToolbox.Core.Presets;

namespace CsvExcelToolbox.App;

public sealed class App : Application
{
    /// <summary>The folder for settings and presets. Tests and screenshots use their own folder.</summary>
    public static string DataFolder { get; set; } = AppSettings.DefaultFolder;

    /// <summary>Files given on the command line, opened at start.</summary>
    public static IReadOnlyList<string> StartupFiles { get; set; } = [];

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = CreateMainWindow(out var viewModel);
            desktop.MainWindow = window;
            if (StartupFiles.Count > 0)
            {
                window.Opened += async (_, _) => await viewModel.AddFilesAsync(StartupFiles);
            }
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Creates the main window with the saved settings applied.</summary>
    public MainWindow CreateMainWindow(out MainViewModel viewModel)
    {
        var settings = AppSettings.Load(DataFolder);
        Loc.Instance.SetLanguage(string.IsNullOrEmpty(settings.Language) ? Loc.LanguageFor(CultureInfo.CurrentUICulture) : settings.Language);
        ApplyTheme(settings.Theme);

        var window = new MainWindow();
        var dialogs = new DialogService(window);
        viewModel = new MainViewModel(dialogs, new PresetStore(Path.Combine(DataFolder, "presets")), CultureInfo.CurrentCulture)
        {
            Theme = Choices.Find(Choices.Themes, settings.Theme),
        };
        var vm = viewModel;
        vm.AppearanceChanged += (_, _) =>
        {
            ApplyTheme(vm.Theme.Value);
            new AppSettings { Language = vm.Language.Value, Theme = vm.Theme.Value }.Save(DataFolder);
        };
        window.DataContext = viewModel;
        return window;
    }

    public void ApplyTheme(string theme) => RequestedThemeVariant = theme switch
    {
        "light" => ThemeVariant.Light,
        "dark" => ThemeVariant.Dark,
        _ => ThemeVariant.Default,
    };
}
