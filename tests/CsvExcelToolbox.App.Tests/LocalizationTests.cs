using System.Text.RegularExpressions;
using CsvExcelToolbox.App.Localization;
using CsvExcelToolbox.App.ViewModels;
using CsvExcelToolbox.Core.Localization;
using CsvExcelToolbox.Core.Suite;

namespace CsvExcelToolbox.App.Tests;

public sealed partial class LocalizationTests
{
    internal static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "CsvExcelToolbox.slnx")))
        {
            folder = folder.Parent;
        }
        return folder?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }

    private static IEnumerable<string> SourceFiles(string project, string pattern) =>
        Directory.EnumerateFiles(Path.Combine(RepositoryRoot(), "src", project), pattern, SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    [Fact]
    public void Both_languages_have_the_same_texts() =>
        Assert.Equal(Strings.English.Keys.Order(), Strings.Finnish.Keys.Order());

    [Fact]
    public void Both_languages_use_the_same_placeholders()
    {
        foreach (var (key, english) in Strings.English)
        {
            var finnish = Strings.Finnish[key];
            Assert.True(
                Placeholders(english).SetEquals(Placeholders(finnish)),
                $"{key}: \"{english}\" and \"{finnish}\" use different placeholders.");
        }
    }

    private static HashSet<string> Placeholders(string text) => Placeholder().Matches(text).Select(m => m.Value).ToHashSet();

    [GeneratedRegex(@"\{\d+\}")]
    private static partial Regex Placeholder();

    [Fact]
    public void Every_text_the_views_use_exists()
    {
        var keys = SourceFiles("CsvExcelToolbox.App", "*.axaml")
            .SelectMany(f => XamlKey().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value))
            .ToHashSet();
        Assert.NotEmpty(keys);
        Assert.Empty(keys.Except(Strings.English.Keys));
    }

    [GeneratedRegex(@"\{l:T ([a-zA-Z.\-]+)\}")]
    private static partial Regex XamlKey();

    [Fact]
    public void Every_message_of_the_core_library_is_translated()
    {
        var keys = SourceFiles("CsvExcelToolbox.Core", "*.cs")
            .SelectMany(f => CoreKey().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value))
            .ToHashSet();
        Assert.True(keys.Count > 20);
        Assert.Empty(keys.Except(Strings.English.Keys));
    }

    [GeneratedRegex(@"(?:ToolboxException|UserMessage)\(\s*(?:new UserMessage\()?""([a-zA-Z]+)""")]
    private static partial Regex CoreKey();

    [Fact]
    public void Every_text_used_in_code_exists()
    {
        var keys = SourceFiles("CsvExcelToolbox.App", "*.cs")
            .SelectMany(f => CodeKey().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value))
            .Where(k => !k.EndsWith('.'))
            .ToHashSet();
        Assert.True(keys.Count > 20);
        Assert.Empty(keys.Except(Strings.English.Keys));
    }

    [GeneratedRegex(@"(?:L|Loc\.Instance)(?:\[|\.Format\()""([a-zA-Z.\-]+)""")]
    private static partial Regex CodeKey();

    [Fact]
    public void Every_text_of_the_command_line_tool_exists()
    {
        var keys = SourceFiles("CsvExcelToolbox.Cli", "*.cs")
            .SelectMany(f => ToolKey().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value))
            .ToHashSet();
        Assert.True(keys.Count > 10);
        Assert.Empty(keys.Except(Strings.English.Keys));
        Assert.Empty(Strings.English.Keys.Where(k => k.StartsWith("cli.", StringComparison.Ordinal)).Except(keys));
    }

    [GeneratedRegex(@"(?:texts\[|texts\.Format\(|UserMessage\(|ToolboxException\(|new\()""([a-zA-Z.]+)""")]
    private static partial Regex ToolKey();

    [Fact]
    public void Every_choice_has_a_label()
    {
        IEnumerable<string> keys =
        [
            .. Choices.Delimiters.Select(c => c.Key), .. Choices.ReadEncodings.Select(c => c.Key), .. Choices.WriteEncodings.Select(c => c.Key),
            .. Choices.LineEndings.Select(c => c.Key), .. Choices.Formats.Select(c => c.Key), .. Choices.SplitModes.Select(c => c.Key),
            .. Choices.Operators.Select(c => c.Key), .. Choices.SortModes.Select(c => c.Key), .. Choices.Themes.Select(c => c.Key),
            .. Choices.Languages.Select(c => c.Key), .. Choices.StepKinds.Select(c => c.Key),
            .. Choices.SuiteTemplates.Select(c => c.Key), .. Choices.TemplateNumbers.Select(c => c.Key), .. Choices.TemplateDates.Select(c => c.Key),
            .. SuiteTemplates.All.Select(t => t.Note.Key),
            .. StepViewModel.Kinds.Select(k => "step." + k), "summary.removeEmptyRows", "summary.removeEmptyColumns",
        ];
        Assert.Empty(keys.Except(Strings.English.Keys));
    }

    [Fact]
    public void Numbers_in_messages_use_the_language_format()
    {
        Loc.Instance.SetLanguage("fi");
        Assert.Equal("12 345 riviä · 3 saraketta", Loc.Instance.Format("source.info", 12345L, 3));
        Loc.Instance.SetLanguage("en");
        Assert.Equal("12,345 rows · 3 columns", Loc.Instance.Format("source.info", 12345L, 3));
    }

    [Fact]
    public void Unknown_languages_fall_back_to_english()
    {
        Loc.Instance.SetLanguage("sv");
        Assert.Equal("en", Loc.Instance.Language);
        Assert.Equal("missing.key", Loc.Instance["missing.key"]);
    }

    [Fact]
    public void The_documents_have_every_template_and_column()
    {
        var text = File.ReadAllText(Path.Combine(RepositoryRoot(), "docs", "suite-templates.md"));
        Assert.All(Core.Suite.SuiteTemplates.All, t => Assert.Contains($"| `{t.Id}` |", text, StringComparison.Ordinal));
        Assert.All(Core.Suite.SuiteTemplates.All.SelectMany(t => t.Fields).SelectMany(f => new[] { f.English, f.Finnish }), h => Assert.Contains(h, text, StringComparison.Ordinal));
    }
}
