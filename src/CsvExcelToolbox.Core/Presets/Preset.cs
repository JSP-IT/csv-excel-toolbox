using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CsvExcelToolbox.Core.Suite;
using CsvExcelToolbox.Core.Transforms;

namespace CsvExcelToolbox.Core.Presets;

/// <summary>A named list of steps that can be applied to other files.</summary>
public sealed record Preset
{
    public const int CurrentVersion = 1;

    public int Version { get; init; } = CurrentVersion;

    public string Name { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public IReadOnlyList<Step> Steps { get; init; } = [];
}

/// <summary>
/// Reads and writes presets as JSON. Reading validates everything: unknown step types, invalid regular expressions,
/// over-long texts and too many items are refused, so a preset file from someone else cannot break the application.
/// </summary>
public static class PresetSerializer
{
    public const int MaxFileBytes = 1024 * 1024;
    public const int MaxSteps = 100;
    public const int MaxNameLength = 100;
    public const int MaxDescriptionLength = 1000;
    public const int MaxTextLength = 10_000;
    public const int MaxColumnNameLength = 1000;
    public const int MaxListItems = 16_384;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        AllowOutOfOrderMetadataProperties = true,
        MaxDepth = 16,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    public static string Serialize(Preset preset) => JsonSerializer.Serialize(preset, Options);

    public static Preset Deserialize(string json)
    {
        if (Encoding.UTF8.GetByteCount(json) > MaxFileBytes)
        {
            throw new ToolboxException("presetTooLarge");
        }
        Preset? preset;
        try
        {
            preset = JsonSerializer.Deserialize<Preset>(json, Options);
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            throw new ToolboxException(new UserMessage("presetInvalid", e.Message), e);
        }
        if (preset is null)
        {
            throw new ToolboxException("presetInvalid", "null");
        }
        Validate(preset);
        return preset;
    }

    public static void Validate(Preset preset)
    {
        if (preset.Version > Preset.CurrentVersion)
        {
            throw new ToolboxException("presetNewerVersion");
        }
        Text(preset.Name, MaxNameLength, "name", required: true);
        Text(preset.Description, MaxDescriptionLength, "description");
        if (preset.Steps is null || preset.Steps.Count > MaxSteps)
        {
            throw new ToolboxException("presetInvalid", "steps");
        }
        for (var i = 0; i < preset.Steps.Count; i++)
        {
            var step = preset.Steps[i] ?? throw new ToolboxException("presetInvalid", $"steps[{i}]");
            ValidateStep(step, $"steps[{i}]");
        }
    }

    private static void ValidateStep(Step step, string path)
    {
        switch (step)
        {
            case TrimStep s:
                Columns(s.Columns, path);
                break;
            case FindReplaceStep s:
                Text(s.Find, MaxTextLength, $"{path}.find", required: true);
                Text(s.Replace, MaxTextLength, $"{path}.replace");
                Columns(s.Columns, path);
                break;
            case RemoveEmptyRowsStep or RemoveEmptyColumnsStep:
                break;
            case RemoveDuplicatesStep s:
                Columns(s.Columns, path);
                break;
            case ColumnsStep s:
                if (s.Items is null || s.Items.Count > MaxListItems)
                {
                    throw new ToolboxException("presetInvalid", $"{path}.items");
                }
                foreach (var item in s.Items)
                {
                    if (item is null)
                    {
                        throw new ToolboxException("presetInvalid", $"{path}.items");
                    }
                    Text(item.Source, MaxColumnNameLength, $"{path}.items.source", required: true);
                    Text(item.Name, MaxColumnNameLength, $"{path}.items.name");
                }
                break;
            case FilterStep s:
                Text(s.Column, MaxColumnNameLength, $"{path}.column", required: true);
                Text(s.Value, MaxTextLength, $"{path}.value");
                break;
            case SortStep s:
                if (s.Keys is null || s.Keys.Count > 20)
                {
                    throw new ToolboxException("presetInvalid", $"{path}.keys");
                }
                foreach (var key in s.Keys)
                {
                    Text(key?.Column, MaxColumnNameLength, $"{path}.keys.column", required: true);
                }
                break;
            case SuiteTemplateStep s:
                Text(s.Template, MaxNameLength, $"{path}.template", required: true);
                Text(s.Language, MaxNameLength, $"{path}.language", required: true);
                Texts(s.Columns, MaxColumnNameLength, $"{path}.columns");
                Texts(s.Values, MaxTextLength, $"{path}.values");
                break;
            default:
                throw new ToolboxException("presetInvalid", path);
        }
        try
        {
            step.Validate();
        }
        catch (ToolboxException e)
        {
            throw new ToolboxException(new UserMessage("presetInvalid", $"{path}: {e.UserMessage.Key}"), e);
        }
    }

