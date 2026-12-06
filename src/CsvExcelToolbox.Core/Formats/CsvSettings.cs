using CsvExcelToolbox.Core.Text;

namespace CsvExcelToolbox.Core.Formats;

/// <summary>How a CSV file is read.</summary>
public sealed record CsvReadSettings
{
    /// <summary>The field separator: comma, semicolon, tab or another single character.</summary>
    public char Delimiter { get; init; } = ',';

    /// <summary>An encoding from <see cref="TextEncodings.ReadEncodings"/>.</summary>
    public string Encoding { get; init; } = TextEncodings.Auto;

    /// <summary>Whether the first row contains the column headings.</summary>
    public bool HasHeader { get; init; } = true;
}

/// <summary>How a CSV file is written.</summary>
public sealed record CsvWriteSettings
{
    public char Delimiter { get; init; } = ',';

    /// <summary>An encoding from <see cref="TextEncodings.WriteEncodings"/>.</summary>
    public string Encoding { get; init; } = TextEncodings.Utf8Bom;

    /// <summary>
    /// Prefixes cells that a spreadsheet program would run as a formula (starting with =, +, -, @, tab or carriage
    /// return) with an apostrophe. Plain numbers such as -12.5 are left as they are.
    /// </summary>
    public bool ProtectFormulas { get; init; } = true;

    /// <summary>The line ending: CRLF as RFC 4180 specifies, or LF.</summary>
    public string NewLine { get; init; } = "\r\n";
}

/// <summary>How an XLSX file is written.</summary>
public sealed record XlsxWriteSettings
{
    public string SheetName { get; init; } = "Sheet1";

    /// <summary>Writes cells that are plain numbers (such as 1250 or -3.5, but not 00123) as numbers instead of text.</summary>
    public bool NumbersAsNumbers { get; init; } = true;
}

/// <summary>The delimiters offered in the user interface.</summary>
public static class Delimiters
{
    public static IReadOnlyList<char> Common { get; } = [',', ';', '\t', '|'];
}
