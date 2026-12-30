using System.Globalization;
using CsvExcelToolbox.Core;
using CsvExcelToolbox.Core.Export;
using CsvExcelToolbox.Core.Formats;
using CsvExcelToolbox.Core.Localization;
using CsvExcelToolbox.Core.Suite;
using CsvExcelToolbox.Core.Text;

namespace CsvExcelToolbox.Cli;

/// <summary>
/// The arguments of the tool. The settings are those of the application's window, with the same defaults, so the
/// same preset and files give the same result.
/// </summary>
internal sealed class CommandLine
{
    private static readonly string[] ValueOptions =
    [
        "-p", "--preset", "-o", "--output", "--read-delimiter", "--read-encoding", "--sheet", "--source-column", "--delimiter", "--encoding",
        "--line-ending", "--split-rows", "--split-column", "--culture", "--lang", "--template", "--template-language", "--report",
    ];

    private static readonly Dictionary<string, char> Delimiters = new(StringComparer.OrdinalIgnoreCase)
    {
        ["comma"] = ',',
        [","] = ',',
        ["semicolon"] = ';',
        [";"] = ';',
        ["tab"] = '\t',
        ["pipe"] = '|',
        ["|"] = '|',
    };

    public List<string> Files { get; } = [];

    /// <summary>A preset file, or the name of a preset saved in the application.</summary>
    public string Preset { get; private set; } = string.Empty;

    /// <summary>The Business Suite template to use after the steps of the preset, or empty.</summary>
    public string Template { get; private set; } = string.Empty;

    /// <summary>The language of the file that the template makes. Null when it was not given.</summary>
    public string? TemplateLanguage { get; private set; }

    /// <summary>The file for the mistakes that a template finds, or empty.</summary>
    public string Report { get; private set; } = string.Empty;

    public string Output { get; private set; } = string.Empty;

    public bool Overwrite { get; private set; }

    /// <summary>Null detects the delimiter of each file, as the application does when it opens a file.</summary>
    public char? ReadDelimiter { get; private set; }

    public string ReadEncoding { get; private set; } = TextEncodings.Auto;

    public bool HasHeader { get; private set; } = true;

    public string? Sheet { get; private set; }

    public string? SourceColumn { get; private set; }

    public CsvWriteSettings Csv { get; private set; } = new();

    /// <summary>The way of writing CSV was asked for, so a template must not change it silently.</summary>
    public bool ChoosesCsv { get; private set; }

    public SplitMode Split { get; private set; } = SplitMode.None;

    public int RowsPerFile { get; private set; } = 1;

    public string SplitColumn { get; private set; } = string.Empty;

    /// <summary>How numbers and dates are written in the data. The application uses the settings of the computer.</summary>
    public CultureInfo Culture { get; private set; } = CultureInfo.CurrentCulture;

    public bool Help { get; private set; }

    public bool Version { get; private set; }

    /// <summary>Why the arguments cannot be used, or null.</summary>
    public UserMessage? Error { get; private set; }

    public OutputFormat Format => HasExtension(".xlsx") ? OutputFormat.Xlsx : OutputFormat.Csv;

    public static CommandLine Parse(IReadOnlyList<string> args)
    {
        var line = new CommandLine();
        line.Error = line.Read(args) ?? (line.Help || line.Version ? null : line.Check());
        return line;
    }

    /// <summary>The language asked for with --lang, also when the other arguments are wrong. Null when there is none.</summary>
    public static string? LanguageIn(IReadOnlyList<string> args)
    {
        for (var i = 0; i < args.Count; i++)
        {
            var value = args[i] == "--lang" && i + 1 < args.Count ? args[i + 1]
                : args[i].StartsWith("--lang=", StringComparison.Ordinal) ? args[i]["--lang=".Length..]
                : null;
            if (value is not null && Texts.Languages.Contains(value))
            {
                return value;
            }
        }
        return null;
    }

