using System.Globalization;
using CsvExcelToolbox.Core.Formats;
using CsvExcelToolbox.Core.Presets;
using CsvExcelToolbox.Core.Suite;
using CsvExcelToolbox.Core.Transforms;

namespace CsvExcelToolbox.Core.Export;

public enum OutputFormat
{
    Csv,
    Xlsx,
}

public enum SplitMode
{
    None,

    /// <summary>A new file after every <see cref="ExportOptions.RowsPerFile"/> rows.</summary>
    RowCount,

    /// <summary>One file for each value of <see cref="ExportOptions.SplitColumn"/>.</summary>
    ColumnValue,
}

public sealed record ExportOptions
{
    public OutputFormat Format { get; init; } = OutputFormat.Csv;

    /// <summary>The file to write. When splitting, the files are named after it: sales_001.csv, sales_Helsinki.csv.</summary>
    public string TargetPath { get; init; } = string.Empty;

    public CsvWriteSettings Csv { get; init; } = new();

    public XlsxWriteSettings Xlsx { get; init; } = new();

    public SplitMode Split { get; init; } = SplitMode.None;

    public int RowsPerFile { get; init; } = 100_000;

    public string SplitColumn { get; init; } = string.Empty;

    /// <summary>The most files one export may create.</summary>
    public int MaxFiles { get; init; } = 500;
}

/// <summary>
/// The files of an export, written to temporary files next to their targets. Nothing is replaced until
/// <see cref="Commit"/>: when a target exists, and especially when it is one of the source files, the user is asked
/// first. Disposing without committing deletes the temporary files.
/// </summary>
public sealed class PreparedExport : IDisposable
{
    private readonly List<(string Temp, string Target)> _files;
    private bool _committed;

    internal PreparedExport(List<(string Temp, string Target)> files, IReadOnlyList<string> sources, long rows, IReadOnlyList<UserMessage> warnings)
    {
        _files = files;
        RowsWritten = rows;
        Warnings = warnings;
        Targets = files.Select(f => f.Target).ToArray();
        ExistingTargets = Targets.Where(File.Exists).ToArray();
        SourceTargets = Targets.Where(t => sources.Any(s => SamePath(s, t))).ToArray();
    }

    public IReadOnlyList<string> Targets { get; }

    /// <summary>Targets that already exist and would be replaced.</summary>
    public IReadOnlyList<string> ExistingTargets { get; }

    /// <summary>Targets that are files being read: replacing them loses the original data.</summary>
    public IReadOnlyList<string> SourceTargets { get; }

    public long RowsWritten { get; }

    public IReadOnlyList<UserMessage> Warnings { get; }

    /// <summary>Moves the files into place.</summary>
    /// <param name="replaceExisting">Must be true when any target exists; the caller sets it only after asking the user.</param>
    public void Commit(bool replaceExisting)
    {
        if (_committed)
        {
            return;
        }
        if (!replaceExisting && Targets.Any(File.Exists))
        {
            throw new ToolboxException("targetExists", Targets.First(File.Exists));
        }
        foreach (var (temp, target) in _files)
        {
            File.Move(temp, target, overwrite: replaceExisting);
        }
        _committed = true;
    }

    public void Dispose()
    {
        if (_committed)
        {
            return;
        }
        foreach (var (temp, _) in _files)
        {
            TryDelete(temp);
        }
    }

    internal static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            // Left for the user to delete; the name starts with a dot and ends with .tmp.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>Whether two paths are the same file. Windows and macOS file systems usually ignore case.</summary>
    public static bool SamePath(string a, string b) =>
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
}

