using System.Globalization;
using System.Reflection;
using CsvExcelToolbox.Core;
using CsvExcelToolbox.Core.Data;
using CsvExcelToolbox.Core.Export;
using CsvExcelToolbox.Core.Formats;
using CsvExcelToolbox.Core.Localization;
using CsvExcelToolbox.Core.Presets;
using CsvExcelToolbox.Core.Suite;
using CsvExcelToolbox.Core.Transforms;

namespace CsvExcelToolbox.Cli;

/// <summary>
/// Runs a preset on files without a window. Reading, the steps and writing are those of the core library that the
/// application uses too; the tool has no rules of its own for the data. It only reads and writes files.
/// </summary>
internal static class Tool
{
    /// <summary>The files were written.</summary>
    public const int Done = 0;

    /// <summary>A file, a preset or the data was refused, or a file could not be read or written. Nothing was replaced.</summary>
    public const int Refused = 1;

    /// <summary>The arguments are wrong.</summary>
    public const int WrongUsage = 2;

    /// <summary>How many mistakes of a template are written to the standard error.</summary>
    private const int ShownMistakes = 20;

    /// <param name="args">The arguments.</param>
    /// <param name="output">Gets the result, the help and the version.</param>
    /// <param name="error">Gets errors and notes about the data.</param>
    /// <param name="presetFolder">The folder of the presets saved in the application.</param>
    /// <param name="cancellationToken">Stops the work; nothing is then written.</param>
    public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error, string presetFolder, CancellationToken cancellationToken)
    {
        var texts = new Texts(CommandLine.LanguageIn(args) ?? Texts.LanguageFor(CultureInfo.CurrentUICulture));
        var line = CommandLine.Parse(args);
        if (line.Error is { } wrong)
        {
            error.WriteLine(texts.Format(wrong));
            error.WriteLine(texts["cli.seeHelp"]);
            return WrongUsage;
        }
        if (line.Help)
        {
            output.WriteLine(texts["cli.help"]);
            return Done;
        }
        if (line.Version)
        {
            output.WriteLine("csv-toolbox " + typeof(Tool).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]);
            return Done;
        }

        try
        {
            var steps = Steps(line, presetFolder);
            if (line.Report.Length > 0 && !steps.Any(s => s is SuiteTemplateStep { Enabled: true }))
            {
                throw new ToolboxException("cli.reportNeedsTemplate");
            }
            var tables = OpenFiles(line, cancellationToken);
            foreach (var (table, name) in tables)
            {
                foreach (var warning in table.Warnings)
                {
                    error.WriteLine($"{name}: {texts.Format(warning)}");
                }
            }
            var source = SourceFiles.Combine(tables, line.SourceColumn);
            var pipeline = Pipeline.Build(source, steps, new StepContext(line.Culture, cancellationToken));
            foreach (var outcome in pipeline.Outcomes)
            {
                foreach (var message in outcome.Error is null ? outcome.Warnings : [outcome.Error])
                {
                    error.WriteLine(texts.Format("message.step", outcome.Index + 1, texts.Format(message)));
                }
            }
            if (pipeline.Report is { } report)
            {
                WriteMistakes(line, source, report, texts, error);
            }
            if (pipeline.Template is not null && line.ChoosesCsv)
            {
                throw new ToolboxException("cli.templateDecides");
            }
            return pipeline.HasErrors ? Refused : Write(line, source, pipeline, texts, output, error, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            error.WriteLine(texts["status.exportCancelled"]);
        }
        catch (FileProblem e)
        {
            error.WriteLine($"{e.File}: {texts.Format(e.Problem)}");
        }
        catch (ToolboxException e)
        {
            error.WriteLine(texts.Format(e.UserMessage));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            error.WriteLine(texts.Format("error.fileWrite", e.Message));
        }
        return Refused;
    }

    private static int Write(CommandLine line, ITableSource source, Pipeline pipeline, Texts texts, TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        var options = new ExportOptions
        {
            Format = line.Format,
            TargetPath = line.Output,
            Csv = line.Csv,
            Split = line.Split,
            RowsPerFile = line.RowsPerFile,
            SplitColumn = line.SplitColumn,
        };
        using var prepared = Exporter.Prepare(pipeline, source.Files, options, cancellationToken);
        if (prepared.SourceTargets.Count > 0)
        {
            throw new FileProblem(prepared.SourceTargets[0], new UserMessage("cli.sourceTarget"));
        }
        if (prepared.ExistingTargets.Count > 0 && !line.Overwrite)
        {
            throw new FileProblem(prepared.ExistingTargets[0], new UserMessage("cli.targetExists"));
        }
        prepared.Commit(line.Overwrite);
        foreach (var warning in prepared.Warnings)
        {
            error.WriteLine(texts.Format(warning));
        }
        output.WriteLine(prepared.Targets.Count == 1
            ? texts.Format("status.exported", prepared.RowsWritten, prepared.Targets[0])
            : texts.Format("status.exportedFiles", prepared.RowsWritten, prepared.Targets.Count, Path.GetDirectoryName(prepared.Targets[0]) ?? string.Empty));
        return Done;
    }

    /// <summary>The steps of the preset, and after them the template.</summary>
    private static List<Step> Steps(CommandLine line, string presetFolder)
    {
        List<Step> steps = line.Preset.Length == 0 ? [] : [.. ReadPreset(line.Preset, presetFolder).Steps];
        if (line.Template.Length > 0)
        {
            steps.Add(new SuiteTemplateStep { Template = line.Template, Language = line.TemplateLanguage ?? "en" });
        }
        return steps;
    }

    /// <summary>Tells the first mistakes that the template found, and saves the list if it was asked for.</summary>
    private static void WriteMistakes(CommandLine line, ITableSource source, TemplateReport report, Texts texts, TextWriter error)
    {
        foreach (var problem in report.Problems.Take(ShownMistakes))
        {
            error.WriteLine(texts.Format(problem.Message));
        }
        if (report.ProblemCount > ShownMistakes)
        {
            error.WriteLine(texts.Format("cli.moreMistakes", report.ProblemCount - ShownMistakes));
        }
        if (line.Report.Length == 0)
        {
            return;
        }
        if (source.Files.Append(line.Output).Any(f => PreparedExport.SamePath(f, line.Report)))
        {
            throw new FileProblem(line.Report, new UserMessage("cli.sourceTarget"));
        }
        if (File.Exists(line.Report) && !line.Overwrite)
        {
            throw new FileProblem(line.Report, new UserMessage("cli.targetExists"));
        }
        report.Save(line.Report, texts, line.Overwrite);
        error.WriteLine(texts.Format("cli.reportSaved", line.Report));
    }

    /// <summary>A preset from a file, or by the name it was saved with in the application.</summary>
    private static Preset ReadPreset(string value, string presetFolder)
    {
        var store = new PresetStore(presetFolder);
        var path = File.Exists(value) ? value : store.PathOf(value);
        if (!File.Exists(path))
        {
            throw new FileProblem(value, new UserMessage("cli.presetMissing", presetFolder));
        }
        return Reading(path, () => new FileInfo(path).Length > PresetSerializer.MaxFileBytes
            ? throw new ToolboxException("presetTooLarge")
            : PresetSerializer.Deserialize(File.ReadAllText(path)));
    }

    private static List<(ITableSource Source, string Name)> OpenFiles(CommandLine line, CancellationToken cancellationToken)
    {
        var tables = new List<(ITableSource Source, string Name)>();
        var paths = new List<string>();
        foreach (var path in line.Files.SelectMany(Expand))
        {
            if (!SourceFiles.IsSupported(path))
            {
                throw new FileProblem(path, new UserMessage("cli.fileUnsupported"));
            }
            if (!File.Exists(path))
            {
                throw new FileProblem(path, new UserMessage("cli.fileMissing"));
            }
            // The same file twice is read once, as in the application.
            if (paths.Any(p => PreparedExport.SamePath(p, path)))
            {
                continue;
            }
            if (paths.Count == SourceFiles.MaxFiles)
            {
                throw new ToolboxException("cli.tooManySources", SourceFiles.MaxFiles);
            }
            paths.Add(path);
            tables.Add((Reading(path, () => Open(path, line, cancellationToken)), Path.GetFileName(path)));
        }
        return tables;
    }

    private static ITableSource Open(string path, CommandLine line, CancellationToken cancellationToken)
    {
        if (SourceFiles.IsExcel(path))
        {
            return XlsxSource.Open(path, line.Sheet, line.HasHeader, cancellationToken: cancellationToken);
        }
        var settings = new CsvReadSettings
        {
            Delimiter = line.ReadDelimiter ?? CsvSniffer.Detect(path).Delimiter,
            Encoding = line.ReadEncoding,
            HasHeader = line.HasHeader,
        };
        return CsvSource.Open(path, settings, cancellationToken: cancellationToken);
    }

    /// <summary>The files of a pattern such as sales-*.csv, in the order of their names. The command prompt of Windows does not expand them.</summary>
    private static string[] Expand(string path)
    {
        var name = Path.GetFileName(path);
        if (!name.Contains('*', StringComparison.Ordinal) && !name.Contains('?', StringComparison.Ordinal))
        {
            return [path];
        }
        var folder = Path.GetDirectoryName(path);
        var files = Reading(path, () => Directory.GetFiles(string.IsNullOrEmpty(folder) ? "." : folder, name));
        if (files.Length == 0)
        {
            throw new FileProblem(path, new UserMessage("cli.fileMissing"));
        }
        Array.Sort(files, StringComparer.Ordinal);
        return files;
    }

    /// <summary>Names the file in the problems of reading it.</summary>
    private static T Reading<T>(string path, Func<T> read)
    {
        try
        {
            return read();
        }
        catch (ToolboxException e)
        {
            throw new FileProblem(path, e.UserMessage);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new FileProblem(path, new UserMessage("error.fileRead", e.Message));
        }
    }

    /// <summary>A problem with one file, shown after its name.</summary>
    private sealed class FileProblem(string file, UserMessage problem) : Exception(problem.ToString())
    {
        public string File { get; } = file;

        public UserMessage Problem { get; } = problem;
    }
}
