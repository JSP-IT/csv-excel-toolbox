using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CsvExcelToolbox.App.Localization;
using CsvExcelToolbox.Core;
using CsvExcelToolbox.Core.Data;
using CsvExcelToolbox.Core.Formats;

namespace CsvExcelToolbox.App.ViewModels;

/// <summary>An opened file and how it is read: the delimiter, encoding and header of a CSV file, or the sheet of a workbook.</summary>
public sealed partial class SourceFileViewModel : ObservableObject
{
    private static readonly HashSet<string> Settings = [nameof(Delimiter), nameof(Encoding), nameof(HasHeader), nameof(Sheet)];

    private bool _suspend;

    public SourceFileViewModel(string path)
    {
        Path = System.IO.Path.GetFullPath(path);
        IsExcel = IsExcelFile(path);
        Loc.Instance.LanguageChanged += (_, _) => UpdateInfo();
    }

    /// <summary>Raised when a setting changes, so the file must be read again.</summary>
    public event EventHandler? SettingsChanged;

    public string Path { get; }

    public string FileName => System.IO.Path.GetFileName(Path);

    public bool IsExcel { get; }

    public bool IsCsv => !IsExcel;

    [ObservableProperty]
    public partial Choice<char> Delimiter { get; set; } = Choices.Delimiters[0];

    [ObservableProperty]
    public partial Choice<string> Encoding { get; set; } = Choices.ReadEncodings[0];

    [ObservableProperty]
    public partial bool HasHeader { get; set; } = true;

    [ObservableProperty]
    public partial IReadOnlyList<string> Sheets { get; set; } = [];

    [ObservableProperty]
    public partial string? Sheet { get; set; }

    /// <summary>The file as read with the current settings; null while reading or after an error.</summary>
    public ITableSource? Table { get; private set; }

    [ObservableProperty]
    public partial string Info { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; set; }

    public bool HasError => Error is not null;

    /// <summary>The detected encoding when reading with "auto".</summary>
    private string? _detectedEncoding;

    public static bool IsExcelFile(string path) =>
        System.IO.Path.GetExtension(path).ToLowerInvariant() is ".xlsx" or ".xlsm";

    public static bool IsSupported(string path) =>
        IsExcelFile(path) || System.IO.Path.GetExtension(path).ToLowerInvariant() is ".csv" or ".tsv" or ".txt";

    /// <summary>Reads the file with the current settings. The first time, the delimiter of a CSV file is detected.</summary>
    public async Task LoadAsync(bool detect, CancellationToken cancellationToken)
    {
        Table = null;
        Error = null;
        Info = Loc.Instance["source.reading"];
        try
        {
            if (IsExcel)
            {
                var sheet = Sheet;
                var hasHeader = HasHeader;
                var (table, sheets) = await Task.Run(() =>
                {
                    var names = XlsxSource.SheetNames(Path);
                    return (XlsxSource.Open(Path, sheet is not null && names.Contains(sheet) ? sheet : null, hasHeader, cancellationToken: cancellationToken), names);
                }, cancellationToken);
                _suspend = true;
                Sheets = sheets;
                Sheet = table.Sheet;
                _suspend = false;
                Table = table;
            }
            else
            {
                if (detect)
                {
                    var detected = await Task.Run(() => CsvSniffer.Detect(Path), cancellationToken);
                    _suspend = true;
                    Delimiter = Choices.Find(Choices.Delimiters, detected.Delimiter);
                    _suspend = false;
                }
                var settings = new CsvReadSettings { Delimiter = Delimiter.Value, Encoding = Encoding.Value, HasHeader = HasHeader };
                var table = await Task.Run(() => CsvSource.Open(Path, settings, cancellationToken: cancellationToken), cancellationToken);
                _detectedEncoding = table.Encoding;
                Table = table;
            }
            UpdateInfo();
        }
        catch (ToolboxException e)
        {
            Error = Loc.Instance.Format(e.UserMessage);
            Info = string.Empty;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Error = Loc.Instance.Format("error.fileRead", e.Message);
            Info = string.Empty;
        }
    }

    private void UpdateInfo()
    {
        if (Table is null)
        {
            return;
        }
        var info = Loc.Instance.Format("source.info", Table.RowCount, Table.Columns.Count);
        if (!IsExcel && _detectedEncoding is not null)
        {
            info += " · " + Loc.Instance["encoding." + _detectedEncoding];
        }
        Info = info;
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (!_suspend && e.PropertyName is not null && Settings.Contains(e.PropertyName))
        {
            SettingsChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
