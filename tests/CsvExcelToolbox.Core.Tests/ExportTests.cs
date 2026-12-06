using System.Text;
using CsvExcelToolbox.Core.Export;
using CsvExcelToolbox.Core.Formats;
using CsvExcelToolbox.Core.Transforms;

namespace CsvExcelToolbox.Core.Tests;

public sealed class ExportTests
{
    private static Pipeline Pipe(params string[][] rows) => Pipeline.Build(TestData.Table(["Name", "City"], rows), [], TestData.Context());

    private static string ReadText(string path) => File.ReadAllText(path, Encoding.UTF8);

    [Fact]
    public void Csv_export_writes_rfc4180_with_formula_protection()
    {
        using var folder = new TempFolder();
        var target = folder.File("out.csv");
        using (var export = Exporter.Prepare(Pipe(["=HYPERLINK(\"x\")", "Oulu"], ["-12.5", "+358 40"], ["Smith, Anna", "@SUM(1)"]), [], new ExportOptions { TargetPath = target }, TestContext.Current.CancellationToken))
        {
            Assert.Equal(3, export.RowsWritten);
            Assert.Equal("formulasProtected", Assert.Single(export.Warnings).Key);
            Assert.Equal(3, Convert.ToInt32(Assert.Single(export.Warnings).Args[0], System.Globalization.CultureInfo.InvariantCulture));
            Assert.False(File.Exists(target));
            export.Commit(replaceExisting: false);
        }
        Assert.Equal("Name,City\r\n\"'=HYPERLINK(\"\"x\"\")\",Oulu\r\n-12.5,'+358 40\r\n\"Smith, Anna\",'@SUM(1)\r\n", ReadText(target));
        Assert.Equal([0xEF, 0xBB, 0xBF], File.ReadAllBytes(target)[..3]);
        Assert.Single(Directory.GetFiles(folder.Path));
    }

    [Fact]
    public void Formula_protection_can_be_turned_off_and_settings_are_used()
    {
        using var folder = new TempFolder();
        var target = folder.File("out.csv");
        var options = new ExportOptions
        {
            TargetPath = target,
            Csv = new CsvWriteSettings { Delimiter = ';', ProtectFormulas = false, NewLine = "\n", Encoding = "utf-8" },
        };
        using (var export = Exporter.Prepare(Pipe(["=1+1", "a;b"]), [], options, TestContext.Current.CancellationToken))
        {
            Assert.Empty(export.Warnings);
            export.Commit(false);
        }
        Assert.Equal("Name;City\n=1+1;\"a;b\"\n", ReadText(target));
    }

    [Theory]
    [InlineData("=1", true)]
    [InlineData("+1 (555) 0100", true)]
    [InlineData("-cmd", true)]
    [InlineData("@x", true)]
    [InlineData("\tx", true)]
    [InlineData("\rx", true)]
    [InlineData("-12", false)]
    [InlineData("+3,5", false)]
    [InlineData("-1e5", false)]
    [InlineData("a=1", false)]
    [InlineData("", false)]
    public void Formula_protection_spares_plain_numbers(string value, bool expected) =>
        Assert.Equal(expected, CsvTableWriter.NeedsProtection(value));

