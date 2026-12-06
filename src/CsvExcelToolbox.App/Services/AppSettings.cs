using System.Text;
using System.Text.Json;

namespace CsvExcelToolbox.App.Services;

/// <summary>The user's choices that are kept between sessions. Stored as JSON in the application data folder.</summary>
public sealed class AppSettings
{
    public string Language { get; set; } = string.Empty;

    /// <summary>"system", "light" or "dark".</summary>
    public string Theme { get; set; } = "system";

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>The folder for settings and presets: %APPDATA%\CsvExcelToolbox, ~/.config/CsvExcelToolbox or ~/Library/Application Support/CsvExcelToolbox.</summary>
    public static string DefaultFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create), "CsvExcelToolbox");

    public static AppSettings Load(string folder)
    {
        var path = Path.Combine(folder, "settings.json");
        try
        {
            if (File.Exists(path) && new FileInfo(path).Length < 64 * 1024)
            {
                var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options);
                if (settings is not null)
                {
                    settings.Language ??= string.Empty;
                    settings.Theme = settings.Theme is "light" or "dark" ? settings.Theme : "system";
                    return settings;
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            // Damaged settings fall back to the defaults.
        }
        return new AppSettings();
    }

    public void Save(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "settings.json");
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(this, Options), new UTF8Encoding(false));
            File.Move(path + ".tmp", path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Not being able to remember a setting is not worth interrupting the user for.
        }
    }
}
