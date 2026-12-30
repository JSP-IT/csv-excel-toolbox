using CsvExcelToolbox.Core.Formats;
using CsvExcelToolbox.Core.Text;

namespace CsvExcelToolbox.Core.Suite;

/// <summary>What the cells of a column in the receiving app hold.</summary>
public enum TemplateFieldKind
{
    Text,

    /// <summary>A day, written as 2027-02-17 in both languages.</summary>
    Date,

    /// <summary>A decimal number, written with the decimal separator of the language and without grouping.</summary>
    Number,

    /// <summary>One of the words the receiving app knows.</summary>
    Choice,

    /// <summary>One or more codes, separated with "|".</summary>
    Codes,
}

/// <summary>A word that the receiving app knows, with the other words that mean the same in the source file.</summary>
public sealed record TemplateWord(string Key, string English, string Finnish, params string[] Others)
{
    public string Text(string language) => language == "fi" ? Finnish : English;
}

/// <summary>One column of the file that the receiving app imports.</summary>
public sealed record TemplateField(string Key, TemplateFieldKind Kind, string English, string Finnish, params string[] Aliases)
{
    /// <summary>The column must be in the file and have a value on every row.</summary>
    public bool Required { get; init; }

    /// <summary>The column may be missing, but when the file has it, every row needs a value.</summary>
    public bool RequiredWhenPresent { get; init; }

    /// <summary>The longest text, or the longest code.</summary>
    public int MaxLength { get; init; } = int.MaxValue;

    /// <summary>Line breaks stay in the text. In other columns they become spaces.</summary>
    public bool LineBreaks { get; init; }

    /// <summary>The text is a code. One that a spreadsheet has turned into 6.41E+12 is a mistake.</summary>
    public bool IsCode { get; init; }

    /// <summary>What the text must be like. Returns the problem, or null.</summary>
    public Func<string, UserMessage?>? Check { get; init; }

    public decimal Min { get; init; }

    public decimal Max { get; init; } = decimal.MaxValue;

    /// <summary>The most decimals the receiving app takes. Numbers are never rounded here.</summary>
    public int Decimals { get; init; }

    /// <summary>A percent sign after the number is fine.</summary>
    public bool IsPercent { get; init; }

    /// <summary>A number between 0 and 1 is a mistake: a spreadsheet has 0.255 where people see 25.5 %.</summary>
    public bool RefusesFractions { get; init; }

    public DateOnly From { get; init; } = DateOnly.MinValue;

    /// <summary>The last day accepted, or null for today.</summary>
    public DateOnly? Until { get; init; } = DateOnly.MaxValue;

    public IReadOnlyList<TemplateWord> Words { get; init; } = [];

    /// <summary>The most codes in one cell.</summary>
    public int MaxCodes { get; init; } = 1;

    /// <summary>The heading of the column in a file of the language.</summary>
    public string Heading(string language) => language == "fi" ? Finnish : English;
}

/// <summary>
/// The import format of another Business Suite app: its columns, the values it accepts and its limits. The formats
/// are taken from the code of the receiving app; docs/suite-templates.md tells from which version.
/// </summary>
/// <param name="Id">The permanent name, used in presets and on the command line.</param>
/// <param name="Version">Raised when the format of the receiving app changes.</param>
/// <param name="Fields">The columns, in the order they are written.</param>
public sealed record SuiteTemplate(string Id, int Version, IReadOnlyList<TemplateField> Fields)
{
    /// <summary>Groups of columns of which the file, and every row, needs at least one.</summary>
    public IReadOnlyList<IReadOnlyList<string>> OneOf { get; init; } = [];

    /// <summary>The most rows in one file.</summary>
    public required int MaxRows { get; init; }

    /// <summary>The largest file, or null when the app does not limit it.</summary>
    public long? MaxBytes { get; init; }

    /// <summary>
    /// The app keeps the apostrophe that protects a cell from being run as a formula, so the text comes in with it.
    /// The other apps take it away.
    /// </summary>
    public bool KeepsApostrophe { get; init; }

    /// <summary>Rules between the columns of a row.</summary>
    internal Action<TemplateRow>? Rules { get; init; }

    /// <summary>What must not repeat in the file, and the column where the repetition is told. Null when nothing repeats.</summary>
    internal Func<TemplateRow, (string Field, string Value)?>? Unique { get; init; }

    /// <summary>The app and the content, such as "Mileage Tracker: journeys".</summary>
    public UserMessage Title => new("suite." + Id);

    /// <summary>What to know before importing the file.</summary>
    public UserMessage Note => new("suite.note." + Id);

    public TemplateField? Find(string key) => Fields.FirstOrDefault(f => f.Key == key);

    /// <summary>How the file is written: Finnish files with semicolons and English ones with commas, as the apps write them.</summary>
    public static CsvWriteSettings Csv(string language) => new()
    {
        Delimiter = language == "fi" ? ';' : ',',
        Encoding = TextEncodings.Utf8Bom,
        ProtectFormulas = true,
        NewLine = "\r\n",
    };
}

/// <summary>A template whose file a pipeline makes.</summary>
public sealed record TemplateOutput(SuiteTemplate Template, string Language);
