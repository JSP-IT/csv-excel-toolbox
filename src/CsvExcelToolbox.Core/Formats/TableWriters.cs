using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using CsvExcelToolbox.Core.Text;
using CsvHelper;

namespace CsvExcelToolbox.Core.Formats;

/// <summary>Writes a table row by row.</summary>
public interface ITableWriter : IDisposable
{
    void WriteHeader(IReadOnlyList<string> columns);

    void WriteRow(string[] row);

    /// <summary>Finishes the file. A writer that is disposed without completing leaves an unfinished file.</summary>
    void Complete();

    /// <summary>Things the user should know about the written file, such as characters the encoding could not represent.</summary>
    IReadOnlyList<UserMessage> Warnings { get; }
}

/// <summary>Writes CSV with RFC 4180 quoting.</summary>
public sealed partial class CsvTableWriter : ITableWriter
{
    private readonly CsvWriteSettings _settings;
    private readonly CountingEncoderFallback _fallback = new();
    private readonly StreamWriter _writer;
    private readonly CsvWriter _csv;
    private int _protected;

    public CsvTableWriter(Stream stream, CsvWriteSettings settings)
    {
        _settings = settings;
        _writer = new StreamWriter(stream, TextEncodings.ForWriting(settings.Encoding, _fallback), 64 * 1024);
        var options = new CsvWriterOptions
        {
            Separator = settings.Delimiter,
            NewLine = settings.NewLine,
            HasHeader = false,
            Mode = CsvMode.Rfc4180,
            Quoting = CsvQuoting.WhenNeeded,
            ValidateFieldCount = false,
            // Formula protection is done here instead, so that plain negative numbers stay numbers.
            Injection = CsvInjection.None,
        };
        _csv = CsvWriter.Create(_writer, options, leaveOpen: true);
    }

    public IReadOnlyList<UserMessage> Warnings
    {
        get
        {
            var list = new List<UserMessage>();
            if (_fallback.Count > 0)
            {
                list.Add(new UserMessage("encodingReplaced", _fallback.Count));
            }
            if (_protected > 0)
            {
                list.Add(new UserMessage("formulasProtected", _protected));
            }
            return list;
        }
    }

    public void WriteHeader(IReadOnlyList<string> columns) => WriteFields(columns);

    public void WriteRow(string[] row) => WriteFields(row);

    private void WriteFields(IReadOnlyList<string> fields)
    {
        foreach (var field in fields)
        {
            var value = field;
            if (_settings.ProtectFormulas && NeedsProtection(value))
            {
                value = "'" + value;
                _protected++;
            }
            _csv.WriteField(value);
        }
        _csv.EndRecord();
    }

    /// <summary>
    /// True when a spreadsheet program could run the value as a formula: it starts with =, +, -, @, tab or carriage
    /// return, and it is not a plain number.
    /// </summary>
    public static bool NeedsProtection(string value) =>
        value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' && !PlainNumber().IsMatch(value);

    [GeneratedRegex(@"^[+-]?[0-9]+([.,][0-9]+)?([eE][+-]?[0-9]+)?$", RegexOptions.CultureInvariant)]
    private static partial Regex PlainNumber();

    public void Complete()
    {
        _csv.Flush();
        _writer.Flush();
    }

    public void Dispose()
    {
        _csv.Dispose();
        _writer.Dispose();
    }
}

/// <summary>
/// Writes an XLSX workbook with one worksheet. The file is streamed into the zip archive row by row, so writing
/// uses little memory whatever the size. Text is written as inline strings, which Excel never runs as formulas.
/// </summary>
public sealed partial class XlsxTableWriter : ITableWriter
{
    /// <summary>The most rows in a worksheet, including the header row.</summary>
    public const int MaxRows = 1_048_576;

    /// <summary>The longest text Excel keeps in a cell.</summary>
    public const int MaxCellLength = 32_767;

    private const string MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    private readonly XlsxWriteSettings _settings;
    private readonly ZipArchive _zip;
    private XmlWriter? _sheet;
    private int _rows;
    private int _truncated;
    private int _removedCharacters;
    private bool _completed;

