using CsvExcelToolbox.Core.Transforms;

namespace CsvExcelToolbox.Core.Tests;

public sealed class TransformTests
{
    private static readonly string[] People = ["Name", "City", "Amount"];

    private static string[][] Table() =>
    [
        ["  Anna  Virtanen ", "Oulu", "10"],
        ["Pekka", "Helsinki", "2,5"],
        ["anna  virtanen", "oulu", "10"],
        ["", "", ""],
        ["Mari", "Turku", "-4"],
    ];

    [Fact]
    public void Trim_removes_surrounding_whitespace_and_can_collapse_inner_spaces()
    {
        var source = TestData.Table(People, Table());
        Assert.Equal("Anna  Virtanen", TestData.Run(source, new TrimStep())[0][0]);
        Assert.Equal("Anna Virtanen", TestData.Run(source, new TrimStep { CollapseSpaces = true })[0][0]);
        Assert.Equal("  Anna  Virtanen ", TestData.Run(source, new TrimStep { Columns = ["City"] })[0][0]);
    }

    [Fact]
    public void Find_and_replace_is_literal_by_default()
    {
        var source = TestData.Table(["A"], ["a.b.c"], ["A.B"]);
        Assert.Equal(["a$b$c", "A$B"], TestData.Column(TestData.Run(source, new FindReplaceStep { Find = ".", Replace = "$" }), 0));
        Assert.Equal(["xb.c", "A.B"], TestData.Column(TestData.Run(source, new FindReplaceStep { Find = "a.", Replace = "x", MatchCase = true }), 0));
    }

    [Fact]
    public void Find_and_replace_can_match_whole_cells_and_use_regular_expressions()
    {
        var source = TestData.Table(["Phone"], ["040 123 4567"], ["040"], ["+358 40"]);
        Assert.Equal(["040 123 4567", "-", "+358 40"], TestData.Column(TestData.Run(source, new FindReplaceStep { Find = "040", Replace = "-", WholeCell = true }), 0));
        Assert.Equal(["+358 40 123 4567", "040", "+358 40"], TestData.Column(TestData.Run(source, new FindReplaceStep { Find = @"^0(\d{2}) ", Replace = "+358 $1 ", UseRegex = true }), 0));
    }

    [Fact]
    public void Invalid_regular_expressions_are_reported_on_the_step()
    {
        var pipeline = Pipeline.Build(TestData.Table(["A"], ["x"]), [new FindReplaceStep { Find = "(", UseRegex = true }], TestData.Context());
        Assert.True(pipeline.HasErrors);
        Assert.Equal("regexInvalid", pipeline.Outcomes[0].Error!.Key);
        Assert.Equal([["x"]], pipeline.ReadRows().ToArray());
    }

    [Fact]
    public void Catastrophic_regular_expressions_time_out_instead_of_hanging()
    {
        var source = TestData.Table(["A"], [new string('a', 80) + "b"]);
        var pipeline = Pipeline.Build(source, [new FindReplaceStep { Find = "^(a|aa)+$", UseRegex = true, Replace = "x" }], TestData.Context());
        Assert.Equal("regexTimeout", Assert.Throws<ToolboxException>(() => pipeline.ReadRows().ToArray()).UserMessage.Key);
    }

    [Fact]
    public void Empty_rows_and_columns_are_removed()
    {
        var source = TestData.Table(["A", "B", "C"], ["1", " ", ""], ["", "", ""], ["2", "", ""]);
        Assert.Equal([["1", " ", ""], ["2", "", ""]], TestData.Run(source, new RemoveEmptyRowsStep()));
        var pipeline = Pipeline.Build(source, [new RemoveEmptyColumnsStep()], TestData.Context());
        Assert.Equal(["A"], pipeline.Columns);
        Assert.Equal([["1"], [""], ["2"]], pipeline.ReadRows().ToArray());
    }

    [Fact]
    public void Duplicates_keep_the_first_row()
    {
        var source = TestData.Table(People, Table());
        Assert.Equal(5, TestData.Run(source, new RemoveDuplicatesStep()).Length);
        var rows = TestData.Run(source, new TrimStep(), new RemoveDuplicatesStep { IgnoreCase = true });
        Assert.Equal(["Anna  Virtanen", "Pekka", "", "Mari"], TestData.Column(rows, 0));
        Assert.Equal(["Anna  Virtanen", "Pekka", "", "Mari"], TestData.Column(TestData.Run(source, new RemoveDuplicatesStep { IgnoreCase = true, IgnoreSurroundingSpaces = true }), 0).Select(v => v.Trim()).ToArray());
    }

