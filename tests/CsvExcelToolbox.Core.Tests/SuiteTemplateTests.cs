using System.Globalization;
using CsvExcelToolbox.Core.Data;
using CsvExcelToolbox.Core.Export;
using CsvExcelToolbox.Core.Formats;
using CsvExcelToolbox.Core.Localization;
using CsvExcelToolbox.Core.Presets;
using CsvExcelToolbox.Core.Suite;
using CsvExcelToolbox.Core.Transforms;

namespace CsvExcelToolbox.Core.Tests;

/// <summary>The files for other Business Suite apps. That the apps accept them is told in docs/suite-templates.md.</summary>
public sealed class SuiteTemplateTests
{
    private const string Journeys = "mileage-tracker-journeys";
    private const string Products = "stock-counter-products";
    private const string Prices = "price-list-builder-rows";
    private const string Actuals = "cashflow-planner-actual-payments";
    private const string Planned = "cashflow-planner-planned-payments";
    private const string Expenses = "expense-calculator-expenses";
    private const string Equipment = "equipment-checkout-equipment";
    private const string Borrowers = "equipment-checkout-borrowers";

    private static readonly Texts English = new("en");

    private static Pipeline Build(ITableSource source, params Step[] steps) =>
        Pipeline.Build(source, steps, TestData.Context() with { Today = new DateOnly(2026, 12, 31) });

    private static SuiteTemplateStep Step(string template, string language = "en") => new() { Template = template, Language = language };

    /// <summary>The mistakes of a table with one row, as "Column: what is wrong".</summary>
    private static string[] Mistakes(SuiteTemplateStep step, string columns, string row)
    {
        var report = Build(TestData.Table(columns.Split(';'), row.Split(';')), step).Report;
        Assert.NotNull(report);
        Assert.All(report.Problems, p => Assert.Equal(2, p.Row));
        return report.Problems.Select(p => p.Column + ": " + English.Format(p.Problem)).ToArray();
    }

    private static string[] Mistakes(string template, string columns, string row) => Mistakes(Step(template), columns, row);

    private static string[] Row(SuiteTemplateStep step, string columns, string row)
    {
        var pipeline = Build(TestData.Table(columns.Split(';'), row.Split(';')), step);
        Assert.False(pipeline.HasErrors, string.Join("; ", pipeline.Report?.Problems.Select(p => English.Format(p.Message)) ?? pipeline.Outcomes.Select(o => o.Error?.ToString() ?? "")));
        return Assert.Single(pipeline.ReadRows());
    }

    private static string? Error(Pipeline pipeline) => pipeline.Outcomes.Select(o => o.Error?.Key).FirstOrDefault(k => k is not null);

    // The catalogue

    [Fact]
    public void Every_name_means_one_column_of_the_template()
    {
        Assert.Equal(SuiteTemplates.All.Count, SuiteTemplates.All.Select(t => t.Id).Distinct().Count());
        foreach (var template in SuiteTemplates.All)
        {
            Assert.Equal(template.Fields.Count, template.Fields.Select(f => f.Key).Distinct().Count());
            var names = template.Fields.SelectMany(f => new[] { f.English, f.Finnish }.Concat(f.Aliases).Select(TemplateValues.Plain).Distinct());
            Assert.Empty(names.GroupBy(n => n).Where(g => g.Count() > 1).Select(g => template.Id + ": " + g.Key));
            Assert.All(template.OneOf.SelectMany(g => g), key => Assert.NotNull(template.Find(key)));
        }
    }

    [Fact]
    public void Every_word_means_one_thing_and_reads_back_as_itself()
    {
        foreach (var field in SuiteTemplates.All.SelectMany(t => t.Fields).Where(f => f.Kind == TemplateFieldKind.Choice))
        {
            var words = field.Words.SelectMany(w => new[] { w.English, w.Finnish }.Concat(w.Others).Select(t => TemplateValues.Plain(t) is { Length: > 0 } plain ? plain : t).Distinct());
            Assert.Empty(words.GroupBy(w => w).Where(g => g.Count() > 1).Select(g => field.English + ": " + g.Key));
        }
    }

    // Columns