    public XlsxTableWriter(Stream stream, XlsxWriteSettings settings)
    {
        _settings = settings;
        _zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
        WritePart("[Content_Types].xml", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/><Override PartName="/docProps/app.xml" ContentType="application/vnd.openxmlformats-officedocument.extended-properties+xml"/></Types>
            """);
        WritePart("_rels/.rels", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/extended-properties" Target="docProps/app.xml"/></Relationships>
            """);
        WritePart("docProps/app.xml", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Properties xmlns="http://schemas.openxmlformats.org/officeDocument/2006/extended-properties"><Application>CSV and Excel Toolbox</Application></Properties>
            """);
        WritePart("xl/_rels/workbook.xml.rels", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>
            """);
        // Style 1 is the bold header row.
        WritePart("xl/styles.xml", """
            <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
            <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts><fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills><borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs><cellXfs count="2"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/><xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0" applyFont="1"/></cellXfs><cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles></styleSheet>
            """);
        using (var workbook = XmlWriter.Create(_zip.CreateEntry("xl/workbook.xml", CompressionLevel.Optimal).Open(), XmlSettings))
        {
            workbook.WriteStartDocument(true);
            workbook.WriteStartElement("workbook", MainNs);
            workbook.WriteAttributeString("xmlns", "r", null, RelNs);
            workbook.WriteStartElement("sheets", MainNs);
            workbook.WriteStartElement("sheet", MainNs);
            workbook.WriteAttributeString("name", SheetName(settings.SheetName));
            workbook.WriteAttributeString("sheetId", "1");
            workbook.WriteAttributeString("id", RelNs, "rId1");
            workbook.WriteEndElement();
            workbook.WriteEndElement();
            workbook.WriteEndElement();
        }
    }

    private static readonly XmlWriterSettings XmlSettings = new() { Encoding = new UTF8Encoding(false), CloseOutput = true };

    public IReadOnlyList<UserMessage> Warnings
    {
        get
        {
            var list = new List<UserMessage>();
            if (_truncated > 0)
            {
                list.Add(new UserMessage("xlsxCellsTruncated", _truncated, MaxCellLength));
            }
            if (_removedCharacters > 0)
            {
                list.Add(new UserMessage("xlsxCharactersRemoved", _removedCharacters));
            }
            return list;
        }
    }

    /// <summary>A valid worksheet name: at most 31 characters, without : \ / ? * [ ].</summary>
    public static string SheetName(string name)
    {
        var cleaned = new string(name.Select(c => c is ':' or '\\' or '/' or '?' or '*' or '[' or ']' || char.IsControl(c) ? '_' : c).ToArray()).Trim().Trim('\'');
        if (cleaned.Length > 31)
        {
            cleaned = cleaned[..31];
        }
        return cleaned.Length == 0 ? "Sheet1" : cleaned;
    }

    private void WritePart(string name, string xml)
    {
        using var writer = new StreamWriter(_zip.CreateEntry(name, CompressionLevel.Optimal).Open(), new UTF8Encoding(false));
        writer.Write(xml.Trim());
    }

    public void WriteHeader(IReadOnlyList<string> columns)
    {
        StartSheet();
        WriteCells(columns, header: true);
    }

    public void WriteRow(string[] row)
    {
        StartSheet();
        WriteCells(row, header: false);
    }

    private void StartSheet()
    {
        if (_sheet is not null)
        {
            return;
        }
        _sheet = XmlWriter.Create(_zip.CreateEntry("xl/worksheets/sheet1.xml", CompressionLevel.Optimal).Open(), XmlSettings);
        _sheet.WriteStartDocument(true);
        _sheet.WriteStartElement("worksheet", MainNs);
        // Keep the header row visible when scrolling.
        _sheet.WriteStartElement("sheetViews", MainNs);
        _sheet.WriteStartElement("sheetView", MainNs);
        _sheet.WriteAttributeString("workbookViewId", "0");
        _sheet.WriteStartElement("pane", MainNs);
        _sheet.WriteAttributeString("ySplit", "1");
        _sheet.WriteAttributeString("topLeftCell", "A2");
        _sheet.WriteAttributeString("activePane", "bottomLeft");
        _sheet.WriteAttributeString("state", "frozen");
        _sheet.WriteEndElement();
        _sheet.WriteEndElement();
        _sheet.WriteEndElement();
        _sheet.WriteStartElement("sheetData", MainNs);
    }

