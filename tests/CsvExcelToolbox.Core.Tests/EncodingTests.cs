using System.Text;
using CsvExcelToolbox.Core.Formats;
using CsvExcelToolbox.Core.Text;

namespace CsvExcelToolbox.Core.Tests;

public sealed class EncodingTests
{
    private const string Finnish = "Nimi,Kaupunki\nÄänekosken Öljy Oy,Jyväskylä\nSörnäisten Kahvila,Helsinki\n";

    static EncodingTests()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    [Theory]
    [InlineData(new byte[] { 0xEF, 0xBB, 0xBF, 0x61 }, TextEncodings.Utf8)]
    [InlineData(new byte[] { 0xFF, 0xFE, 0x61, 0x00 }, TextEncodings.Utf16Le)]
    [InlineData(new byte[] { 0xFE, 0xFF, 0x00, 0x61 }, TextEncodings.Utf16Be)]
    [InlineData(new byte[] { 0x61, 0x2C, 0x62 }, TextEncodings.Utf8)]
    [InlineData(new byte[] { 0x61, 0xE4, 0x62 }, TextEncodings.Windows1252)]
    [InlineData(new byte[] { 0x61, 0xC3, 0xA4, 0x62 }, TextEncodings.Utf8)]
    public void Detect_recognises_byte_order_marks_and_content(byte[] sample, string expected) =>
        Assert.Equal(expected, TextEncodings.Detect(sample, isWholeFile: true));

    [Fact]
    public void Detect_finds_utf16_without_byte_order_mark()
    {
        Assert.Equal(TextEncodings.Utf16Le, TextEncodings.Detect(new UnicodeEncoding(false, false).GetBytes("Name,City\nAnna,Oulu\n"), true));
        Assert.Equal(TextEncodings.Utf16Be, TextEncodings.Detect(new UnicodeEncoding(true, false).GetBytes("Name,City\nAnna,Oulu\n"), true));
    }

    [Fact]
    public void Detect_ignores_a_character_cut_off_at_the_end_of_the_sample()
    {
        var bytes = Encoding.UTF8.GetBytes("abc ä");
        var cut = bytes.AsSpan(0, bytes.Length - 1);
        Assert.Equal(TextEncodings.Utf8, TextEncodings.Detect(cut, isWholeFile: false));
        Assert.Equal(TextEncodings.Windows1252, TextEncodings.Detect(cut, isWholeFile: true));
    }

    public static TheoryData<string> FileEncodings => new([TextEncodings.Utf8, TextEncodings.Utf8Bom, TextEncodings.Utf16Le, TextEncodings.Utf16Be, TextEncodings.Windows1252]);

    [Theory]
    [MemberData(nameof(FileEncodings))]
    public void Csv_files_in_each_encoding_are_detected_and_read(string encodingId)
    {
        Encoding encoding = encodingId switch
        {
            TextEncodings.Utf8 => new UTF8Encoding(false),
            TextEncodings.Utf8Bom => new UTF8Encoding(true),
            TextEncodings.Utf16Le => new UnicodeEncoding(false, true),
            TextEncodings.Utf16Be => new UnicodeEncoding(true, true),
            _ => Encoding.GetEncoding(1252),
        };
        using var folder = new TempFolder();
        var source = TestData.OpenCsv(folder, Finnish, encoding: encoding);

        Assert.Equal(["Nimi", "Kaupunki"], source.Columns);
        Assert.Equal(
            [["Äänekosken Öljy Oy", "Jyväskylä"], ["Sörnäisten Kahvila", "Helsinki"]],
            TestData.Rows(source));
    }

    [Fact]
    public void A_chosen_encoding_overrides_detection()
    {
        using var folder = new TempFolder();
        var path = folder.Write("latin9.csv", "Hinta\n10 €\n", Encoding.GetEncoding(28605));
        var source = CsvSource.Open(path, new CsvReadSettings { Encoding = TextEncodings.Latin9 }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("10 €", TestData.Rows(source)[0][0]);
    }

    [Fact]
    public void Invalid_bytes_become_replacement_characters_instead_of_failing()
    {
        using var folder = new TempFolder();
        var path = folder.WriteBytes("bad.csv", [.. "a\nx"u8, 0xFF, .. "y\n"u8]);
        var source = CsvSource.Open(path, new CsvReadSettings { Encoding = TextEncodings.Utf8 }, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal("x\uFFFDy", TestData.Rows(source)[0][0]);
    }

    [Fact]
    public void Writing_counts_characters_the_encoding_cannot_represent()
    {
        using var stream = new MemoryStream();
        using (var writer = new CsvTableWriter(stream, new CsvWriteSettings { Encoding = TextEncodings.Windows1252 }))
        {
            writer.WriteHeader(["Name"]);
            writer.WriteRow(["Łódź 東京"]);
            writer.Complete();
            Assert.Contains(writer.Warnings, w => w.Key == "encodingReplaced" && (int)w.Args[0] == 4);
        }
        Assert.Equal("Name\r\n?\u00F3d? ??\r\n", Encoding.GetEncoding(1252).GetString(stream.ToArray()));
    }

    [Fact]
    public void Utf8_with_byte_order_mark_is_written_for_excel()
    {
        using var stream = new MemoryStream();
        using (var writer = new CsvTableWriter(stream, new CsvWriteSettings()))
        {
            writer.WriteHeader(["Kaupunki"]);
            writer.Complete();
        }
        Assert.Equal([0xEF, 0xBB, 0xBF], stream.ToArray()[..3]);
    }

    [Fact]
    public void Unknown_encodings_are_refused() =>
        Assert.Equal("unknownEncoding", Assert.Throws<ToolboxException>(() => TextEncodings.ForReading("ebcdic")).UserMessage.Key);
}