    private static void Text(string? value, int max, string path, bool required = false)
    {
        if (value is null || value.Length > max || (required && value.Trim().Length == 0) || value.Any(c => char.IsControl(c) && c is not ('\t' or '\n' or '\r')))
        {
            throw new ToolboxException("presetInvalid", path);
        }
    }

    private static void Texts(IReadOnlyDictionary<string, string>? texts, int max, string path)
    {
        if (texts is null || texts.Count > MaxListItems)
        {
            throw new ToolboxException("presetInvalid", path);
        }
        foreach (var (key, value) in texts)
        {
            Text(key, MaxNameLength, path, required: true);
            Text(value, max, path);
        }
    }

    private static void Columns(IReadOnlyList<string>? columns, string path)
    {
        if (columns is null || columns.Count > MaxListItems)
        {
            throw new ToolboxException("presetInvalid", $"{path}.columns");
        }
        foreach (var column in columns)
        {
            Text(column, MaxColumnNameLength, $"{path}.columns", required: true);
        }
    }
}

/// <summary>Where the application keeps its settings and presets. The command-line tool finds the saved presets there too.</summary>
public static class AppFolder
{
    /// <summary>%APPDATA%\CsvExcelToolbox, ~/.config/CsvExcelToolbox or ~/Library/Application Support/CsvExcelToolbox.</summary>
    public static string Default =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create), "CsvExcelToolbox");

    public static string Presets(string dataFolder) => Path.Combine(dataFolder, "presets");
}

/// <summary>Presets saved as JSON files in one folder.</summary>
public sealed class PresetStore(string folder)
{
    public string Folder { get; } = folder;

    /// <summary>The valid presets in the folder, by name. Files that are not valid presets are skipped.</summary>
    public IReadOnlyList<Preset> List()
    {
        if (!Directory.Exists(Folder))
        {
            return [];
        }
        var presets = new List<Preset>();
        foreach (var file in Directory.EnumerateFiles(Folder, "*.json"))
        {
            try
            {
                if (new FileInfo(file).Length <= PresetSerializer.MaxFileBytes)
                {
                    presets.Add(PresetSerializer.Deserialize(File.ReadAllText(file)));
                }
            }
            catch (Exception e) when (e is ToolboxException or IOException or UnauthorizedAccessException)
            {
                // A damaged or foreign file in the folder is not a preset.
            }
        }
        return presets.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    public bool Exists(string name) => File.Exists(PathOf(name));

    public void Save(Preset preset)
    {
        PresetSerializer.Validate(preset);
        Directory.CreateDirectory(Folder);
        var path = PathOf(preset.Name);
        var temp = path + ".tmp";
        File.WriteAllText(temp, PresetSerializer.Serialize(preset), new UTF8Encoding(false));
        File.Move(temp, path, overwrite: true);
    }

    public void Delete(string name)
    {
        var path = PathOf(name);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    /// <summary>The file of a preset: its name with characters that are not allowed in file names replaced.</summary>
    public string PathOf(string name) => Path.Combine(Folder, FileNames.Safe(name, "preset") + ".json");
}

/// <summary>File names made from user text.</summary>
public static class FileNames
{
    private static readonly char[] Invalid = [.. Path.GetInvalidFileNameChars(), '<', '>', ':', '"', '/', '\\', '|', '?', '*'];

    /// <summary>
    /// Text usable as a file name on Windows, macOS and Linux: forbidden characters become "_", the length is at most
    /// 60, and names Windows reserves (CON, NUL, ...) get a "_" in front.
    /// </summary>
    public static string Safe(string text, string fallback)
    {
        var builder = new StringBuilder();
        foreach (var c in text.Trim())
        {
            builder.Append(Invalid.Contains(c) || char.IsControl(c) ? '_' : c);
        }
        var name = builder.ToString().Trim().TrimEnd('.');
        if (name.Length > 60)
        {
            name = name[..60].TrimEnd();
        }
        if (name.Length == 0)
        {
            name = fallback;
        }
        var stem = name.Split('.')[0].ToUpperInvariant();
        if (stem is "CON" or "PRN" or "AUX" or "NUL" || (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal)) && char.IsAsciiDigit(stem[3])))
        {
            name = "_" + name;
        }
        return name;
    }
}
