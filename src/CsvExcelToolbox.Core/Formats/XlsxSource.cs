using System.Globalization;
using System.Text;
using CsvExcelToolbox.Core.Data;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace CsvExcelToolbox.Core.Formats;

/// <summary>
/// A worksheet of an Excel workbook (.xlsx or .xlsm). Cells are read one at a time with the Open XML SDK's
/// streaming reader. Formulas are never calculated and macros never run: a formula cell gives the value that Excel
/// saved with it, and the macro part of an .xlsm file is not read at all.
/// </summary>
public sealed class XlsxSource : ITableSource
{
    /// <summary>The largest part of a workbook that is read, in characters, so a crafted file cannot fill the memory.</summary>
    public const long MaxCharactersInPart = 1L << 30;

    private const int PreviewRows = 1000;

    private readonly string _path;
    private readonly string _sheet;
    private readonly bool _hasHeader;

    private XlsxSource(string path, string sheet, bool hasHeader)
    {
        _path = path;
        _sheet = sheet;
        _hasHeader = hasHeader;
    }

    public IReadOnlyList<string> Columns { get; private set; } = [];

    public long RowCount { get; private set; }

    public IReadOnlyList<string[]> Preview { get; private set; } = [];

    public IReadOnlyList<UserMessage> Warnings { get; private set; } = [];

    public IReadOnlyList<string> Files => [_path];

    public string Sheet => _sheet;

    /// <summary>The names of the worksheets, in workbook order. Chart sheets are left out.</summary>
    public static IReadOnlyList<string> SheetNames(string path)
    {
        using var document = OpenDocument(path);
        var workbook = Workbook(document);
        return workbook.Workbook?.Sheets?.Elements<Sheet>()
            .Where(s => s.Id?.Value is { } id && workbook.TryGetPartById(id, out var part) && part is WorksheetPart)
            .Select(s => s.Name?.Value ?? string.Empty)
            .ToArray() ?? [];
    }

    public static XlsxSource Open(string path, string? sheet, bool hasHeader, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        var names = SheetNames(path);
        if (names.Count == 0)
        {
            throw new ToolboxException("xlsxNoSheets");
        }
        var chosen = sheet is null ? names[0] : names.FirstOrDefault(n => n == sheet) ?? throw new ToolboxException("xlsxSheetMissing", sheet);
        var source = new XlsxSource(path, chosen, hasHeader);
        source.Scan(progress, cancellationToken);
        return source;
    }

    private void Scan(IProgress<double>? progress, CancellationToken cancellationToken)
    {
        string[]? header = null;
        var width = 0;
        long rows = 0;
        var preview = new List<string[]>();
        var stats = new ReadStats();
        foreach (var row in Read(stats, progress, cancellationToken))
        {
            width = Math.Max(width, row.Length);
            if (header is null && _hasHeader)
            {
                header = row;
                continue;
            }
            rows++;
            if (preview.Count < PreviewRows)
            {
                preview.Add(row);
            }
        }
        Columns = header is null ? ColumnNames.Generate(width) : ColumnNames.MakeUnique(header, width);
        RowCount = rows;
        Preview = preview.Select(r => Rows.Fit(r, width)).ToArray();
        var warnings = new List<UserMessage>();
        if (stats.FormulasWithoutValue > 0)
        {
            warnings.Add(new UserMessage("xlsxFormulasWithoutValue", stats.FormulasWithoutValue));
        }
        if (stats.Formulas > 0)
        {
            warnings.Add(new UserMessage("xlsxFormulasAsValues", stats.Formulas));
        }
        Warnings = warnings;
        progress?.Report(1);
    }

    public IEnumerable<string[]> ReadRows(CancellationToken cancellationToken)
    {
        var width = Columns.Count;
        var first = true;
        foreach (var row in Read(new ReadStats(), null, cancellationToken))
        {
            if (first && _hasHeader)
            {
                first = false;
                continue;
            }
            first = false;
            yield return Rows.Fit(row, width);
        }
    }

    private sealed class ReadStats
    {
        public int Formulas { get; set; }

        public int FormulasWithoutValue { get; set; }
    }