    [Fact]
    public void Duplicates_can_be_compared_on_some_columns()
    {
        var source = TestData.Table(People, Table());
        var rows = TestData.Run(source, new RemoveDuplicatesStep { Columns = ["Amount"] });
        Assert.Equal(["10", "2,5", "", "-4"], TestData.Column(rows, 2));
    }

    [Fact]
    public void Duplicates_do_not_confuse_cell_boundaries()
    {
        var source = TestData.Table(["A", "B"], ["ab", "c"], ["a", "bc"]);
        Assert.Equal(2, TestData.Run(source, new RemoveDuplicatesStep()).Length);
    }

    [Fact]
    public void Columns_are_renamed_reordered_and_removed()
    {
        var source = TestData.Table(People, Table());
        var step = new ColumnsStep
        {
            Items =
            [
                new ColumnItem { Source = "Amount", Name = "Euros" },
                new ColumnItem { Source = "Name" },
                new ColumnItem { Source = "City", Include = false },
            ],
        };
        var pipeline = Pipeline.Build(source, [step], TestData.Context());
        Assert.Equal(["Euros", "Name"], pipeline.Columns);
        Assert.Equal(["10", "  Anna  Virtanen "], pipeline.ReadRows().First());
    }

    [Fact]
    public void Columns_not_in_the_list_are_kept_at_the_end_and_missing_ones_are_warnings()
    {
        var step = new ColumnsStep { Items = [new ColumnItem { Source = "City" }, new ColumnItem { Source = "Phone" }] };
        var pipeline = Pipeline.Build(TestData.Table(People, Table()), [step], TestData.Context());
        Assert.False(pipeline.HasErrors);
        Assert.Equal(["City", "Name", "Amount"], pipeline.Columns);
        Assert.Equal("columnSkipped", Assert.Single(pipeline.Outcomes[0].Warnings).Key);

        var only = Pipeline.Build(TestData.Table(People, Table()), [step with { KeepOtherColumns = false }], TestData.Context());
        Assert.Equal(["City"], only.Columns);
    }

    [Fact]
    public void Renaming_two_columns_to_the_same_name_is_an_error()
    {
        var step = new ColumnsStep { Items = [new ColumnItem { Source = "City", Name = "Name" }] };
        var pipeline = Pipeline.Build(TestData.Table(People, Table()), [step], TestData.Context());
        Assert.Equal("columnNameTwice", pipeline.Outcomes[0].Error!.Key);
    }

    [Theory]
    [InlineData(FilterOperator.Equals, "oulu", new[] { "  Anna  Virtanen ", "anna  virtanen" })]
    [InlineData(FilterOperator.NotEquals, "oulu", new[] { "Pekka", "", "Mari" })]
    [InlineData(FilterOperator.Contains, "u", new[] { "  Anna  Virtanen ", "anna  virtanen", "Mari" })]
    [InlineData(FilterOperator.DoesNotContain, "u", new[] { "Pekka", "" })]
    [InlineData(FilterOperator.StartsWith, "hel", new[] { "Pekka" })]
    [InlineData(FilterOperator.EndsWith, "KU", new[] { "Mari" })]
    [InlineData(FilterOperator.IsEmpty, "", new[] { "" })]
    [InlineData(FilterOperator.IsNotEmpty, "", new[] { "  Anna  Virtanen ", "Pekka", "anna  virtanen", "Mari" })]
    [InlineData(FilterOperator.MatchesRegex, "^(oulu|turku)$", new[] { "  Anna  Virtanen ", "anna  virtanen", "Mari" })]
    public void Filters_compare_text(FilterOperator op, string value, string[] expected)
    {
        var rows = TestData.Run(TestData.Table(People, Table()), new FilterStep { Column = "City", Operator = op, Value = value });
        Assert.Equal(expected, TestData.Column(rows, 0));
    }

    [Fact]
    public void Filters_can_match_case()
    {
        var rows = TestData.Run(TestData.Table(People, Table()), new FilterStep { Column = "City", Operator = FilterOperator.Equals, Value = "oulu", MatchCase = true });
        Assert.Equal(["anna  virtanen"], TestData.Column(rows, 0));
    }