    [Fact]
    public void Exported_csv_reads_back_the_same()
    {
        using var folder = new TempFolder();
        string[][] rows = [["Line\nbreak", "\"quoted\""], ["  spaces  ", ""], ["Ääkköset €", "東京"]];
        var target = folder.File("round.csv");
        using (var export = Exporter.Prepare(Pipe(rows), [], new ExportOptions { TargetPath = target, Csv = new CsvWriteSettings { ProtectFormulas = false } }, TestContext.Current.CancellationToken))
        {
            export.Commit(false);
        }
        var source = CsvSource.Open(target, new CsvReadSettings(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(["Name", "City"], source.Columns);
        Assert.Equal(rows, TestData.Rows(source));
    }

    [Fact]
    public void Splitting_by_row_count_numbers_the_files()
    {
        using var folder = new TempFolder();
        var rows = Enumerable.Range(1, 5).Select(i => new[] { $"n{i}", "x" }).ToArray();
        using var export = Exporter.Prepare(Pipe(rows), [], new ExportOptions { TargetPath = folder.File("part.csv"), Split = SplitMode.RowCount, RowsPerFile = 2 }, TestContext.Current.CancellationToken);
        export.Commit(false);

        Assert.Equal(["part_001.csv", "part_002.csv", "part_003.csv"], export.Targets.Select(Path.GetFileName));
        Assert.Equal("Name,City\r\nn5,x\r\n", ReadText(folder.File("part_003.csv")));
    }

    [Fact]
    public void Splitting_by_column_value_makes_one_file_per_value()
    {
        using var folder = new TempFolder();
        using var export = Exporter.Prepare(Pipe(["a", "Oulu"], ["b", "Turku"], ["c", "oulu"], ["d", ""], ["e", "../x"]), [], new ExportOptions { TargetPath = folder.File("by.xlsx"), Format = OutputFormat.Xlsx, Split = SplitMode.ColumnValue, SplitColumn = "City" }, TestContext.Current.CancellationToken);
        export.Commit(false);

        Assert.Equal(["by_Oulu.xlsx", "by_Turku.xlsx", "by_empty.xlsx", "by_.._x.xlsx"], export.Targets.Select(Path.GetFileName));
        Assert.All(export.Targets, t => Assert.Equal(folder.Path, Path.GetDirectoryName(t)));
        var oulu = XlsxSource.Open(folder.File("by_Oulu.xlsx"), null, true, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal([["a", "Oulu"], ["c", "oulu"]], TestData.Rows(oulu));
    }

    [Fact]
    public void Too_many_files_stop_the_export_and_leave_nothing_behind()
    {
        using var folder = new TempFolder();
        var rows = Enumerable.Range(1, 20).Select(i => new[] { "n", $"city{i}" }).ToArray();
        var error = Assert.Throws<ToolboxException>(() => Exporter.Prepare(Pipe(rows), [], new ExportOptions { TargetPath = folder.File("x.csv"), Split = SplitMode.ColumnValue, SplitColumn = "City", MaxFiles = 10 }, TestContext.Current.CancellationToken));
        Assert.Equal("tooManyFiles", error.UserMessage.Key);
        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    [Fact]
    public void An_empty_result_still_gets_a_file_with_headings()
    {
        using var folder = new TempFolder();
        using var export = Exporter.Prepare(Pipe(), [], new ExportOptions { TargetPath = folder.File("empty.csv"), Split = SplitMode.RowCount, RowsPerFile = 10 }, TestContext.Current.CancellationToken);
        export.Commit(false);
        Assert.Equal("Name,City\r\n", ReadText(Assert.Single(export.Targets)));
    }

    [Fact]
    public void Existing_files_are_not_replaced_without_permission()
    {
        using var folder = new TempFolder();
        var target = folder.Write("out.csv", "old");
        using (var export = Exporter.Prepare(Pipe(["a", "b"]), [], new ExportOptions { TargetPath = target }, TestContext.Current.CancellationToken))
        {
            Assert.Equal([target], export.ExistingTargets);
            Assert.Empty(export.SourceTargets);
            Assert.Equal("targetExists", Assert.Throws<ToolboxException>(() => export.Commit(false)).UserMessage.Key);
            Assert.Equal("old", File.ReadAllText(target));
        }
        // Disposing without committing removes the temporary file.
        Assert.Equal([target], Directory.GetFiles(folder.Path));
    }

    [Fact]
    public void Writing_over_a_source_file_is_flagged_and_works_after_confirmation()
    {
        using var folder = new TempFolder();
        var path = folder.Write("data.csv", "Name,City\n a ,Oulu\n");
        var source = CsvSource.Open(path, new CsvReadSettings(), cancellationToken: TestContext.Current.CancellationToken);
        var pipeline = Pipeline.Build(source, [new TrimStep()], TestData.Context());
        using var export = Exporter.Prepare(pipeline, source.Files, new ExportOptions { TargetPath = path, Csv = new CsvWriteSettings { Encoding = "utf-8" } }, TestContext.Current.CancellationToken);

        Assert.Equal([Path.GetFullPath(path)], export.SourceTargets);
        Assert.Equal("Name,City\n a ,Oulu\n", File.ReadAllText(path));
        export.Commit(replaceExisting: true);
        Assert.Equal("Name,City\r\na,Oulu\r\n", File.ReadAllText(path));
    }

    [Fact]
    public void A_pipeline_with_errors_cannot_be_exported()
    {
        using var folder = new TempFolder();
        var pipeline = Pipeline.Build(TestData.Table(["A"], ["1"]), [new FilterStep { Column = "B" }], TestData.Context());
        Assert.Equal("pipelineHasErrors", Assert.Throws<ToolboxException>(() => Exporter.Prepare(pipeline, [], new ExportOptions { TargetPath = folder.File("x.csv") }, TestContext.Current.CancellationToken)).UserMessage.Key);
    }

    [Fact]
    public void A_cancelled_export_leaves_nothing_behind()
    {
        using var folder = new TempFolder();
        using var cancel = new CancellationTokenSource();
        var rows = Enumerable.Range(0, 1000).Select(i => new[] { "n", i.ToString(System.Globalization.CultureInfo.InvariantCulture) }).ToArray();
        Assert.ThrowsAny<OperationCanceledException>(() => Exporter.Prepare(Pipe(rows), [], new ExportOptions { TargetPath = folder.File("x.xlsx"), Format = OutputFormat.Xlsx }, cancel.Token, n =>
        {
            if (n == 10)
            {
                cancel.Cancel();
            }
        }));
        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    [Fact]
    public void Paths_are_compared_as_the_file_system_does()
    {
        Assert.True(PreparedExport.SamePath("a/b/../c.csv", "a/c.csv"));
        Assert.Equal(!OperatingSystem.IsLinux(), PreparedExport.SamePath("A.csv", "a.csv"));
    }

    [Fact]
    public void A_large_table_streams_through_in_bounded_memory()
    {
        using var folder = new TempFolder();
        var input = folder.File("big.csv");
        const int count = 200_000;
        using (var writer = new StreamWriter(input))
        {
            writer.Write("Id,Name,Group\n");
            for (var i = 0; i < count; i++)
            {
                writer.Write($"{i},Name {i % 5000},{i % 7}\n");
            }
        }
        var source = CsvSource.Open(input, new CsvReadSettings(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(count, source.RowCount);

        var before = GC.GetTotalMemory(forceFullCollection: true);
        var pipeline = Pipeline.Build(source, [new FilterStep { Column = "Group", Operator = FilterOperator.NotEquals, Value = "3" }, new TrimStep()], TestData.Context());
        long peak = 0;
        using var export = Exporter.Prepare(pipeline, source.Files, new ExportOptions { TargetPath = folder.File("filtered.xlsx"), Format = OutputFormat.Xlsx }, TestContext.Current.CancellationToken, n =>
        {
            if (n % 50_000 == 0)
            {
                peak = Math.Max(peak, GC.GetTotalMemory(false) - before);
            }
        });
        export.Commit(false);

        var expected = Enumerable.Range(0, count).Count(i => i % 7 != 3);
        Assert.Equal(expected, export.RowsWritten);
        Assert.True(peak < 200L * 1024 * 1024, $"Memory grew by {peak / 1024 / 1024} MB.");
        var result = XlsxSource.Open(folder.File("filtered.xlsx"), null, true, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(expected, result.RowCount);
    }
}