    private IEnumerable<string[]> Read(ReadStats stats, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        using var document = OpenDocument(_path);
        var workbook = Workbook(document);
        var sheet = workbook.Workbook?.Sheets?.Elements<Sheet>().FirstOrDefault(s => s.Name?.Value == _sheet) ?? throw new ToolboxException("xlsxSheetMissing", _sheet);
        if (sheet.Id?.Value is not { } id || workbook.GetPartById(id) is not WorksheetPart worksheet)
        {
            throw new ToolboxException("xlsxSheetMissing", _sheet);
        }
        var sharedStrings = ReadSharedStrings(workbook);
        var styles = CellStyles.Read(workbook);
        var date1904 = workbook.Workbook?.WorkbookProperties?.Date1904?.Value ?? false;

        using var reader = OpenXmlReader.Create(worksheet);
        var expectedRow = 1L;
        var started = false;
        while (reader.Read())
        {
            if (reader.ElementType != typeof(Row) || !reader.IsStartElement)
            {
                continue;
            }
            cancellationToken.ThrowIfCancellationRequested();
            var rowIndex = expectedRow;
            foreach (var attribute in reader.Attributes)
            {
                if (attribute.LocalName == "r" && long.TryParse(attribute.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var r))
                {
                    rowIndex = r;
                }
            }
            // Rows without any cells are left out of the file; they are empty rows of the table. Empty rows before
            // the first row with content are skipped, so a sheet may start anywhere.
            for (; started && expectedRow < rowIndex; expectedRow++)
            {
                yield return [];
            }
            expectedRow = rowIndex + 1;

            var cells = new List<string>();
            if (reader.ReadFirstChild())
            {
                do
                {
                    if (reader.ElementType != typeof(Cell))
                    {
                        continue;
                    }
                    var cell = (Cell)reader.LoadCurrentElement()!;
                    var column = cell.CellReference?.Value is { } reference ? ColumnIndex(reference) : cells.Count;
                    if (column < 0 || column >= CsvSource.MaxColumns)
                    {
                        throw new ToolboxException("tooManyColumns", CsvSource.MaxColumns);
                    }
                    while (cells.Count < column)
                    {
                        cells.Add(string.Empty);
                    }
                    var value = CellText(cell, sharedStrings, styles, date1904, stats);
                    if (column < cells.Count)
                    {
                        cells[column] = value;
                    }
                    else
                    {
                        cells.Add(value);
                    }
                }
                while (reader.ReadNextSibling());
            }
            // Trailing empty cells (for example cells that only have a format) do not widen the table.
            var length = cells.Count;
            while (length > 0 && cells[length - 1].Length == 0)
            {
                length--;
            }
            if (length == 0 && !started)
            {
                continue;
            }
            started = true;
            yield return cells.Take(length).ToArray();
        }
        progress?.Report(1);
    }

    private static SpreadsheetDocument OpenDocument(string path)
    {
        try
        {
            using (var probe = File.OpenRead(path))
            {
                Span<byte> magic = stackalloc byte[4];
                var n = probe.ReadAtLeast(magic, 4, throwOnEndOfStream: false);
                if (n == 4 && magic.SequenceEqual((ReadOnlySpan<byte>)[0xD0, 0xCF, 0x11, 0xE0]))
                {
                    // An old .xls workbook or an encrypted .xlsx: both are compound documents.
                    throw new ToolboxException("xlsxEncryptedOrOld");
                }
                if (n < 4 || magic[0] != 'P' || magic[1] != 'K')
                {
                    throw new ToolboxException("xlsxNotWorkbook");
                }
            }
            return SpreadsheetDocument.Open(path, false, new OpenSettings { MaxCharactersInPart = MaxCharactersInPart, AutoSave = false });
        }
        catch (Exception e) when (e is OpenXmlPackageException or FileFormatException or InvalidDataException or System.Xml.XmlException)
        {
            throw new ToolboxException(new UserMessage("xlsxNotWorkbook"), e);
        }
    }

    private static WorkbookPart Workbook(SpreadsheetDocument document) =>
        document.WorkbookPart ?? throw new ToolboxException("xlsxNotWorkbook");

    private static List<string> ReadSharedStrings(WorkbookPart workbook)
    {
        var list = new List<string>();
        if (workbook.SharedStringTablePart is not { } part)
        {
            return list;
        }
        using var reader = OpenXmlReader.Create(part);
        while (reader.Read())
        {
            if (reader.ElementType == typeof(SharedStringItem) && reader.IsStartElement)
            {
                var item = (SharedStringItem)reader.LoadCurrentElement()!;
                list.Add(ItemText(item));
            }
        }
        return list;
    }

    /// <summary>The text of a shared or inline string: plain text or the runs of rich text, without phonetic hints.</summary>
    private static string ItemText(OpenXmlCompositeElement item)
    {
        if (item.GetFirstChild<DocumentFormat.OpenXml.Spreadsheet.Text>() is { } text && !item.Elements<Run>().Any())
        {
            return text.Text;
        }
        var builder = new StringBuilder();
        foreach (var run in item.Elements<Run>())
        {
            builder.Append(run.Text?.Text);
        }
        return builder.ToString();
    }