    [Theory]
    [InlineData(FilterOperator.GreaterThan, "2", new[] { "10", "2,5", "10" })]
    [InlineData(FilterOperator.GreaterOrEqual, "2.5", new[] { "10", "2,5", "10" })]
    [InlineData(FilterOperator.LessThan, "0", new[] { "-4" })]
    [InlineData(FilterOperator.LessOrEqual, "2,5", new[] { "2,5", "-4" })]
    public void Greater_and_less_compare_numbers_as_numbers(FilterOperator op, string value, string[] expected)
    {
        var pipeline = Pipeline.Build(TestData.Table(People, Table()), [new FilterStep { Column = "Amount", Operator = op, Value = value }], TestData.Context("fi-FI"));
        Assert.Equal(expected, TestData.Column(pipeline.ReadRows().ToArray(), 2));
    }

    [Fact]
    public void Filtering_dates_compares_them_as_dates()
    {
        var source = TestData.Table(["Due"], ["2026-03-01"], ["15.1.2026"], ["2025-12-31"], ["not a date"]);
        var pipeline = Pipeline.Build(source, [new FilterStep { Column = "Due", Operator = FilterOperator.GreaterOrEqual, Value = "1.1.2026" }], TestData.Context("fi-FI"));
        Assert.Equal(["2026-03-01", "15.1.2026", "not a date"], TestData.Column(pipeline.ReadRows().ToArray(), 0));
    }

    [Fact]
    public void A_missing_column_is_an_error_on_the_step()
    {
        var pipeline = Pipeline.Build(TestData.Table(People, Table()), [new FilterStep { Column = "Phone", Value = "1" }], TestData.Context());
        var error = pipeline.Outcomes[0].Error!;
        Assert.Equal("columnMissing", error.Key);
        Assert.Equal("Phone", error.Args[0]);
    }

    [Fact]
    public void Sorting_understands_numbers_and_keeps_empty_cells_last()
    {
        var source = TestData.Table(["N"], ["10"], [""], ["9"], ["1 000,5"], ["-2"], ["abc"]);
        var context = TestData.Context("fi-FI");
        var up = Pipeline.Build(source, [new SortStep { Keys = [new SortKey { Column = "N" }] }], context).ReadRows().ToArray();
        Assert.Equal(["-2", "9", "10", "1 000,5", "abc", ""], TestData.Column(up, 0));
        var down = Pipeline.Build(source, [new SortStep { Keys = [new SortKey { Column = "N", Descending = true }] }], context).ReadRows().ToArray();
        Assert.Equal(["abc", "1 000,5", "10", "9", "-2", ""], TestData.Column(down, 0));
        var text = Pipeline.Build(source, [new SortStep { Keys = [new SortKey { Column = "N", Mode = SortMode.Text }] }], context).ReadRows().ToArray();
        Assert.Equal(["-2", "1 000,5", "10", "9", "abc", ""], TestData.Column(text, 0));
    }

    [Fact]
    public void Sorting_by_several_keys_is_stable()
    {
        var source = TestData.Table(["City", "Name"], ["Oulu", "b"], ["Turku", "a"], ["Oulu", "a"], ["oulu", "c"], ["Turku", "a2"]);
        var rows = TestData.Run(source, new SortStep { Keys = [new SortKey { Column = "City" }] });
        Assert.Equal(["b", "a", "c", "a", "a2"], TestData.Column(rows, 1));
        rows = TestData.Run(source, new SortStep { Keys = [new SortKey { Column = "City" }, new SortKey { Column = "Name", Descending = true }] });
        Assert.Equal(["b", "a", "c", "a2", "a"], TestData.Column(rows, 1));
    }

    [Fact]
    public void Sorting_dates_uses_their_order_in_time()
    {
        var source = TestData.Table(["D"], ["3.2.2026"], ["2026-01-15"], ["1.12.2025"]);
        var rows = Pipeline.Build(source, [new SortStep { Keys = [new SortKey { Column = "D", Mode = SortMode.Date }] }], TestData.Context("fi-FI")).ReadRows().ToArray();
        Assert.Equal(["1.12.2025", "2026-01-15", "3.2.2026"], TestData.Column(rows, 0));
    }

