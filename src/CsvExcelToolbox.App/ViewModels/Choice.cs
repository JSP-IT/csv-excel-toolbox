using System.ComponentModel;
using CsvExcelToolbox.App.Localization;
using CsvExcelToolbox.Core.Export;
using CsvExcelToolbox.Core.Suite;
using CsvExcelToolbox.Core.Text;
using CsvExcelToolbox.Core.Transforms;

namespace CsvExcelToolbox.App.ViewModels;

/// <summary>A value offered in a list, with a translated label that follows the language.</summary>
public sealed class Choice<T> : INotifyPropertyChanged
{
    public Choice(T value, string key)
    {
        Value = value;
        Key = key;
        Loc.Instance.LanguageChanged += (_, _) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Label)));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public T Value { get; }

    public string Key { get; }

    public string Label => Loc.Instance[Key];

    public override string ToString() => Label;
}

/// <summary>The lists of choices the views show. They are created once and live as long as the application.</summary>
public static class Choices
{
    public static IReadOnlyList<Choice<char>> Delimiters { get; } =
    [
        new(',', "delimiter.comma"),
        new(';', "delimiter.semicolon"),
        new('\t', "delimiter.tab"),
        new('|', "delimiter.pipe"),
    ];

    public static IReadOnlyList<Choice<string>> ReadEncodings { get; } = TextEncodings.ReadEncodings.Select(e => new Choice<string>(e, "encoding." + e)).ToArray();

    public static IReadOnlyList<Choice<string>> WriteEncodings { get; } = TextEncodings.WriteEncodings.Select(e => new Choice<string>(e, "encoding." + e)).ToArray();

    public static IReadOnlyList<Choice<string>> LineEndings { get; } = [new("\r\n", "lineEnding.crlf"), new("\n", "lineEnding.lf")];

    public static IReadOnlyList<Choice<OutputFormat>> Formats { get; } = [new(OutputFormat.Csv, "format.csv"), new(OutputFormat.Xlsx, "format.xlsx")];

    public static IReadOnlyList<Choice<SplitMode>> SplitModes { get; } =
        [new(SplitMode.None, "split.none"), new(SplitMode.RowCount, "split.rowCount"), new(SplitMode.ColumnValue, "split.columnValue")];

    public static IReadOnlyList<Choice<FilterOperator>> Operators { get; } =
        Enum.GetValues<FilterOperator>().Select(o => new Choice<FilterOperator>(o, "operator." + o)).ToArray();

    public static IReadOnlyList<Choice<SortMode>> SortModes { get; } = Enum.GetValues<SortMode>().Select(m => new Choice<SortMode>(m, "sortMode." + m)).ToArray();

    public static IReadOnlyList<Choice<string>> SuiteTemplates { get; } = Core.Suite.SuiteTemplates.All.Select(t => new Choice<string>(t.Id, t.Title.Key)).ToArray();

    public static IReadOnlyList<Choice<TemplateNumbers>> TemplateNumbers { get; } =
        Enum.GetValues<TemplateNumbers>().Select(n => new Choice<TemplateNumbers>(n, "templateNumbers." + n)).ToArray();

    public static IReadOnlyList<Choice<TemplateDates>> TemplateDates { get; } =
        Enum.GetValues<TemplateDates>().Select(d => new Choice<TemplateDates>(d, "templateDates." + d)).ToArray();

    public static IReadOnlyList<Choice<string>> Themes { get; } = [new("system", "theme.system"), new("light", "theme.light"), new("dark", "theme.dark")];

    public static IReadOnlyList<Choice<string>> Languages { get; } = [new("en", "language.en"), new("fi", "language.fi")];

    /// <summary>The steps that can be added, in the order the menu shows them.</summary>
    public static IReadOnlyList<Choice<string>> StepKinds { get; } = StepViewModel.Kinds.Select(k => new Choice<string>(k, "step." + k)).ToArray();

    public static Choice<T> Find<T>(IReadOnlyList<Choice<T>> list, T value) =>
        list.FirstOrDefault(c => EqualityComparer<T>.Default.Equals(c.Value, value)) ?? list[0];
}