    private UserMessage? Read(IReadOnlyList<string> args)
    {
        var onlyFiles = false;
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (onlyFiles || !arg.StartsWith('-'))
            {
                Files.Add(arg);
                continue;
            }
            if (arg == "--")
            {
                onlyFiles = true;
                continue;
            }
            var equals = arg.StartsWith("--", StringComparison.Ordinal) ? arg.IndexOf('=', StringComparison.Ordinal) : -1;
            var name = equals < 0 ? arg : arg[..equals];
            var value = equals < 0 ? null : arg[(equals + 1)..];
            if (ValueOptions.Contains(name))
            {
                if (value is null && i + 1 < args.Count && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    i++;
                    value = args[i];
                }
                if (string.IsNullOrEmpty(value))
                {
                    return new UserMessage("cli.valueMissing", name);
                }
                if (SetValue(name, value) is { } error)
                {
                    return error;
                }
            }
            else if (value is not null || !SetFlag(name))
            {
                return new UserMessage("cli.unknownOption", arg);
            }
        }
        return null;
    }

    private bool SetFlag(string name)
    {
        switch (name)
        {
            case "-h" or "--help":
                Help = true;
                return true;
            case "--version":
                Version = true;
                return true;
            case "--overwrite":
                Overwrite = true;
                return true;
            case "--no-header":
                HasHeader = false;
                return true;
            default:
                return false;
        }
    }

    private UserMessage? SetValue(string name, string value)
    {
        switch (name)
        {
            case "-p" or "--preset":
                Preset = value;
                return null;
            case "--template":
                Template = value;
                return SuiteTemplates.Find(value) is not null ? null : Invalid(name, value, SuiteTemplates.All.Select(t => t.Id).ToArray());
            case "--template-language":
                TemplateLanguage = value;
                return Texts.Languages.Contains(value) ? null : Invalid(name, value, Texts.Languages);
            case "--report":
                Report = value;
                return null;
            case "-o" or "--output":
                Output = value;
                return null;
            case "--sheet":
                Sheet = value;
                return null;
            case "--source-column":
                SourceColumn = value;
                return null;
            case "--read-delimiter" when Delimiters.TryGetValue(value, out var delimiter):
                ReadDelimiter = delimiter;
                return null;
            case "--delimiter" when Delimiters.TryGetValue(value, out var delimiter):
                Csv = Csv with { Delimiter = delimiter };
                ChoosesCsv = true;
                return null;
            case "--read-delimiter" or "--delimiter":
                return Invalid(name, value, ["comma", "semicolon", "tab", "pipe"]);
            case "--read-encoding":
                ReadEncoding = value;
                return TextEncodings.ReadEncodings.Contains(value) ? null : Invalid(name, value, TextEncodings.ReadEncodings);
            case "--encoding":
                Csv = Csv with { Encoding = value };
                ChoosesCsv = true;
                return TextEncodings.WriteEncodings.Contains(value) ? null : Invalid(name, value, TextEncodings.WriteEncodings);
            case "--line-ending":
                Csv = Csv with { NewLine = value == "lf" ? "\n" : "\r\n" };
                ChoosesCsv = true;
                return value is "lf" or "crlf" ? null : Invalid(name, value, ["crlf", "lf"]);
            case "--split-rows" or "--split-column" when Split != SplitMode.None:
                return new UserMessage("cli.splitTwice");
            case "--split-rows":
                Split = SplitMode.RowCount;
                RowsPerFile = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var rows) ? rows : 0;
                return RowsPerFile > 0 ? null : new UserMessage("rowsPerFileInvalid");
            case "--split-column":
                Split = SplitMode.ColumnValue;
                SplitColumn = value;
                return null;
            case "--culture":
                return SetCulture(value);
            default:
                return Texts.Languages.Contains(value) ? null : Invalid(name, value, Texts.Languages);
        }
    }

    private UserMessage? SetCulture(string value)
    {
        try
        {
            Culture = CultureInfo.GetCultureInfo(value, predefinedOnly: true);
            return null;
        }
        catch (CultureNotFoundException)
        {
            return new UserMessage("cli.unknownCulture", value);
        }
    }

    private UserMessage? Check()
    {
        if (Files.Count == 0)
        {
            return new UserMessage("cli.filesRequired");
        }
        if (Preset.Length == 0 && Template.Length == 0)
        {
            return new UserMessage("cli.presetRequired");
        }
        if (Template.Length == 0 && TemplateLanguage is not null)
        {
            return new UserMessage("cli.templateLanguageAlone");
        }
        if (Output.Length == 0)
        {
            return new UserMessage("cli.outputRequired");
        }
        return HasExtension(".csv") || HasExtension(".xlsx") ? null : new UserMessage("cli.outputFormat", Output);
    }

    private bool HasExtension(string extension) => string.Equals(Path.GetExtension(Output), extension, StringComparison.OrdinalIgnoreCase);

    private static UserMessage Invalid(string name, string value, IReadOnlyList<string> allowed) =>
        new("cli.invalidValue", name, value, string.Join(", ", allowed));
}