    private void WriteCells(IReadOnlyList<string> cells, bool header)
    {
        if (_rows >= MaxRows)
        {
            throw new ToolboxException("xlsxTooManyRows", MaxRows - 1);
        }
        _rows++;
        var sheet = _sheet!;
        sheet.WriteStartElement("row", MainNs);
        sheet.WriteAttributeString("r", _rows.ToString(CultureInfo.InvariantCulture));
        for (var i = 0; i < cells.Count; i++)
        {
            var value = cells[i];
            if (value.Length == 0)
            {
                continue;
            }
            sheet.WriteStartElement("c", MainNs);
            sheet.WriteAttributeString("r", CellReference(i, _rows));
            if (header)
            {
                sheet.WriteAttributeString("s", "1");
            }
            if (!header && _settings.NumbersAsNumbers && IsPlainNumber(value))
            {
                sheet.WriteElementString("v", MainNs, value);
            }
            else
            {
                sheet.WriteAttributeString("t", "inlineStr");
                sheet.WriteStartElement("is", MainNs);
                sheet.WriteStartElement("t", MainNs);
                var text = Clean(value);
                if (text.Length > 0 && (char.IsWhiteSpace(text[0]) || char.IsWhiteSpace(text[^1])))
                {
                    sheet.WriteAttributeString("xml", "space", null, "preserve");
                }
                sheet.WriteString(text);
                sheet.WriteEndElement();
                sheet.WriteEndElement();
            }
            sheet.WriteEndElement();
        }
        sheet.WriteEndElement();
    }

    /// <summary>
    /// A number Excel stores exactly as written: no leading zeros (00123 stays text), no thousands separators, at
    /// most 15 significant digits.
    /// </summary>
    public static bool IsPlainNumber(string value) =>
        value.Length <= 17 && ExcelNumber().IsMatch(value) && value.Count(char.IsAsciiDigit) <= 15;

    [GeneratedRegex(@"^-?(0|[1-9][0-9]*)(\.[0-9]*[1-9])?$", RegexOptions.CultureInvariant)]
    private static partial Regex ExcelNumber();

    /// <summary>Removes characters XML cannot contain and cuts text longer than Excel allows.</summary>
    private string Clean(string value)
    {
        if (value.Length > MaxCellLength)
        {
            value = value[..MaxCellLength];
            _truncated++;
        }
        StringBuilder? builder = null;
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            var valid = XmlConvert.IsXmlChar(c) || (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]));
            if (char.IsHighSurrogate(c) && valid)
            {
                builder?.Append(c).Append(value[i + 1]);
                i++;
                continue;
            }
            if (!valid)
            {
                builder ??= new StringBuilder(value, 0, i, value.Length);
                _removedCharacters++;
                continue;
            }
            builder?.Append(c);
        }
        return builder?.ToString() ?? value;
    }

    /// <summary>"A1", "B7" and so on.</summary>
    public static string CellReference(int column, int row)
    {
        Span<char> letters = stackalloc char[3];
        var n = column + 1;
        var length = 0;
        while (n > 0)
        {
            n--;
            letters[length++] = (char)('A' + (n % 26));
            n /= 26;
        }
        letters[..length].Reverse();
        return string.Concat(letters[..length], row.ToString(CultureInfo.InvariantCulture));
    }

    public void Complete()
    {
        StartSheet();
        var sheet = _sheet!;
        sheet.WriteEndElement();
        sheet.WriteEndElement();
        sheet.WriteEndDocument();
        sheet.Dispose();
        _zip.Dispose();
        _completed = true;
    }

    public void Dispose()
    {
        if (!_completed)
        {
            _sheet?.Dispose();
            _zip.Dispose();
        }
    }
}
