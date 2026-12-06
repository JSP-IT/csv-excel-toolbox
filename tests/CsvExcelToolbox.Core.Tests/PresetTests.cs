using CsvExcelToolbox.Core.Formats;
using CsvExcelToolbox.Core.Presets;
using CsvExcelToolbox.Core.Transforms;

namespace CsvExcelToolbox.Core.Tests;

public sealed class PresetTests
{
    private static Preset Sample() => new()
    {
        Name = "Monthly report",
        Description = "Cleans the export from the web shop.",
        Steps =
        [
            new TrimStep { CollapseSpaces = true },
            new FindReplaceStep { Find = "(\\d+),(\\d+)", Replace = "$1.$2", UseRegex = true, Columns = ["Price"] },
            new RemoveEmptyRowsStep(),
            new RemoveEmptyColumnsStep { Enabled = false },
            new RemoveDuplicatesStep { Columns = ["Email"], IgnoreCase = true },
            new ColumnsStep { Items = [new ColumnItem { Source = "Email", Name = "E-mail" }, new ColumnItem { Source = "Notes", Include = false }], KeepOtherColumns = false },
            new FilterStep { Column = "Price", Operator = FilterOperator.GreaterThan, Value = "0" },
            new SortStep { Keys = [new SortKey { Column = "Price", Descending = true, Mode = SortMode.Number }] },
        ],
    };

