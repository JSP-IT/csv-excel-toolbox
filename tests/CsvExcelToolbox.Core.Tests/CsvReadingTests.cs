using System.Text;
using CsvExcelToolbox.Core.Formats;

namespace CsvExcelToolbox.Core.Tests;

public sealed class CsvReadingTests
{
    [Theory]
    [InlineData("a,b,c\n1,2,3\n4,5,6\n", ',')]
    [InlineData("a;b;c\n1,5;2;3\n4;5,5;6\n", ';')]
    [InlineData("a\tb\tc\n1\t2\t3\n", '\t')]
    [InlineData("a|b|c\n1|2|3\n", '|')]
    [InlineData("\"x;y\",b\n\"1;2\",3\n\"4;5\",6\n", ',')]
    [InlineData("single\nvalue\n", ',')]
    public void The_delimiter_is_detected(string text, char expected) =>
        Assert.Equal(expected, CsvSniffer.DetectDelimiter(text));

    [Fact]
    public void Detect_reads_encoding_and_delimiter_from_the_file()
    {
        using var folder = new TempFolder();
        var path = folder.Write("fi.csv", "Tuote;Hinta\nKahvi;3,50\nPulla;2,20\n");
        var settings = CsvSniffer.Detect(path);
        Assert.Equal(';', settings.Delimiter);
        Assert.Equal("utf-8", settings.Encoding);
    }

    [Fact]
    public void Quoted_fields_keep_delimiters_quotes_and_line_breaks()
    {
        using var folder = new TempFolder();
        var source = TestData.OpenCsv(folder, "Name,Note\n\"Smith, Anna\",\"She said \"\"hi\"\"\"\n\"Multi\r\nline\",x\n");
        Assert.Equal([["Smith, Anna", "She said \"hi\""], ["Multi\r\nline", "x"]], TestData.Rows(source));
        Assert.Equal(2, source.RowCount);
        Assert.Empty(source.Warnings);
    }

    [Fact]
    public void Semicolon_files_with_decimal_commas_are_read()
    {
        using var folder = new TempFolder();
        var source = TestData.OpenCsv(folder, "Tuote;Hinta\nKahvi;3,50\n", new CsvReadSettings { Delimiter = ';' });
        Assert.Equal([["Kahvi", "3,50"]], TestData.Rows(source));
    }

    [Fact]
    public void Short_rows_are_padded_and_long_rows_widen_the_table()
    {
        using var folder = new TempFolder();
        var source = TestData.OpenCsv(folder, "a,b\n1\n1,2,3\n");
        Assert.Equal(["a", "b", "Column 3"], source.Columns);
        Assert.Equal([["1", "", ""], ["1", "2", "3"]], TestData.Rows(source));
    }

    [Fact]
    public void Empty_and_repeated_headings_get_unique_names()
    {
        using var folder = new TempFolder();
        var source = TestData.OpenCsv(folder, "Amount,,Amount, Amount \n1,2,3,4\n");
        Assert.Equal(["Amount", "Column 2", "Amount (2)", "Amount (3)"], source.Columns);
    }

    [Fact]
    public void Without_a_header_every_row_is_data()
    {
        using var folder = new TempFolder();
        var source = TestData.OpenCsv(folder, "1,2\n3,4\n", new CsvReadSettings { HasHeader = false });
        Assert.Equal(["Column 1", "Column 2"], source.Columns);
        Assert.Equal(2, source.RowCount);
        Assert.Equal([["1", "2"], ["3", "4"]], TestData.Rows(source));
    }

    [Fact]
    public void An_empty_file_has_no_columns_or_rows()
    {
        using var folder = new TempFolder();
        var source = TestData.OpenCsv(folder, string.Empty);
        Assert.Empty(source.Columns);
        Assert.Equal(0, source.RowCount);
        Assert.Empty(TestData.Rows(source));
    }

    [Fact]
    public void A_file_without_a_final_line_break_is_read_completely()
    {
        using var folder = new TempFolder();
        var source = TestData.OpenCsv(folder, "a,b\r\n1,2\r\n3,4");
        Assert.Equal([["1", "2"], ["3", "4"]], TestData.Rows(source));
    }

    [Fact]
    public void Broken_quoting_is_read_as_well_as_possible_and_reported_with_line_numbers()
    {
        using var folder = new TempFolder();
        var source = TestData.OpenCsv(folder, "a,b\n1,2\nab\"c,3\n\"x\"y,4\n5,6\n");
        var rows = TestData.Rows(source);
        Assert.Equal(4, rows.Length);
        Assert.Equal(["5", "6"], rows[3]);
        var warning = Assert.Single(source.Warnings);
        Assert.Equal("csvBadQuotes", warning.Key);
        Assert.Equal(2, warning.Args[0]);
        Assert.Equal("3, 4", warning.Args[1]);
    }

    [Fact]
    public void An_unclosed_quote_in_a_large_file_stops_with_an_error_instead_of_filling_the_memory()
    {
        using var folder = new TempFolder();
        var path = folder.File("unclosed.csv");
        using (var writer = new StreamWriter(path))
        {
            writer.Write("a,b\n\"never closed,");
            var line = new string('x', 1023) + "\n";
            for (var i = 0; i < (CsvSource.MaxRowBytes / 1024) + 64; i++)
            {
                writer.Write(line);
            }
        }
        var error = Assert.Throws<ToolboxException>(() => CsvSource.Open(path, new CsvReadSettings(), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal("csvRowTooLong", error.UserMessage.Key);
    }

    [Fact]
    public void Too_many_columns_are_refused()
    {
        using var folder = new TempFolder();
        var text = string.Join(',', Enumerable.Range(0, CsvSource.MaxColumns + 1)) + "\n";
        var error = Assert.Throws<ToolboxException>(() => TestData.OpenCsv(folder, text));
        Assert.Equal("tooManyColumns", error.UserMessage.Key);
    }

    [Fact]
    public void The_preview_holds_the_first_thousand_rows_and_the_count_all_of_them()
    {
        using var folder = new TempFolder();
        var text = new StringBuilder("n\n");
        for (var i = 0; i < 5000; i++)
        {
            text.Append(i).Append('\n');
        }
        var source = TestData.OpenCsv(folder, text.ToString());
        Assert.Equal(5000, source.RowCount);
        Assert.Equal(1000, source.Preview.Count);
        Assert.Equal("999", source.Preview[^1][0]);
    }

    [Fact]
    public void Opening_can_be_cancelled()
    {
        using var folder = new TempFolder();
        var path = folder.Write("a.csv", "a\n1\n");
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => CsvSource.Open(path, new CsvReadSettings(), cancellationToken: cancel.Token));
    }

    [Fact]
    public void Merged_files_match_columns_by_name_and_can_name_the_source()
    {
        var first = TestData.Table(["Name", "City"], ["Anna", "Oulu"]);
        var second = TestData.Table(["City", "Phone"], ["Turku", "040"]);
        var merged = new MergedSource([(first, "a.csv"), (second, "b.xlsx")], "File");

        Assert.Equal(["File", "Name", "City", "Phone"], merged.Columns);
        Assert.Equal(2, merged.RowCount);
        Assert.Equal([["a.csv", "Anna", "Oulu", ""], ["b.xlsx", "", "Turku", "040"]], TestData.Rows(merged));
    }
}