    private static string CellText(Cell cell, List<string> sharedStrings, CellStyles styles, bool date1904, ReadStats stats)
    {
        var raw = cell.CellValue?.Text;
        var type = cell.DataType?.Value;
        if (cell.CellFormula is not null)
        {
            stats.Formulas++;
            if (raw is null)
            {
                stats.FormulasWithoutValue++;
                return string.Empty;
            }
        }
        if (type == CellValues.InlineString)
        {
            return cell.InlineString is { } inline ? ItemText(inline) : string.Empty;
        }
        if (raw is null)
        {
            return string.Empty;
        }
        if (type == CellValues.SharedString)
        {
            return int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index < sharedStrings.Count ? sharedStrings[index] : string.Empty;
        }
        if (type == CellValues.Boolean)
        {
            return raw == "1" ? "TRUE" : "FALSE";
        }
        if (type == CellValues.String || type == CellValues.Error)
        {
            return raw;
        }
        if (type == CellValues.Date)
        {
            return DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d) ? FormatDate(d) : raw;
        }
        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
        {
            return raw;
        }
        if (styles.IsDate(cell.StyleIndex?.Value ?? 0))
        {
            var serial = date1904 ? number + 1462 : number;
            if (serial is >= 0 and < 2958466)
            {
                return FormatDate(DateTime.FromOADate(serial));
            }
        }
        return number.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>A date as ISO 8601: the date, the time, or both.</summary>
    internal static string FormatDate(DateTime value)
    {
        var rounded = new DateTime((value.Ticks + (TimeSpan.TicksPerSecond / 2)) / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond, DateTimeKind.Unspecified);
        if (rounded.TimeOfDay == TimeSpan.Zero)
        {
            return rounded.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
        if (rounded.Date == new DateTime(1899, 12, 30, 0, 0, 0, DateTimeKind.Unspecified))
        {
            return rounded.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        }
        return rounded.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    }

    /// <summary>The zero-based column of a cell reference such as "C7".</summary>
    internal static int ColumnIndex(string reference)
    {
        var index = 0;
        var letters = 0;
        foreach (var c in reference)
        {
            if (c is >= 'A' and <= 'Z')
            {
                index = (index * 26) + (c - 'A' + 1);
                letters++;
                if (letters > 3)
                {
                    return -1;
                }
            }
            else if (c is >= 'a' and <= 'z')
            {
                index = (index * 26) + (c - 'a' + 1);
                letters++;
                if (letters > 3)
                {
                    return -1;
                }
            }
            else
            {
                break;
            }
        }
        return index - 1;
    }

    /// <summary>Which cell styles show numbers as dates or times.</summary>
    internal sealed class CellStyles
    {
        private readonly bool[] _isDate;

        private CellStyles(bool[] isDate) => _isDate = isDate;

        public bool IsDate(uint styleIndex) => styleIndex < _isDate.Length && _isDate[styleIndex];

        public static CellStyles Read(WorkbookPart workbook)
        {
            var stylesheet = workbook.WorkbookStylesPart?.Stylesheet;
            if (stylesheet?.CellFormats is null)
            {
                return new CellStyles([]);
            }
            var custom = stylesheet.NumberingFormats?.Elements<NumberingFormat>()
                .Where(f => f.NumberFormatId?.Value is not null)
                .GroupBy(f => f.NumberFormatId!.Value)
                .ToDictionary(g => g.Key, g => g.First().FormatCode?.Value ?? string.Empty) ?? [];
            var formats = stylesheet.CellFormats.Elements<CellFormat>().Select(f =>
            {
                var id = f.NumberFormatId?.Value ?? 0;
                return custom.TryGetValue(id, out var code) ? IsDateFormat(code) : IsBuiltInDate(id);
            });
            return new CellStyles(formats.ToArray());
        }

        private static bool IsBuiltInDate(uint id) => id is (>= 14 and <= 22) or (>= 27 and <= 36) or (>= 45 and <= 47) or (>= 50 and <= 58);

        /// <summary>A custom format is a date or time format when it has day, month, year, hour or second codes outside quotes and brackets.</summary>
        internal static bool IsDateFormat(string code)
        {
            var inQuotes = false;
            var inBrackets = false;
            for (var i = 0; i < code.Length; i++)
            {
                var c = code[i];
                if (c == '"')
                {
                    inQuotes = !inQuotes;
                }
                else if (inQuotes)
                {
                    continue;
                }
                else if (c == '\\' || c == '_' || c == '*')
                {
                    i++;
                }
                else if (c == '[')
                {
                    inBrackets = true;
                }
                else if (c == ']')
                {
                    inBrackets = false;
                }
                else if (!inBrackets && "dmyhsDMYHS".Contains(c, StringComparison.Ordinal))
                {
                    return true;
                }
                else if (c == ';')
                {
                    // Only the first section (positive numbers) decides.
                    return false;
                }
            }
            return false;
        }
    }
}