/// <summary>Writes the result of a pipeline to one or more files.</summary>
public static class Exporter
{
    public static PreparedExport Prepare(Pipeline pipeline, IReadOnlyList<string> sourceFiles, ExportOptions options, CancellationToken cancellationToken, Action<long>? onRow = null)
    {
        if (pipeline.HasErrors)
        {
            throw new ToolboxException("pipelineHasErrors");
        }
        if (string.IsNullOrWhiteSpace(options.TargetPath))
        {
            throw new ToolboxException("targetMissing");
        }
        var template = pipeline.Template?.Template;
        if (pipeline.Template is { } output)
        {
            options = options.Format == OutputFormat.Csv ? options with { Csv = SuiteTemplate.Csv(output.Language) } : throw new ToolboxException("templateNeedsCsv");
        }
        var target = Path.GetFullPath(options.TargetPath);
        var folder = Path.GetDirectoryName(target) ?? throw new ToolboxException("targetMissing");
        var stem = Path.GetFileNameWithoutExtension(target);
        var extension = options.Format == OutputFormat.Csv ? ".csv" : ".xlsx";
        var splitIndex = options.Split == SplitMode.ColumnValue ? ColumnLookup.Require(pipeline.Columns, options.SplitColumn) : -1;
        if (options.Split == SplitMode.RowCount && options.RowsPerFile < 1)
        {
            throw new ToolboxException("rowsPerFileInvalid");
        }

        var files = new List<(string Temp, string Target)>();
        var writers = new Dictionary<string, ITableWriter>(StringComparer.OrdinalIgnoreCase);
        var written = new Dictionary<ITableWriter, long>();
        var warnings = new List<UserMessage>();
        ITableWriter? current = null;
        long rows = 0;
        long rowsInFile = 0;
        try
        {
            ITableWriter Open(string name)
            {
                if (files.Count >= options.MaxFiles)
                {
                    throw new ToolboxException("tooManyFiles", options.MaxFiles);
                }
                var path = Path.Combine(folder, name + extension);
                var temp = Path.Combine(folder, $".{name}.{Guid.NewGuid():N}.tmp");
                files.Add((temp, path));
                var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024);
                try
                {
                    ITableWriter writer = options.Format == OutputFormat.Csv ? new CsvTableWriter(stream, options.Csv) : new OwningWriter(new XlsxTableWriter(stream, options.Xlsx), stream);
                    writer.WriteHeader(pipeline.Columns);
                    return writer;
                }
                catch
                {
                    stream.Dispose();
                    throw;
                }
            }

            if (options.Split == SplitMode.None)
            {
                current = Open(stem);
                writers[stem] = current;
            }
            foreach (var row in pipeline.ReadRows())
            {
                cancellationToken.ThrowIfCancellationRequested();
                ITableWriter writer;
                switch (options.Split)
                {
                    case SplitMode.RowCount:
                        if (current is null || rowsInFile >= options.RowsPerFile)
                        {
                            var name = string.Create(CultureInfo.InvariantCulture, $"{stem}_{files.Count + 1:000}");
                            current = Open(name);
                            writers[name] = current;
                            rowsInFile = 0;
                        }
                        writer = current;
                        break;
                    case SplitMode.ColumnValue:
                        var value = row[splitIndex].Trim();
                        var key = $"{stem}_{FileNames.Safe(value, "empty")}";
                        if (!writers.TryGetValue(key, out writer!))
                        {
                            writer = Open(key);
                            writers[key] = writer;
                        }
                        break;
                    default:
                        writer = current!;
                        break;
                }
                if (template is not null)
                {
                    written[writer] = written.GetValueOrDefault(writer) + 1;
                    if (written[writer] > template.MaxRows)
                    {
                        throw new ToolboxException("templateTooManyRows", template.Title, template.MaxRows);
                    }
                }
                writer.WriteRow(row);
                rowsInFile++;
                rows++;
                onRow?.Invoke(rows);
            }
            if (writers.Count == 0)
            {
                // Splitting an empty result still produces a file with the headings.
                var name = options.Split == SplitMode.RowCount ? string.Create(CultureInfo.InvariantCulture, $"{stem}_001") : stem;
                writers[name] = Open(name);
            }
            foreach (var writer in writers.Values)
            {
                writer.Complete();
                warnings.AddRange(writer.Warnings);
            }
        }
        catch
        {
            foreach (var writer in writers.Values)
            {
                writer.Dispose();
            }
            foreach (var (temp, _) in files)
            {
                PreparedExport.TryDelete(temp);
            }
            throw;
        }
        foreach (var writer in writers.Values)
        {
            writer.Dispose();
        }
        if (template?.MaxBytes is { } maxBytes && files.Any(f => new FileInfo(f.Temp).Length > maxBytes))
        {
            files.ForEach(f => PreparedExport.TryDelete(f.Temp));
            throw new ToolboxException("templateFileTooLarge", template.Title, maxBytes / (1024 * 1024));
        }
        var merged = warnings.GroupBy(w => w.Key).Select(g => g.Count() == 1 ? g.First() : new UserMessage(g.Key, [g.Sum(w => Convert.ToInt64(w.Args[0], CultureInfo.InvariantCulture)), .. g.First().Args.Skip(1)])).ToList();
        if (template is { KeepsApostrophe: true } && merged.FirstOrDefault(w => w.Key == "formulasProtected") is { } apostrophes)
        {
            merged.Add(new UserMessage("templateApostrophe", template.Title, apostrophes.Args[0]));
        }
        return new PreparedExport(files, sourceFiles, rows, merged);
    }

    /// <summary>The XLSX writer leaves its stream open (the zip archive needs it until the end); this closes it.</summary>
    private sealed class OwningWriter(XlsxTableWriter inner, Stream stream) : ITableWriter
    {
        public IReadOnlyList<UserMessage> Warnings => inner.Warnings;

        public void WriteHeader(IReadOnlyList<string> columns) => inner.WriteHeader(columns);

        public void WriteRow(string[] row) => inner.WriteRow(row);

        public void Complete()
        {
            inner.Complete();
            stream.Flush();
        }

        public void Dispose()
        {
            inner.Dispose();
            stream.Dispose();
        }
    }
}