    [Fact]
    public void Presets_survive_a_round_trip()
    {
        var preset = Sample();
        var json = PresetSerializer.Serialize(preset);
        var read = PresetSerializer.Deserialize(json);

        Assert.Equal(preset.Name, read.Name);
        Assert.Equal(preset.Description, read.Description);
        Assert.Equal(preset.Steps.Count, read.Steps.Count);
        for (var i = 0; i < preset.Steps.Count; i++)
        {
            Assert.Equal(preset.Steps[i].GetType(), read.Steps[i].GetType());
            Assert.Equal(PresetSerializer.Serialize(new Preset { Name = "x", Steps = [preset.Steps[i]] }), PresetSerializer.Serialize(new Preset { Name = "x", Steps = [read.Steps[i]] }));
        }
        Assert.Contains("\"type\": \"findReplace\"", json, StringComparison.Ordinal);
        Assert.Contains("\"operator\": \"greaterThan\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void The_type_may_come_after_the_other_properties()
    {
        var preset = PresetSerializer.Deserialize("""{"name":"x","steps":[{"columns":[],"type":"trim"}]}""");
        Assert.IsType<TrimStep>(Assert.Single(preset.Steps));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("""{"name":"x","steps":[{"type":"runMacro"}]}""")]
    [InlineData("""{"name":"x","steps":[{"type":"filter","column":"A","operator":99}]}""")]
    [InlineData("""{"name":"x","steps":[{"type":"filter","column":"A","operator":"explode"}]}""")]
    [InlineData("""{"name":"x","steps":[{"type":"findReplace","find":"(","useRegex":true}]}""")]
    [InlineData("""{"name":"x","steps":[{"type":"findReplace","find":""}]}""")]
    [InlineData("""{"name":"x","steps":[{"type":"sort","keys":[]}]}""")]
    [InlineData("""{"name":"","steps":[]}""")]
    [InlineData("""{"name":"x","steps":[null]}""")]
    [InlineData("""{"name":"x\u0000y","steps":[]}""")]
    [InlineData("""{"name":"x","steps":[{"type":"columns","items":[{"source":""}]}]}""")]
    public void Invalid_presets_are_refused(string json) =>
        Assert.Equal("presetInvalid", Assert.Throws<ToolboxException>(() => PresetSerializer.Deserialize(json)).UserMessage.Key);

    [Fact]
    public void Presets_from_a_newer_version_are_refused() =>
        Assert.Equal("presetNewerVersion", Assert.Throws<ToolboxException>(() => PresetSerializer.Deserialize("""{"version":2,"name":"x","steps":[]}""")).UserMessage.Key);

    [Fact]
    public void Oversized_presets_are_refused()
    {
        var huge = "{\"name\":\"x\",\"description\":\"" + new string('a', PresetSerializer.MaxFileBytes) + "\",\"steps\":[]}";
        Assert.Equal("presetTooLarge", Assert.Throws<ToolboxException>(() => PresetSerializer.Deserialize(huge)).UserMessage.Key);
        var steps = string.Join(',', Enumerable.Repeat("{\"type\":\"removeEmptyRows\"}", PresetSerializer.MaxSteps + 1));
        Assert.Equal("presetInvalid", Assert.Throws<ToolboxException>(() => PresetSerializer.Deserialize("{\"name\":\"x\",\"steps\":[" + steps + "]}")).UserMessage.Key);
        var longName = new Preset { Name = new string('n', PresetSerializer.MaxNameLength + 1) };
        Assert.Throws<ToolboxException>(() => PresetSerializer.Validate(longName));
    }

    [Fact]
    public void Deeply_nested_json_is_refused()
    {
        var json = "{\"name\":\"x\",\"steps\":[],\"extra\":" + new string('[', 100) + new string(']', 100) + "}";
        Assert.Equal("presetInvalid", Assert.Throws<ToolboxException>(() => PresetSerializer.Deserialize(json)).UserMessage.Key);
    }

    [Fact]
    public void The_store_saves_lists_and_deletes_presets()
    {
        using var folder = new TempFolder();
        var store = new PresetStore(Path.Combine(folder.Path, "presets"));
        Assert.Empty(store.List());

        store.Save(Sample());
        store.Save(new Preset { Name = "a/b: c?" });
        File.WriteAllText(Path.Combine(store.Folder, "broken.json"), "{");

        Assert.Equal(["a/b: c?", "Monthly report"], store.List().Select(p => p.Name));
        Assert.True(store.Exists("Monthly report"));
        Assert.Equal("a_b_ c_.json", Path.GetFileName(store.PathOf("a/b: c?")));
        Assert.DoesNotContain(Directory.GetFiles(store.Folder), f => f.EndsWith(".tmp", StringComparison.Ordinal));

        store.Delete("Monthly report");
        Assert.False(store.Exists("Monthly report"));
    }

    [Fact]
    public void Saving_an_invalid_preset_writes_nothing()
    {
        using var folder = new TempFolder();
        var store = new PresetStore(folder.Path);
        Assert.Throws<ToolboxException>(() => store.Save(new Preset { Name = "x", Steps = [new FindReplaceStep { Find = "" }] }));
        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    [Theory]
    [InlineData("Sales 2026", "Sales 2026")]
    [InlineData("  a<b>c  ", "a_b_c")]
    [InlineData("CON", "_CON")]
    [InlineData("nul", "_nul")]
    [InlineData("...", "fallback")]
    [InlineData("", "fallback")]
    [InlineData("tab\there", "tab_here")]
    public void File_names_are_made_safe(string text, string expected) =>
        Assert.Equal(expected, FileNames.Safe(text, "fallback"));

    [Fact]
    public void Long_file_names_are_shortened() =>
        Assert.Equal(60, FileNames.Safe(new string('x', 200), "f").Length);

    [Fact]
    public void The_sample_preset_cleans_the_sample_customer_list()
    {
        var samples = SamplesFolder();
        var preset = PresetSerializer.Deserialize(File.ReadAllText(Path.Combine(samples, "presets", "clean-customers.json")));
        var source = CsvSource.Open(Path.Combine(samples, "customers.csv"), new CsvReadSettings { Delimiter = ';' }, cancellationToken: TestContext.Current.CancellationToken);

        var pipeline = Pipeline.Build(source, preset.Steps, TestData.Context("fi-FI"));
        Assert.False(pipeline.HasErrors);
        var rows = pipeline.ReadRows().ToArray();

        Assert.Equal(11, rows.Length);
        Assert.Equal(["1006", "1001", "1011"], rows.Take(3).Select(r => r[0]));
        Assert.Equal("Anna Virtanen", rows[1][1]);
        Assert.DoesNotContain(rows, r => r[0] is "1003" or "");
    }

    private static string SamplesFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "samples")))
        {
            folder = folder.Parent;
        }
        return Path.Combine(folder?.FullName ?? throw new DirectoryNotFoundException("samples"), "samples");
    }
}
