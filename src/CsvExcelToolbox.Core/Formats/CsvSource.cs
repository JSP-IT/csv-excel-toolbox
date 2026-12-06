using System.Globalization;
using CsvExcelToolbox.Core.Data;
using CsvExcelToolbox.Core.Text;
using CsvHelper;

namespace CsvExcelToolbox.Core.Formats;

/// <summary>
/// A CSV file. Opening reads the whole file once to count the rows, find the widest row and check the quoting; the
/// rows are then read again from the file whenever they are needed.
/// </summary>
public sealed class CsvSource : ITableSource
{
    /// <summary>
    /// The longest row accepted, in bytes, so that a broken file (such as one with an unclosed quote near the start)
    /// cannot fill the memory with one row.
    /// </summary>
    public const int MaxRowBytes = 16 * 1024 * 1024;

    /// <summary>The most columns accepted (the same as Excel).</summary>
    public const int MaxColumns = 16_384;

    private const int PreviewRows = 1000;
    private const int MaxReportedLines = 5;

    private readonly string _path;
    private readonly CsvReadSettings _settings;
    private readonly string _encoding;

    private CsvSource(string path, CsvReadSettings settings, string encoding)
    {
        _path = path;
        _settings = settings;
        _encoding = encoding;
    }

    public IReadOnlyList<string> Columns { get; private set; } = [];

    public long RowCount { get; private set; }

    public IReadOnlyList<string[]> Preview { get; private set; } = [];

    public IReadOnlyList<UserMessage> Warnings { get; private set; } = [];

    public IReadOnlyList<string> Files => [_path];

    /// <summary>The encoding used, after automatic detection.</summary>
    public string Encoding => _encoding;

    public static CsvSource Open(string path, CsvReadSettings settings, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        var encoding = settings.Encoding;
        if (encoding == TextEncodings.Auto)
        {
            encoding = CsvSniffer.Detect(path).Encoding;
        }
        var source = new CsvSource(path, settings, encoding);
        source.Scan(progress, cancellationToken);
        return source;
    }

    private void Scan(IProgress<double>? progress, CancellationToken cancellationToken)
    {
        var badLines = new List<long>();
        var badCount = 0;
        string[]? header = null;
        var width = 0;
        long rows = 0;
        var preview = new List<string[]>();
        using (var stream = File.OpenRead(_path))
        {
            var length = Math.Max(1, stream.Length);
            foreach (var (record, _) in Parse(stream, (line) =>
            {
                badCount++;
                if (badLines.Count < MaxReportedLines)
                {
                    badLines.Add(line);
                }
            }))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (record.Length > MaxColumns)
                {
                    throw new ToolboxException("tooManyColumns", MaxColumns);
                }
                width = Math.Max(width, record.Length);
                if (header is null && _settings.HasHeader)
                {
                    header = record;
                    continue;
                }
                rows++;
                if (preview.Count < PreviewRows)
                {
                    preview.Add(record);
                }
                if ((rows & 0x3FFF) == 0)
                {
                    progress?.Report((double)stream.Position / length);
                }
            }
        }

        Columns = header is null ? ColumnNames.Generate(width) : ColumnNames.MakeUnique(header, width);
        RowCount = rows;
        Preview = preview.Select(r => Rows.Fit(r, width)).ToArray();
        var warnings = new List<UserMessage>();
        if (badCount > 0)
        {
            warnings.Add(new UserMessage("csvBadQuotes", badCount, string.Join(", ", badLines.Select(l => l.ToString(CultureInfo.InvariantCulture)))));
        }
        Warnings = warnings;
        progress?.Report(1);
    }

    public IEnumerable<string[]> ReadRows(CancellationToken cancellationToken)
    {
        var width = Columns.Count;
        using var stream = File.OpenRead(_path);
        var first = true;
        foreach (var (record, _) in Parse(stream, null))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (first && _settings.HasHeader)
            {
                first = false;
                continue;
            }
            first = false;
            yield return Rows.Fit(record, width);
        }
    }

    private IEnumerable<(string[] Record, long Line)> Parse(Stream stream, Action<long>? onBadData)
    {
        using var text = new StreamReader(stream, TextEncodings.ForReading(_encoding), detectEncodingFromByteOrderMarks: true, bufferSize: 64 * 1024);
        var options = new CsvReaderOptions
        {
            Separator = _settings.Delimiter,
            HasHeader = false,
            Mode = CsvMode.Rfc4180,
            SkipEmptyLines = false,
            TrackLineNumbers = true,
            MaxRecordSize = MaxRowBytes,
            MalformedData = CsvMalformedDataHandling.Recover,
            FieldCountMismatch = CsvFieldCountHandling.Allow,
            OnMalformedRecord = onBadData is null ? null : record => onBadData(record.LineNumber),
        };
        using var reader = CsvReader.Create(text, options, leaveOpen: true);
        while (true)
        {
            bool more;
            try
            {
                more = reader.Read();
            }
            catch (CsvFormatException e)
            {
                throw new ToolboxException(new UserMessage("csvRowTooLong", MaxRowBytes / (1024 * 1024), e.LineNumber), e);
            }
            if (!more)
            {
                yield break;
            }
            var fields = new string[reader.FieldCount];
            for (var i = 0; i < fields.Length; i++)
            {
                fields[i] = reader.GetString(i);
            }
            yield return (fields, reader.LineNumber);
        }
    }
}