    [Fact]
    public void Finnish_letters_sort_after_z()
    {
        var source = TestData.Table(["W"], ["Öljy"], ["Zeta"], ["Ähky"], ["Aamu"], ["Åbo"]);
        var rows = Pipeline.Build(source, [new SortStep { Keys = [new SortKey { Column = "W" }] }], TestData.Context("fi-FI")).ReadRows().ToArray();
        Assert.Equal(["Aamu", "Zeta", "Åbo", "Ähky", "Öljy"], TestData.Column(rows, 0));
    }

    [Fact]
    public void Large_tables_are_sorted_on_disk_in_parts_and_stay_stable()
    {
        using var folder = new TempFolder();
        var count = 25_000;
        var rows = Enumerable.Range(0, count).Select(i => new[] { ((i * 7919) % 1000).ToString(System.Globalization.CultureInfo.InvariantCulture), i.ToString(System.Globalization.CultureInfo.InvariantCulture) }).ToArray();
        var context = TestData.Context() with { TempFolder = folder.Path, SortChunkRows = 1000 };
        var pipeline = Pipeline.Build(TestData.Table(["Key", "Order"], rows), [new SortStep { Keys = [new SortKey { Column = "Key", Mode = SortMode.Number }] }], context);

        var sorted = new List<string[]>();
        foreach (var row in pipeline.ReadRows())
        {
            sorted.Add(row);
            if (sorted.Count == 1)
            {
                // The parts are on disk while the merge runs.
                Assert.Equal(count / 1000, Directory.GetFiles(folder.Path).Length);
            }
        }
        Assert.Equal(count, sorted.Count);
        for (var i = 1; i < sorted.Count; i++)
        {
            var a = int.Parse(sorted[i - 1][0], System.Globalization.CultureInfo.InvariantCulture);
            var b = int.Parse(sorted[i][0], System.Globalization.CultureInfo.InvariantCulture);
            Assert.True(a < b || (a == b && int.Parse(sorted[i - 1][1], System.Globalization.CultureInfo.InvariantCulture) < int.Parse(sorted[i][1], System.Globalization.CultureInfo.InvariantCulture)), $"Row {i} is out of order.");
        }
        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    [Fact]
    public void Disabled_steps_are_skipped_and_steps_run_in_order()
    {
        var source = TestData.Table(People, Table());
        var pipeline = Pipeline.Build(source,
            [
                new RemoveEmptyRowsStep { Enabled = false },
                new TrimStep { CollapseSpaces = true },
                new FilterStep { Column = "Name", Operator = FilterOperator.StartsWith, Value = "anna" },
                new ColumnsStep { Items = [new ColumnItem { Source = "Name", Name = "Who" }], KeepOtherColumns = false },
            ],
            TestData.Context());
        Assert.Equal([1, 2, 3], pipeline.Outcomes.Select(o => o.Index));
        Assert.Equal(["Who"], pipeline.Columns);
        Assert.Equal([["Anna Virtanen"], ["anna virtanen"]], pipeline.ReadRows().ToArray());
        var preview = pipeline.Preview(1, TestContext.Current.CancellationToken);
        Assert.Single(preview.Rows);
        Assert.Equal(2, preview.TotalRows);
    }

    [Fact]
    public void A_failing_step_is_skipped_so_the_rest_still_show()
    {
        var pipeline = Pipeline.Build(TestData.Table(People, Table()),
            [new SortStep { Keys = [new SortKey { Column = "Phone" }] }, new RemoveEmptyRowsStep()],
            TestData.Context());
        Assert.True(pipeline.HasErrors);
        Assert.Null(pipeline.Outcomes[1].Error);
        Assert.Equal(4, pipeline.ReadRows().Count());
    }

    [Fact]
    public void The_source_is_read_again_for_each_pass_instead_of_being_kept_in_memory()
    {
        var reads = 0;
        var source = new CountingSource(() => reads++);
        var pipeline = Pipeline.Build(source, [new RemoveEmptyColumnsStep(), new TrimStep()], TestData.Context());
        Assert.Equal(1, reads);
        _ = pipeline.ReadRows().ToArray();
        Assert.Equal(2, reads);
    }

    private sealed class CountingSource(Action onRead) : Data.ITableSource
    {
        public IReadOnlyList<string> Columns => ["A"];

        public long RowCount => 2;

        public IReadOnlyList<string[]> Preview => [];

        public IReadOnlyList<UserMessage> Warnings => [];

        public IReadOnlyList<string> Files => [];

        public IEnumerable<string[]> ReadRows(CancellationToken cancellationToken)
        {
            onRead();
            yield return ["x"];
            yield return ["y"];
        }
    }
}
