using System.IO.Compression;
using CsvExcelToolbox.Core.Formats;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace CsvExcelToolbox.Core.Tests;

using SpreadsheetText = DocumentFormat.OpenXml.Spreadsheet.Text;

public sealed class XlsxTests
{
    private static string WriteWorkbook(TempFolder folder, string name, IReadOnlyList<string> columns, IEnumerable<string[]> rows, XlsxWriteSettings? settings = null)
    {
        var path = folder.File(name);
        using var stream = File.Create(path);
        using var writer = new XlsxTableWriter(stream, settings ?? new XlsxWriteSettings());
        writer.WriteHeader(columns);
        foreach (var row in rows)
        {
            writer.WriteRow(row);
        }
        writer.Complete();
        return path;
    }

    [Fact]
    public void Written_workbooks_read_back_the_same()
    {
        using var folder = new TempFolder();
        string[][] rows =
        [
            ["Äänekoski", "1250", "00123", " spaced ", "=SUM(A1:A2)"],
            ["", "-3.5", "1.50", "line\nbreak", "@cmd"],
            ["Tokyo 東京 😀", "123456789012345678", "", "", ""],
        ];
        var path = WriteWorkbook(folder, "out.xlsx", ["Name", "Amount", "Code", "Text", "Formula-like"], rows);

        var source = XlsxSource.Open(path, null, hasHeader: true, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(["Name", "Amount", "Code", "Text", "Formula-like"], source.Columns);
        Assert.Equal(rows, TestData.Rows(source));
        Assert.Empty(source.Warnings);
    }

    [Fact]
    public void Formula_like_text_is_written_as_text_and_numbers_as_numbers()
    {
        using var folder = new TempFolder();
        var path = WriteWorkbook(folder, "out.xlsx", ["A", "B", "C"], [["=1+1", "42", "007"]]);
        using var document = SpreadsheetDocument.Open(path, false);
        var cells = document.WorkbookPart!.WorksheetParts.Single().Worksheet!.Descendants<Cell>().ToArray();
        Assert.DoesNotContain(cells, c => c.CellFormula is not null);
        var formula = cells.Single(c => c.CellReference == "A2");
        Assert.Equal(CellValues.InlineString, formula.DataType?.Value);
        Assert.Equal("=1+1", formula.InlineString!.Text!.Text);
        var number = cells.Single(c => c.CellReference == "B2");
        Assert.Null(number.DataType);
        Assert.Equal("42", number.CellValue!.Text);
        Assert.Equal(CellValues.InlineString, cells.Single(c => c.CellReference == "C2").DataType?.Value);
    }

    [Fact]
    public void Numbers_can_be_kept_as_text()
    {
        using var folder = new TempFolder();
        var path = WriteWorkbook(folder, "out.xlsx", ["A"], [["42"]], new XlsxWriteSettings { NumbersAsNumbers = false });
        using var document = SpreadsheetDocument.Open(path, false);
        var cell = document.WorkbookPart!.WorksheetParts.Single().Worksheet!.Descendants<Cell>().Single(c => c.CellReference == "A2");
        Assert.Equal(CellValues.InlineString, cell.DataType?.Value);
    }

    [Fact]
    public void Characters_xml_cannot_hold_are_removed_and_long_text_is_cut()
    {
        using var stream = new MemoryStream();
        using var writer = new XlsxTableWriter(stream, new XlsxWriteSettings());
        writer.WriteHeader(["A"]);
        writer.WriteRow(["bell\u0007here"]);
        writer.WriteRow([new string('x', XlsxTableWriter.MaxCellLength + 10)]);
        writer.Complete();
        Assert.Contains(writer.Warnings, w => w.Key == "xlsxCharactersRemoved" && (int)w.Args[0] == 1);
        Assert.Contains(writer.Warnings, w => w.Key == "xlsxCellsTruncated" && (int)w.Args[0] == 1);
    }

    [Theory]
    [InlineData(0, 1, "A1")]
    [InlineData(25, 2, "Z2")]
    [InlineData(26, 3, "AA3")]
    [InlineData(701, 4, "ZZ4")]
    [InlineData(702, 5, "AAA5")]
    [InlineData(16383, 1048576, "XFD1048576")]
    public void Cell_references_are_correct(int column, int row, string expected) =>
        Assert.Equal(expected, XlsxTableWriter.CellReference(column, row));

    [Theory]
    [InlineData("Sales", "Sales")]
    [InlineData("Q1/Q2 [draft]?", "Q1_Q2 _draft__")]
    [InlineData("", "Sheet1")]
    [InlineData("'quoted'", "quoted")]
    [InlineData("A very long worksheet name that does not fit", "A very long worksheet name that")]
    public void Sheet_names_are_made_valid(string name, string expected) =>
        Assert.Equal(expected, XlsxTableWriter.SheetName(name));

    [Theory]
    [InlineData("0", true)]
    [InlineData("-12", true)]
    [InlineData("3.25", true)]
    [InlineData("00123", false)]
    [InlineData("1.50", false)]
    [InlineData("1,5", false)]
    [InlineData("1e5", false)]
    [InlineData("1234567890123456", false)]
    [InlineData("", false)]
    public void Only_numbers_excel_keeps_exactly_are_written_as_numbers(string value, bool expected) =>
        Assert.Equal(expected, XlsxTableWriter.IsPlainNumber(value));

    /// <summary>A workbook as Excel writes it: shared strings, rich text, styles, formulas and sparse rows.</summary>
    private static string CreateExcelWorkbook(TempFolder folder, bool date1904 = false)
    {
        var path = folder.File("excel.xlsx");
        using var document = SpreadsheetDocument.Create(path, SpreadsheetDocumentType.Workbook);
        var workbook = document.AddWorkbookPart();
        workbook.Workbook = new Workbook(
            new WorkbookProperties { Date1904 = date1904 },
            new Sheets(
                new Sheet { Name = "Summary", SheetId = 1, Id = "rId1" },
                new Sheet { Name = "Data", SheetId = 2, Id = "rId2" }));

        var strings = workbook.AddNewPart<SharedStringTablePart>();
        strings.SharedStringTable = new SharedStringTable(
            new SharedStringItem(new SpreadsheetText("Product")),
            new SharedStringItem(new SpreadsheetText("Sold")),
            new SharedStringItem(new Run(new SpreadsheetText("Rich ")), new Run(new SpreadsheetText("text"))),
            new SharedStringItem(new SpreadsheetText("Date")));

        var styles = workbook.AddNewPart<WorkbookStylesPart>();
        styles.Stylesheet = new Stylesheet(
            new NumberingFormats(new NumberingFormat { NumberFormatId = 164, FormatCode = "dd.mm.yyyy" }) { Count = 1 },
            new Fonts(new Font()) { Count = 1 },
            new Fills(new Fill()) { Count = 1 },
            new Borders(new Border()) { Count = 1 },
            new CellFormats(
                new CellFormat(),
                new CellFormat { NumberFormatId = 14, ApplyNumberFormat = true },
                new CellFormat { NumberFormatId = 164, ApplyNumberFormat = true },
                new CellFormat { NumberFormatId = 4, ApplyNumberFormat = true })
            { Count = 4 });

        var summary = workbook.AddNewPart<WorksheetPart>("rId1");
        summary.Worksheet = new Worksheet(new SheetData(new Row(new Cell { CellReference = "A1", CellValue = new CellValue("1"), DataType = CellValues.Number })));

        var data = workbook.AddNewPart<WorksheetPart>("rId2");
        data.Worksheet = new Worksheet(new SheetData(
            // An empty first row (only formatting) is skipped.
            new Row(new Cell { CellReference = "B1", StyleIndex = 3 }) { RowIndex = 1 },
            new Row(
                new Cell { CellReference = "A2", CellValue = new CellValue("0"), DataType = CellValues.SharedString },
                new Cell { CellReference = "B2", CellValue = new CellValue("1"), DataType = CellValues.SharedString },
                new Cell { CellReference = "D2", CellValue = new CellValue("3"), DataType = CellValues.SharedString })
            { RowIndex = 2 },
            new Row(
                new Cell { CellReference = "A3", CellValue = new CellValue("2"), DataType = CellValues.SharedString },
                new Cell { CellReference = "B3", CellValue = new CellValue("1234.5"), StyleIndex = 3 },
                new Cell { CellReference = "C3", CellValue = new CellValue("1"), DataType = CellValues.Boolean },
                new Cell { CellReference = "D3", CellValue = new CellValue("46037"), StyleIndex = 1 })
            { RowIndex = 3 },
            // A gap: row 4 is missing.
            new Row(
                new Cell { CellReference = "A5", DataType = CellValues.InlineString, InlineString = new InlineString(new SpreadsheetText("Inline")) },
                new Cell { CellReference = "B5", CellFormula = new CellFormula("B3*2"), CellValue = new CellValue("2469") },
                new Cell { CellReference = "C5", CellFormula = new CellFormula("NOW()") },
                new Cell { CellReference = "D5", CellValue = new CellValue("46037.75"), StyleIndex = 2 })
            { RowIndex = 5 }));
        return path;
    }

    [Fact]
    public void Excel_workbooks_are_read_with_strings_dates_booleans_and_formula_results()
    {
        using var folder = new TempFolder();
        var path = CreateExcelWorkbook(folder);

        Assert.Equal(["Summary", "Data"], XlsxSource.SheetNames(path));
        var source = XlsxSource.Open(path, "Data", hasHeader: true, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(["Product", "Sold", "Column 3", "Date"], source.Columns);
        Assert.Equal(
            [
                ["Rich text", "1234.5", "TRUE", "2026-01-15"],
                ["", "", "", ""],
                ["Inline", "2469", "", "2026-01-15 18:00:00"],
            ],
            TestData.Rows(source));
        Assert.Contains(source.Warnings, w => w.Key == "xlsxFormulasAsValues" && (int)w.Args[0] == 2);
        Assert.Contains(source.Warnings, w => w.Key == "xlsxFormulasWithoutValue" && (int)w.Args[0] == 1);
    }

    [Fact]
    public void The_first_sheet_is_read_by_default_and_a_missing_sheet_is_an_error()
    {
        using var folder = new TempFolder();
        var path = CreateExcelWorkbook(folder);
        var source = XlsxSource.Open(path, null, hasHeader: false, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("Summary", source.Sheet);
        Assert.Equal([["1"]], TestData.Rows(source));
        Assert.Equal("xlsxSheetMissing", Assert.Throws<ToolboxException>(() => XlsxSource.Open(path, "Nope", true, cancellationToken: TestContext.Current.CancellationToken)).UserMessage.Key);
    }

    [Fact]
    public void Dates_in_the_1904_date_system_are_shifted()
    {
        using var folder = new TempFolder();
        var path = CreateExcelWorkbook(folder, date1904: true);
        var source = XlsxSource.Open(path, "Data", hasHeader: true, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("2030-01-16", TestData.Rows(source)[0][3]);
    }

    [Theory]
    [InlineData("dd.mm.yyyy", true)]
    [InlineData("[$-40B]d. mmmm yyyy", true)]
    [InlineData("h:mm:ss", true)]
    [InlineData("#,##0.00", false)]
    [InlineData("0.00 \"m\"", false)]
    [InlineData("[Red]0.00", false)]
    [InlineData("@", false)]
    public void Custom_date_formats_are_recognised(string code, bool expected) =>
        Assert.Equal(expected, XlsxSource.CellStyles.IsDateFormat(code));

    [Fact]
    public void Text_files_renamed_to_xlsx_are_refused()
    {
        using var folder = new TempFolder();
        var path = folder.Write("fake.xlsx", "Name,City\n");
        Assert.Equal("xlsxNotWorkbook", Assert.Throws<ToolboxException>(() => XlsxSource.SheetNames(path)).UserMessage.Key);
    }

    [Fact]
    public void Old_xls_and_encrypted_workbooks_are_refused_with_their_own_message()
    {
        using var folder = new TempFolder();
        var path = folder.WriteBytes("old.xls", [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0, 0, 0]);
        Assert.Equal("xlsxEncryptedOrOld", Assert.Throws<ToolboxException>(() => XlsxSource.SheetNames(path)).UserMessage.Key);
    }

    [Fact]
    public void Zip_files_that_are_not_workbooks_are_refused()
    {
        using var folder = new TempFolder();
        var path = folder.File("other.xlsx");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            using var entry = new StreamWriter(zip.CreateEntry("readme.txt").Open());
            entry.Write("hello");
        }
        Assert.Equal("xlsxNotWorkbook", Assert.Throws<ToolboxException>(() => XlsxSource.SheetNames(path)).UserMessage.Key);
    }

    [Fact]
    public void Truncated_workbooks_are_refused()
    {
        using var folder = new TempFolder();
        var good = WriteWorkbook(folder, "good.xlsx", ["A"], [["1"]]);
        var bytes = File.ReadAllBytes(good);
        var path = folder.WriteBytes("cut.xlsx", bytes[..(bytes.Length / 2)]);
        Assert.Equal("xlsxNotWorkbook", Assert.Throws<ToolboxException>(() => XlsxSource.SheetNames(path)).UserMessage.Key);
    }

    [Fact]
    public void Macro_parts_are_never_read()
    {
        using var folder = new TempFolder();
        var path = CreateExcelWorkbook(folder);
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Update))
        {
            using var entry = zip.CreateEntry("xl/vbaProject.bin").Open();
            entry.Write([1, 2, 3, 4]);
        }
        var source = XlsxSource.Open(path, "Data", hasHeader: true, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(3, source.RowCount);
    }

    [Theory]
    [InlineData("A1", 0)]
    [InlineData("Z9", 25)]
    [InlineData("AA10", 26)]
    [InlineData("XFD1", 16383)]
    public void Column_indexes_are_read_from_references(string reference, int expected) =>
        Assert.Equal(expected, XlsxSource.ColumnIndex(reference));
}