    [Fact]
    public void Columns_are_found_by_finnish_and_english_names_in_any_order()
    {
        var pipeline = Build(TestData.Table(["Määränpää", "ORIGIN", "Pvm.", "Distance (km)", "Colour", "tarkoitus"], ["Site", "Office", "17.2.2026", "12,5", "red", "Visit"]), Step(Journeys));

        Assert.False(pipeline.HasErrors);
        Assert.Equal(["Date", "From", "To", "Purpose", "Distance km"], pipeline.Columns);
        Assert.Equal(["2026-02-17", "Office", "Site", "Visit", "12.5"], Assert.Single(pipeline.ReadRows()));
        Assert.Equal(["Colour"], pipeline.Report!.UnusedColumns);
        Assert.Equal("templateUnused", Assert.Single(pipeline.Outcomes[0].Warnings).Key);
    }

    [Fact]
    public void The_language_of_the_file_decides_headings_words_and_decimals()
    {
        const string columns = "Date;From;To;Type;Distance;Rate EUR/km";
        var step = Step(Journeys, "fi");
        Assert.Equal(["2026-02-17", "Office", "Home", "yksityinen", "1234,5", "0,55"], Row(step, columns, "2026-02-17;Office;Home;Private;1,234.5;0.55"));
        Assert.Equal(
            ["Päivä", "Mistä", "Minne", "Laji", "Matka km", "Korvaus EUR/km"],
            Build(TestData.Table(columns.Split(';'), ["", "", "", "", "", ""]), step).Columns);
    }

    [Fact]
    public void Chosen_columns_and_values_come_before_the_found_ones()
    {
        var step = Step(Expenses) with
        {
            Columns = new Dictionary<string, string> { ["name"] = "What", ["notes"] = "" },
            Values = new Dictionary<string, string> { ["type"] = "kiinteä", ["category"] = "Other" },
        };
        var pipeline = Build(TestData.Table(["Name", "What", "Category", "Amount", "Notes"], ["1", "Rent", "", "2400", "x"], ["2", "Phone", "Office", "30", ""]), step);

        Assert.Equal(["Name", "Category", "Type", "Amount"], pipeline.Columns);
        Assert.Equal([["Rent", "Other", "fixed", "2400.00"], ["Phone", "Office", "fixed", "30.00"]], pipeline.ReadRows());
        Assert.Equal(["Name", "Notes"], pipeline.Report!.UnusedColumns);
    }

    [Fact]
    public void A_needed_column_that_is_missing_is_named()
    {
        Assert.Equal("templateColumnRequired", Error(Build(TestData.Table(["Date", "From"], ["2026-01-01", "A"]), Step(Journeys))));
        Assert.Equal("templateColumnOneOf", Error(Build(TestData.Table(["Barcode"], ["123"]), Step(Products))));
        Assert.Equal("templateColumnOneOf", Error(Build(TestData.Table(["Name"], ["Cleaning"]), Step(Prices))));
        var chosen = Step(Products) with { Columns = new Dictionary<string, string> { ["name"] = "Gone" } };
        Assert.Equal("columnMissing", Error(Build(TestData.Table(["Name"], ["A"]), chosen)));
    }

    // Values

