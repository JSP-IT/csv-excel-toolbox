using System.Globalization;
using System.Text;
using CsvExcelToolbox.Core.Data;
using CsvExcelToolbox.Core.Formats;
using CsvExcelToolbox.Core.Transforms;

namespace CsvExcelToolbox.Core.Tests;

/// <summary>A folder that is deleted after the test.</summary>
internal sealed class TempFolder : IDisposable
{
    public TempFolder()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "csv-excel-toolbox-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public string Write(string name, string text, Encoding? encoding = null)
    {
        var path = File(name);
        System.IO.File.WriteAllText(path, text, encoding ?? new UTF8Encoding(false));
        return path;
    }

    public string WriteBytes(string name, byte[] bytes)
    {
        var path = File(name);
        System.IO.File.WriteAllBytes(path, bytes);
        return path;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}

internal static class TestData
{
    public static StepContext Context(string culture = "en-US") => new(CultureInfo.GetCultureInfo(culture), TestContext.Current.CancellationToken);

    public static MemorySource Table(string[] columns, params string[][] rows) => new(columns, rows);

    public static CsvSource OpenCsv(TempFolder folder, string text, CsvReadSettings? settings = null, Encoding? encoding = null) =>
        CsvSource.Open(folder.Write("input.csv", text, encoding), settings ?? new CsvReadSettings(), cancellationToken: TestContext.Current.CancellationToken);

    public static string[][] Rows(ITableSource source) => source.ReadRows(TestContext.Current.CancellationToken).ToArray();

    public static string[][] Run(ITableSource source, params Step[] steps)
    {
        var pipeline = Pipeline.Build(source, steps, Context());
        Assert.False(pipeline.HasErrors, string.Join("; ", pipeline.Outcomes.Where(o => o.Error is not null).Select(o => o.Error!.ToString())));
        return pipeline.ReadRows().ToArray();
    }

    public static string[] Column(string[][] rows, int index) => rows.Select(r => r[index]).ToArray();
}