    [Theory]
    [InlineData("1234,5", TemplateNumbers.Auto, "1234.5")]
    [InlineData("1 234,50 €", TemplateNumbers.Auto, "1234.5")]
    [InlineData("1.234,5", TemplateNumbers.Auto, "1234.5")]
    [InlineData("1,234.5", TemplateNumbers.Auto, "1234.5")]
    [InlineData("1.234.567", TemplateNumbers.Auto, "1234567")]
    [InlineData("0,125", TemplateNumbers.Auto, "0.125")]
    [InlineData("\u22123,5", TemplateNumbers.Auto, "-3.5")]
    [InlineData("+2", TemplateNumbers.Auto, "2")]
    [InlineData("1.234", TemplateNumbers.Comma, "1234")]
    [InlineData("1,234", TemplateNumbers.Comma, "1.234")]
    [InlineData("1,234", TemplateNumbers.Point, "1234")]
    [InlineData("1.234", TemplateNumbers.Point, "1.234")]
    [InlineData("1,234", TemplateNumbers.Auto, "templateNumberTwoWays")]
    [InlineData("1,234.5", TemplateNumbers.Comma, "templateNumber")]
    [InlineData("1,23", TemplateNumbers.Point, "templateNumber")]
    [InlineData("1.23.456", TemplateNumbers.Auto, "templateNumber")]
    [InlineData("1,2,3", TemplateNumbers.Comma, "templateNumber")]
    [InlineData("12 kg", TemplateNumbers.Auto, "templateNumber")]
    [InlineData("=1+1", TemplateNumbers.Auto, "templateNumber")]
    [InlineData("1,2345", TemplateNumbers.Auto, "templateDecimals")]
    [InlineData("99999999999", TemplateNumbers.Auto, "templateRange")]
    [InlineData("99999999999999999999999999999999999", TemplateNumbers.Auto, "templateNumber")]
    public void Numbers_are_read_exactly_or_refused(string text, TemplateNumbers numbers, string expected)
    {
        var (value, problem) = TemplateValues.Number(text, SuiteTemplates.Find(Products)!.Find("expected")!, numbers);
        Assert.Equal(expected, problem?.Key ?? value!.Value.ToString("0.###", CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("2026-02-17", TemplateDates.Auto, "2026-02-17")]
    [InlineData("2026-02-17 00:00:00", TemplateDates.Auto, "2026-02-17")]
    [InlineData("7.2.2026", TemplateDates.MonthFirst, "2026-02-07")]
    [InlineData("7/2/2026", TemplateDates.DayFirst, "2026-02-07")]
    [InlineData("7/2/2026", TemplateDates.MonthFirst, "2026-07-02")]
    [InlineData("7/2/2026", TemplateDates.Auto, "templateDateOrder")]
    [InlineData("31.2.2026", TemplateDates.Auto, "templateDate")]
    [InlineData("2026-02-17 14:30:00", TemplateDates.Auto, "templateDate")]
    [InlineData("17.2.26", TemplateDates.Auto, "templateDate")]
    [InlineData("1989-12-31", TemplateDates.Auto, "templateRange")]
    [InlineData("2026-12-31", TemplateDates.Auto, "2026-12-31")]
    [InlineData("2027-01-01", TemplateDates.Auto, "templateRange")]
    public void Dates_are_read_exactly_or_refused(string text, TemplateDates dates, string expected)
    {
        var (value, problem) = TemplateValues.Date(text, SuiteTemplates.Find(Journeys)!.Find("date")!, dates, new DateOnly(2026, 12, 31));
        Assert.Equal(expected, problem?.Key ?? TemplateValues.Write(value!.Value));
    }

    [Fact]
    public void Texts_and_codes_have_the_limits_of_the_app()
    {
        Assert.Equal(["Unit: Longer than 20 characters."], Mistakes(Products, "Name;Unit", "Box;" + new string('x', 21)));
        Assert.Equal(["Name: There are control characters in the text."], Mistakes(Products, "Name", "Box\u0007"));
        Assert.Equal(["Box, large", "l"], Row(Step(Products), "Name;Unit", "Box,\nlarge;l"));
        Assert.StartsWith("SKU: A spreadsheet has turned the code", Assert.Single(Mistakes(Products, "SKU;Name", "6,41E+12;Coffee")), StringComparison.Ordinal);
        Assert.StartsWith("Barcode: A spreadsheet has turned the code", Assert.Single(Mistakes(Products, "Name;EAN", "Coffee;6.41E+12")), StringComparison.Ordinal);
        Assert.Equal(["Coffee", "2000123000015|2000999000010"], Row(Step(Products), "Name;EAN", "Coffee;2000123000015, 2000999000010 2000123000015").Reverse());
        Assert.Equal(["Barcode: At most 20 codes of at most 100 characters."], Mistakes(Products, "Name;EAN", "Coffee;" + string.Join(' ', Enumerable.Range(1, 21))));
        Assert.Equal(["Asset tag: Only letters, digits, spaces and the marks - _ . / # are accepted."], Mistakes(Equipment, "Asset tag;Name", "A&1;Drill"));
        Assert.Equal(["Condition: Must be one of these: New, Good, Fair, Poor, Damaged."], Mistakes(Equipment, "Asset tag;Name;Kunto", "A1;Drill;broken"));
        Assert.Equal(["Email: Not an email address."], Mistakes(Borrowers, "Name;Email", "Anna;anna@example"));
    }

    [Fact]
    public void Percentages_are_not_fractions()
    {
        Assert.Equal(["Cleaning", "32.00", "25.5"], Row(Step(Prices), "Name;Price;VAT %", "Cleaning;32;25,5 %"));
        Assert.Equal(["Coffee", "variable", "31.125"], Row(Step(Expenses), "Name;Type;Percent of revenue", "Coffee;variable;31,125 %"));
        Assert.Equal(["VAT: Write a percentage as 25.5, not as 0.255."], Mistakes(Prices, "Name;Price;VAT", "Cleaning;32;0,25"));
    }

    // Rules between columns

    [Fact]
    public void Journeys_follow_the_rules_of_mileage_tracker()
    {
        const string columns = "Date;From;To;Purpose;Type;Distance;Odometer start;Odometer end;Rate EUR/km;Compensation;Customer;Customer ID;Project code;Project;Project ID";
        string[] M(string row) => Mistakes(Journeys, columns, "2026-02-17;A;B;" + row);

        Assert.Empty(M("Visit;business;41;100;141;0,55;22,55;Oy;customer-management/customer:12;P-1;Room;project-management/project:5"));
        Assert.Empty(M(";private;41;;;;;;;;;"));
        Assert.Empty(M(";private;41;;;;0;;;;;"));
        Assert.Empty(M("Visit;business;;100;141;;;;;;;"));
        // The app accepts a cent of difference, because others may round half a cent in another way.
        Assert.Empty(M("Visit;business;41;;;0,55;22,56;;;;;"));
        Assert.Equal(["Purpose: A value is needed."], M(";business;41;;;;;;;;;"));
        Assert.Equal(["Type: A value is needed."], M(";;41;;;;;;;;;"));
        Assert.Equal(["Distance km: The distance or both readings of the odometer are needed."], M("Visit;business;;;;;;;;;;"));
        Assert.Equal(["Odometer end: Both readings of the odometer are needed, or neither."], M("Visit;business;41;100;;;;;;;;"));
        Assert.Equal(["Odometer end: Smaller than the reading at the start."], M("Visit;business;41;100;99;;;;;;;"));
        Assert.Equal(["Odometer end: Must be from 1 to 10,000."], M("Visit;business;;100;100;;;;;;;"));
        Assert.Equal(["Compensation EUR: The distance times the rate is 22.55."], M("Visit;business;41;;;0,55;22,57;;;;;"));
        Assert.Equal(["Compensation EUR: A private journey has no compensation, customer or project."], M(";private;41;;;;5;;;;;"));
        Assert.Equal(["Project ID: A private journey has no compensation, customer or project."], M(";private;41;;;;;;;;Room;a/b"));
        Assert.Equal(["Project ID: Not an identifier such as project-management/project:5."], M("Visit;business;41;;;;;;;;Room;5"));
        Assert.Equal(["Project: A value is needed."], M("Visit;business;41;;;;;;;;;a/b"));
    }

    [Fact]
    public void Payments_follow_the_rules_of_cashflow_planner()
    {
        Assert.Equal(["2026-02-17", "Rent", "-2150.00"], Row(Step(Actuals), "Date;Payee;Amount", "17.2.2026;Rent;-2150"));
        Assert.Equal(["Name: A value is needed."], Mistakes(Actuals, "Date;Payee;Amount", "17.2.2026;;-2150"));
        Assert.Equal(["Amount: With a direction the amount cannot be negative."], Mistakes(Actuals, "Date;Type;Amount", "17.2.2026;meno;-2150"));
        Assert.Equal(["Amount: At most 2 decimals."], Mistakes(Actuals, "Date;Amount", "17.2.2026;1,0051"));

        const string columns = "Name;Amount;Date;Repeat;Every;Until";
        Assert.Equal(["Rent", "10.00", "2026-01-01", "quarterly", "33", "2026-01-01"], Row(Step(Planned), columns, "Rent;10;1.1.2026;neljännesvuosi;33;1.1.2026"));
        Assert.Equal(["Every: Must be from 1 to 33."], Mistakes(Planned, columns, "Rent;10;1.1.2026;quarterly;34;"));
        Assert.Equal(["Until: Before the first date."], Mistakes(Planned, columns, "Rent;10;1.1.2026;monthly;1;31.12.2025"));
        Assert.Equal(["Every: Must be a whole number."], Mistakes(Planned, columns, "Rent;10;1.1.2026;monthly;1,5;"));
    }

    [Fact]
    public void Expenses_and_price_lists_need_an_amount_that_fits_the_row()
    {
        const string columns = "Name;Type;Amount;Percent of revenue";
        Assert.Empty(Mistakes(Expenses, columns, "Rent;fixed;10;"));
        Assert.Empty(Mistakes(Expenses, columns, "Coffee;muuttuva;;31"));
        Assert.Equal(["Amount: A value is needed."], Mistakes(Expenses, columns, "Rent;fixed;;31"));
        Assert.Equal(["Percent of revenue: A value is needed."], Mistakes(Expenses, columns, "Coffee;variable;10;"));
        // The app reads one of the two columns, depending on the price list.
        Assert.Equal(["Price incl. VAT: A value is needed."], Mistakes(Prices, "Name;Price excl. VAT;Price incl. VAT", "Cleaning;32;"));
        Assert.Equal(["Name: A value is needed."], Mistakes(Products, "Name;Unit", ";kg"));
    }

    [Fact]
    public void A_row_with_data_only_in_unused_columns_is_not_left_out_silently()
    {
        var report = Build(TestData.Table(["Name", "Colour"], ["Coffee", "brown"], ["", "red"], ["", " "]), Step(Products)).Report!;
        Assert.Equal((1, 1, 1), (report.ReadyRows, report.RowsWithProblems, report.EmptyRows));
        Assert.Equal("Row 3, Name: A value is needed.", English.Format(Assert.Single(report.Problems).Message));
    }

    [Fact]
    public void The_same_record_twice_is_a_mistake()
    {
        var pipeline = Build(TestData.Table(["SKU", "Location"], ["a-1", "Shelf"], ["A-1", "shelf"], ["A-1", "Cellar"]), Step(Products));
        var problem = Assert.Single(pipeline.Report!.Problems);
        Assert.Equal("Row 3, SKU “A-1”: The same as on row 2.", English.Format(problem.Message));

        // Borrowers without a reference may have the same name.
        Assert.False(Build(TestData.Table(["Name", "Reference"], ["Anna", ""], ["Anna", ""]), Step(Borrowers)).HasErrors);
    }

    // The report and the export

    private static MemorySource Mixed => TestData.Table(["Name", "Unit"], ["Coffee", "kg"], ["", ""], ["", "l"], ["Milk", new string('x', 21)], ["Tea", "g"]);

    [Fact]
    public void Mistakes_prevent_the_export_until_they_are_left_out()
    {
        using var folder = new TempFolder();
        var pipeline = Build(Mixed, Step(Products));
        var report = pipeline.Report!;

        Assert.Equal((2, 2, 1, 2), (report.ReadyRows, report.RowsWithProblems, report.EmptyRows, report.ProblemCount));
        Assert.Equal([4L, 5L], report.Problems.Select(p => p.Row));
        Assert.True(pipeline.HasErrors);
        Assert.Equal("templateRefused", Error(pipeline));
        // The rows that are ready can be seen, but nothing is written.
        Assert.Equal(["Coffee", "Tea"], pipeline.Preview(10, TestContext.Current.CancellationToken).Rows.Select(r => r[0]));
        var options = new ExportOptions { TargetPath = folder.File("out.csv") };
        Assert.Throws<ToolboxException>(() => Exporter.Prepare(pipeline, [], options, TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFiles(folder.Path));

        pipeline = Build(Mixed, Step(Products) with { LeaveOutInvalidRows = true });
        Assert.False(pipeline.HasErrors);
        Assert.Contains(pipeline.Outcomes[0].Warnings, w => w.Key == "templateLeftOut");
        Assert.Equal(["Coffee", "Tea"], pipeline.ReadRows().Select(r => r[0]));
    }

    [Fact]
    public void Nothing_ready_is_not_exported()
    {
        Assert.Equal("templateNoRows", Error(Build(TestData.Table(["Name"]), Step(Products))));
        Assert.Equal("templateNoRows", Error(Build(TestData.Table(["Name"], [new string('x', 301)]), Step(Products) with { LeaveOutInvalidRows = true })));
    }

    [Fact]
    public void The_list_of_mistakes_is_saved_without_replacing_anything()
    {
        using var folder = new TempFolder();
        var table = TestData.Table(["Name", "Unit"], ["Coffee", "=HYPERLINK(\"http://example.com\")"]);
        var report = Build(table, Step(Products)).Report!;
        var path = folder.File("mistakes.csv");

        report.Save(path, new Texts("fi"), replaceExisting: false);
        Assert.Equal("Rivi;Sarake;Arvo;Virhe\r\n2;Unit;\"'=HYPERLINK(\"\"http://example.com\"\")\";Pidempi kuin 20 merkkiä.\r\n", File.ReadAllText(path));

        Assert.Throws<IOException>(() => report.Save(path, English, replaceExisting: false));
        Assert.StartsWith("Rivi", File.ReadAllText(path), StringComparison.Ordinal);
        report.Save(path, English, replaceExisting: true);
        Assert.StartsWith("Row", File.ReadAllText(path), StringComparison.Ordinal);
        Assert.Equal([path], Directory.GetFiles(folder.Path));
    }

    [Fact]
    public void Only_so_many_mistakes_are_kept_but_all_are_counted()
    {
        using var folder = new TempFolder();
        var rows = Enumerable.Repeat(new[] { new string('x', 301) }, TemplateReport.MaxProblems + 5).ToArray();
        var report = Build(TestData.Table(["Name"], rows), Step(Products)).Report!;
        Assert.Equal(TemplateReport.MaxProblems, report.Problems.Count);
        Assert.Equal(TemplateReport.MaxProblems + 5, report.ProblemCount);
        report.Save(folder.File("m.csv"), English, replaceExisting: false);
        Assert.EndsWith(",,,5 more mistakes are not in this list.\r\n", File.ReadAllText(folder.File("m.csv")), StringComparison.Ordinal);
    }

    [Fact]
    public void The_template_decides_how_the_file_is_written()
    {
        using var folder = new TempFolder();
        var table = TestData.Table(["Name", "Notes", "Amount", "Date"], ["Rent; March", "=1+1", "-5", "2026-03-01"]);
        var pipeline = Build(table, Step(Actuals, "fi"));
        var options = new ExportOptions { TargetPath = folder.File("out.csv"), Csv = new() { Delimiter = ',', Encoding = "windows-1252", ProtectFormulas = false, NewLine = "\n" } };
        using (var prepared = Exporter.Prepare(pipeline, [], options, TestContext.Current.CancellationToken))
        {
            prepared.Commit(replaceExisting: false);
        }
        Assert.Equal("\uFEFFPäivä;Nimi;Summa;Muistiinpanot\r\n2026-03-01;\"Rent; March\";-5,00;'=1+1\r\n", System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(folder.File("out.csv"))));

        var workbook = Assert.Throws<ToolboxException>(() => Exporter.Prepare(pipeline, [], options with { Format = OutputFormat.Xlsx }, TestContext.Current.CancellationToken));
        Assert.Equal("templateNeedsCsv", workbook.UserMessage.Key);
    }

    [Fact]
    public void An_app_that_keeps_the_apostrophe_is_told()
    {
        using var folder = new TempFolder();
        var pipeline = Build(TestData.Table(["Name"], ["-10 % coffee"]), Step(Products));
        using var prepared = Exporter.Prepare(pipeline, [], new ExportOptions { TargetPath = folder.File("out.csv") }, TestContext.Current.CancellationToken);
        Assert.Equal(["formulasProtected", "templateApostrophe"], prepared.Warnings.Select(w => w.Key));
        Assert.StartsWith("Stock Counter: product list: the app keeps the apostrophe that protects 1 cell(s)", English.Format(prepared.Warnings[1]), StringComparison.Ordinal);
    }

    [Fact]
    public void A_file_has_at_most_as_many_rows_as_the_app_takes()
    {
        using var folder = new TempFolder();
        var rows = Enumerable.Range(1, 2001).Select(i => new[] { "Expense " + i.ToString(CultureInfo.InvariantCulture), "fixed", "1" }).ToArray();
        var pipeline = Build(TestData.Table(["Name", "Type", "Amount"], rows), Step(Expenses));
        Assert.False(pipeline.HasErrors);
        Assert.Equal("There are 2,001 rows, but the app takes at most 2,000 in one file. Split the export into files of at most 2,000 rows.", English.Format(Assert.Single(pipeline.Outcomes[0].Warnings)));

        var options = new ExportOptions { TargetPath = folder.File("out.csv") };
        var problem = Assert.Throws<ToolboxException>(() => Exporter.Prepare(pipeline, [], options, TestContext.Current.CancellationToken));
        Assert.Equal("Expense Calculator: expenses: at most 2,000 rows in one file. Split the export into smaller files.", English.Format(problem.UserMessage));
        Assert.Empty(Directory.GetFiles(folder.Path));

        using var prepared = Exporter.Prepare(pipeline, [], options with { Split = SplitMode.RowCount, RowsPerFile = 2000 }, TestContext.Current.CancellationToken);
        Assert.Equal(2, prepared.Targets.Count);
    }

    [Fact]
    public void A_file_is_at_most_as_large_as_the_app_takes()
    {
        using var folder = new TempFolder();
        var notes = new string('ä', 1000);
        var rows = Enumerable.Range(1, 1100).Select(_ => new[] { "2026-01-01", "1", notes }).ToArray();
        var pipeline = Build(TestData.Table(["Date", "Amount", "Notes"], rows), Step(Actuals));
        var problem = Assert.Throws<ToolboxException>(() => Exporter.Prepare(pipeline, [], new ExportOptions { TargetPath = folder.File("out.csv") }, TestContext.Current.CancellationToken));
        Assert.Equal("templateFileTooLarge", problem.UserMessage.Key);
        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    // Steps and presets

    [Fact]
    public void The_template_is_the_last_step()
    {
        var table = TestData.Table(["Name"], [" Coffee "]);
        Assert.Equal("templateNotLast", Error(Build(table, Step(Products), new TrimStep())));
        Assert.Null(Error(Build(table, new TrimStep(), Step(Products), new TrimStep { Enabled = false })));
        Assert.Null(Build(table, Step(Products) with { Enabled = false }).Template);
    }

    [Fact]
    public void A_template_is_a_part_of_a_preset()
    {
        var step = Step(Journeys, "fi") with
        {
            Columns = new Dictionary<string, string> { ["from"] = "Start", ["notes"] = "" },
            Values = new Dictionary<string, string> { ["vehicle"] = "Van" },
            Numbers = TemplateNumbers.Comma,
            Dates = TemplateDates.DayFirst,
            LeaveOutInvalidRows = true,
        };
        var json = PresetSerializer.Serialize(new Preset { Name = "Journeys", Steps = [step] });
        Assert.Contains("\"type\": \"suiteTemplate\"", json, StringComparison.Ordinal);
        var read = Assert.IsType<SuiteTemplateStep>(Assert.Single(PresetSerializer.Deserialize(json).Steps));
        Assert.Equal(step.Columns, read.Columns);
        Assert.Equal(step.Values, read.Values);
        Assert.Equal(step with { Columns = read.Columns, Values = read.Values }, read);
    }

    [Theory]
    [InlineData("""{"type":"suiteTemplate","template":"payroll"}""")]
    [InlineData("""{"type":"suiteTemplate","template":"stock-counter-products","language":"sv"}""")]
    [InlineData("""{"type":"suiteTemplate","template":"stock-counter-products","columns":{"salary":"A"}}""")]
    [InlineData("""{"type":"suiteTemplate","template":"stock-counter-products","columns":null}""")]
    [InlineData("""{"type":"suiteTemplate","template":"stock-counter-products","values":{"name":null}}""")]
    [InlineData("""{"type":"suiteTemplate","template":"stock-counter-products","numbers":"guess"}""")]
    public void Wrong_templates_in_presets_are_refused(string step) =>
        Assert.Equal("presetInvalid", Assert.Throws<ToolboxException>(() => PresetSerializer.Deserialize($$"""{"name":"x","steps":[{{step}}]}""")).UserMessage.Key);
}
