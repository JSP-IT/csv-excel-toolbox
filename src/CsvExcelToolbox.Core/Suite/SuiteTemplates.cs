using System.Text.RegularExpressions;

namespace CsvExcelToolbox.Core.Suite;

/// <summary>
/// The templates. Every name, word and limit is from the import code and documents of the receiving app: when one
/// changes, change it here, raise the version of the template and update docs/suite-templates.md.
/// </summary>
public static partial class SuiteTemplates
{
    private const long MegaByte = 1024 * 1024;

    private static readonly DateOnly Year2000 = new(2000, 1, 1);
    private static readonly DateOnly Year2099 = new(2099, 12, 31);

    private static readonly IReadOnlyList<TemplateWord> YesNo =
        [new("yes", "yes", "kyllä", "true", "1", "x", "y", "k"), new("no", "no", "ei", "false", "0", "n", "e")];

    // The words of Cashflow Planner. Fields that templates use must be above the list of templates, which is made last.
    private static readonly IReadOnlyList<TemplateWord> Directions =
    [
        new("in", "income", "tulo", "in", "inflow", "receipt", "tulot", "sisään", "saapuva", "+"),
        new("out", "payment", "meno", "out", "outflow", "expense", "cost", "menot", "maksu", "ulos", "lähtevä", "kulu", "-"),
    ];

    public static IReadOnlyList<SuiteTemplate> All { get; } =
    [
        MileageJourneys(),
        StockProducts(),
        PriceListRows(),
        ActualPayments(),
        PlannedPayments(),
        Expenses(),
        Equipment(),
        Borrowers(),
    ];

    public static SuiteTemplate? Find(string id) => All.FirstOrDefault(t => t.Id == id);

    private static TemplateField Text(string key, int max, string english, string finnish, params string[] aliases) =>
        new(key, TemplateFieldKind.Text, english, finnish, aliases) { MaxLength = max };

    private static TemplateField Notes(int max, params string[] aliases) =>
        Text("notes", max, "Notes", "Muistiinpanot", aliases) with { LineBreaks = true };

    private static TemplateField Number(string key, int decimals, decimal min, decimal max, string english, string finnish, params string[] aliases) =>
        new(key, TemplateFieldKind.Number, english, finnish, aliases) { Decimals = decimals, Min = min, Max = max };

    private static TemplateField Date(string key, DateOnly from, DateOnly? until, string english, string finnish, params string[] aliases) =>
        new(key, TemplateFieldKind.Date, english, finnish, aliases) { From = from, Until = until };

    private static TemplateField Choice(string key, IReadOnlyList<TemplateWord> words, string english, string finnish, params string[] aliases) =>
        new(key, TemplateFieldKind.Choice, english, finnish, aliases) { Words = words };

    // Mileage Tracker

    private static SuiteTemplate MileageJourneys() => new("mileage-tracker-journeys", 1,
    [
        Date("date", new DateOnly(1990, 1, 1), null, "Date", "Päivä", "Päivämäärä", "Pvm") with { Required = true },
        Text("vehicle", 80, "Vehicle", "Ajoneuvo", "Car", "Auto"),
        Text("plate", 20, "Plate", "Rekisteritunnus", "Registration number", "Rekisterinumero"),
        Text("from", 120, "From", "Mistä", "Origin", "Lähtöpaikka") with { Required = true },
        Text("to", 120, "To", "Minne", "Destination", "Määränpää") with { Required = true },
        Text("purpose", 200, "Purpose", "Tarkoitus"),
        Choice("type", [new("business", "business", "työ", "työajo", "työmatka"), new("private", "private", "yksityinen", "yksityisajo")], "Type", "Laji", "Kind", "Tyyppi") with { RequiredWhenPresent = true },
        Number("distance", 3, 0.001m, 10_000, "Distance km", "Matka km", "Distance", "Matka", "Kilometres", "Kilometers", "Kilometrit", "Km"),
        Number("odometerStart", 0, 0, 9_999_999, "Odometer start", "Mittari alussa", "Odometer at start"),
        Number("odometerEnd", 0, 0, 9_999_999, "Odometer end", "Mittari lopussa", "Odometer at end"),
        Number("rate", 4, 0, 100, "Rate EUR/km", "Korvaus EUR/km", "Euros per kilometre", "Euroa kilometriltä"),
        Number("compensation", 2, 0, 1_000_000, "Compensation EUR", "Korvaus EUR", "Compensation", "Korvaus"),
        Notes(1000),
        Text("customer", 200, "Customer", "Asiakas", "Customer name", "Asiakkaan nimi"),
        Text("customerId", 121, "Customer ID", "Asiakkaan tunniste", "Asiakastunniste") with { IsCode = true, Check = SourceId },
        Text("projectCode", 30, "Project code", "Projektin koodi", "Projektikoodi") with { IsCode = true },
        Text("project", 200, "Project", "Projekti", "Project name", "Projektin nimi"),
        Text("projectId", 121, "Project ID", "Projektin tunniste", "Projektitunniste") with { IsCode = true, Check = SourceId },
    ])
    {
        MaxRows = 10_000,
        MaxBytes = 5 * MegaByte,
        Rules = row =>
        {
            var isPrivate = row.Word("type") == "private";
            if (!isPrivate && row.IsEmpty("purpose") && !row.HasProblem("type"))
            {
                row.Fail("purpose", new UserMessage("templateRequired"));
            }
            if (row.IsEmpty("odometerStart") != row.IsEmpty("odometerEnd"))
            {
                row.Fail(row.IsEmpty("odometerStart") ? "odometerStart" : "odometerEnd", new UserMessage("templateBothReadings"));
            }
            var driven = row.Number("odometerEnd") - row.Number("odometerStart");
            if (driven < 0)
            {
                row.Fail("odometerEnd", new UserMessage("templateOdometerEnd"));
            }
            if (row.IsEmpty("distance"))
            {
                if (row.IsEmpty("odometerStart") && row.IsEmpty("odometerEnd"))
                {
                    row.Fail("distance", new UserMessage("templateDistance"));
                }
                else if (driven is 0 or > 10_000)
                {
                    row.Fail("odometerEnd", new UserMessage("templateRange", 1, 10_000));
                }
            }
            if (isPrivate)
            {
                foreach (var key in new[] { "compensation", "customerId", "projectId" })
                {
                    if (!row.IsEmpty(key) && !(key == "compensation" && row.Number(key) is null or 0))
                    {
                        row.Fail(key, new UserMessage("templatePrivate"));
                    }
                }
            }
            else if ((row.Number("distance") ?? driven) is { } distance && row.Number("rate") is { } rate && row.Number("compensation") is { } compensation)
            {
                var counted = Math.Round(distance * rate, 2, MidpointRounding.AwayFromZero);
                if (Math.Abs(counted - compensation) > 0.01m)
                {
                    row.Fail("compensation", new UserMessage("templateCompensation", counted));
                }
            }
            foreach (var (id, name) in new[] { ("customerId", "customer"), ("projectId", "project") })
            {
                if (!row.IsEmpty(id) && row.IsEmpty(name))
                {
                    row.Fail(name, new UserMessage("templateRequired"));
                }
            }
        },
    };

    private static UserMessage? SourceId(string value) => SourceIdPattern().IsMatch(value) ? null : new UserMessage("templateSourceId");

    [GeneratedRegex(@"^[a-z0-9-]{1,40}/[A-Za-z0-9_.:-]{1,80}\z", RegexOptions.CultureInvariant)]
    private static partial Regex SourceIdPattern();

    // Stock Counter

    private static SuiteTemplate StockProducts() => new("stock-counter-products", 1,
    [
        Text(
            "sku", 100, "SKU", "Tuotekoodi", "code", "product code", "item code", "item number", "item no", "article", "article number", "product id",
            "koodi", "tuotenumero", "nimikekoodi", "artikkeli", "tuote id") with { IsCode = true },
        new TemplateField(
            "barcode", TemplateFieldKind.Codes, "Barcode", "Viivakoodi", "barcodes", "ean", "ean13", "ean code", "gtin", "upc", "viivakoodit", "ean koodi")
        {
            MaxLength = 100,
            MaxCodes = 20,
        },
        Text(
            "name", 300, "Name", "Nimi", "product", "product name", "item", "item name", "description", "title", "tuote", "tuotenimi", "tuotteen nimi",
            "kuvaus", "nimike"),
        Text(
            "location", 100, "Location", "Sijainti", "bin", "shelf", "warehouse", "place", "storage", "hylly", "varasto", "paikka", "hyllypaikka",
            "varastopaikka"),
        Text("unit", 20, "Unit", "Yksikkö", "uom", "unit of measure", "mittayksikkö"),
        Number(
            "expected", 3, -1_000_000_000, 1_000_000_000, "Expected", "Saldo", "quantity", "qty", "stock", "on hand", "in stock", "balance", "book quantity",
            "expected quantity", "määrä", "odotettu", "varastosaldo", "kirjanpitosaldo", "odotettu määrä", "kirjasaldo"),
        // The app rounds the cost to cents itself.
        Number(
            "cost", 6, 0, 999_999_999, "Unit cost", "Yksikköhinta", "cost", "price", "unit price", "purchase price", "hinta", "ostohinta", "hankintahinta"),
    ])
    {
        OneOf = [["sku", "name"]],
        MaxRows = 50_000,
        MaxBytes = 10 * MegaByte,
        KeepsApostrophe = true,
        // The same product may be in several places, so the place is a part of what must not repeat.
        Unique = row => (row.IsEmpty("sku") ? "name" : "sku", Key(row.IsEmpty("sku") ? row.Text("name") : row.Text("sku")) + "\n" + Key(row.Text("location"))),
    };

    // Price List Builder

    private static SuiteTemplate PriceListRows() => new("price-list-builder-rows", 1,
    [
        Text("category", 200, "Category", "Kategoria", "ryhmä"),
        Text("name", 200, "Name", "Nimi", "product", "item", "tuote", "nimike") with { Required = true },
        Text("description", 2000, "Description", "Kuvaus") with { LineBreaks = true },
        Text("unit", 30, "Unit", "Yksikkö"),
        Price("price", "Price", "Hinta"),
        Price(
            "net", "Price excl. VAT", "Hinta alv 0", "price excluding vat", "net price", "veroton hinta", "hinta ilman alv"),
        Price("gross", "Price incl. VAT", "Hinta sis. alv", "price including vat", "gross price", "verollinen hinta"),
        Number("vat", 2, 0, 100, "VAT", "Alv", "vat rate", "vat percent", "alv prosentti", "alv kanta") with { IsPercent = true, RefusesFractions = true },
        Choice("from", YesNo, "From price", "Alkaen", "from", "alkaen hinta"),
    ])
    {
        OneOf = [["price", "net", "gross"]],
        MaxRows = 5000,
        MaxBytes = 2 * MegaByte,
    };

    /// <summary>The app reads one of the price columns, depending on the list, so none of the ones in the file may have gaps.</summary>
    private static TemplateField Price(string key, string english, string finnish, params string[] aliases) =>
        Number(key, 2, 0, 999_999_999.99m, english, finnish, aliases) with { RequiredWhenPresent = true };

    // Cashflow Planner

    private static TemplateField Amount(params string[] aliases) => Number("amount", 2, -100_000_000, 100_000_000, "Amount", "Summa", aliases) with { Required = true };

    /// <summary>With a direction the amount has no sign.</summary>
    private static void AmountSign(TemplateRow row)
    {
        if (!row.IsEmpty("direction") && row.Number("amount") < 0)
        {
            row.Fail("amount", new UserMessage("templateAmountSign"));
        }
    }

    private static SuiteTemplate ActualPayments() => new("cashflow-planner-actual-payments", 1,
    [
        Date("date", Year2000, Year2099, "Date", "Päivä", "booking date", "value date", "payment date", "päivämäärä", "kirjauspäivä", "arvopäivä", "maksupäivä") with { Required = true },
        Text("name", 120, "Name", "Nimi", "description", "payee", "payer", "counterparty", "selite", "saaja", "maksaja", "saaja/maksaja", "kuvaus") with { RequiredWhenPresent = true },
        Choice("direction", Directions, "Direction", "Suunta", "type", "tyyppi"),
        Amount("määrä", "määrä eur", "amount eur"),
        Text("category", 120, "Category", "Kategoria"),
        Notes(1000, "message", "reference", "viesti", "lisätiedot"),
    ])
    {
        MaxRows = 5000,
        MaxBytes = 2 * MegaByte,
        Rules = AmountSign,
    };

    private static SuiteTemplate PlannedPayments() => new("cashflow-planner-planned-payments", 1,
    [
        Text("name", 120, "Name", "Nimi", "description", "selite", "kuvaus") with { Required = true },
        Choice("direction", Directions, "Direction", "Suunta", "type", "tyyppi"),
        Amount("sum", "määrä"),
        Date("date", Year2000, Year2099, "Date", "Päivä", "first date", "start date", "due date", "päivämäärä", "eräpäivä", "alkaa") with { Required = true },
        Choice(
            "repeat",
            [
                new("once", "once", "kerran", "one-off", "none", "kertaluonteinen", "ei"),
                new("weekly", "weekly", "viikoittain", "week", "viikko"),
                new("monthly", "monthly", "kuukausittain", "month", "kuukausi"),
                new("quarterly", "quarterly", "neljännesvuosittain", "quarter", "neljännesvuosi"),
                new("yearly", "yearly", "vuosittain", "annual", "annually", "year", "vuosi"),
            ],
            "Repeat", "Toisto", "frequency", "toistuvuus"),
        Number("every", 0, 1, 99, "Every", "Välein", "interval"),
        Date("until", Year2000, Year2099, "Until", "Päättyy", "end date", "päättymispäivä"),
        Number("count", 0, 1, 9999, "Occurrences", "Kertoja", "count", "times", "lukumäärä"),
        Choice(
            "weekend",
            [
                new("none", "none", "ei siirtoa", "no", "ei"),
                new("previous", "previous weekday", "edellinen arkipäivä", "previous", "before", "edellinen", "aiemmin"),
                new("next", "next weekday", "seuraava arkipäivä", "next", "after", "seuraava", "myöhemmin"),
            ],
            "Weekend", "Viikonloppu"),
        Text("category", 120, "Category", "Kategoria"),
        Text("scenario", 120, "Scenario", "Skenaario"),
        Notes(1000, "lisätiedot"),
    ])
    {
        MaxRows = 5000,
        MaxBytes = 2 * MegaByte,
        Rules = row =>
        {
            AmountSign(row);
            if (row.Date("until") < row.Date("date"))
            {
                row.Fail("until", new UserMessage("templateUntil"));
            }
            // The app keeps a quarter as three months, and the interval is at most 99 months.
            if (row.Word("repeat") == "quarterly" && row.Number("every") > 33)
            {
                row.Fail("every", new UserMessage("templateRange", 1, 33));
            }
        },
    };

    // Expense Calculator

    private static SuiteTemplate Expenses() => new("expense-calculator-expenses", 1,
    [
        Text("name", 120, "Name", "Nimi", "expense", "kulu", "description", "kuvaus") with { Required = true },
        Text("category", 120, "Category", "Kategoria"),
        Choice("type", [new("fixed", "fixed", "kiinteä"), new("variable", "variable", "muuttuva")], "Type", "Tyyppi") with { Required = true },
        Number("amount", 2, 0, 1_000_000_000_000, "Amount", "Summa", "määrä"),
        Choice(
            "period",
            [
                new("monthly", "monthly", "kuukausittain", "month", "kuukausi"),
                new("quarterly", "quarterly", "neljännesvuosittain", "quarter", "neljännesvuosi"),
                new("annual", "annual", "vuosittain", "yearly", "year", "vuosi"),
            ],
            "Period", "Jakso"),
        Number("month", 0, 1, 12, "Payment month", "Maksukuukausi"),
        Number("vat", 4, 0, 100, "VAT %", "Alv %", "vat rate", "alv kanta") with { IsPercent = true, RefusesFractions = true },
        Choice("includesVat", YesNo, "Amount includes VAT", "Summa sisältää alv:n"),
        Number("percent", 4, 0, 100, "Percent of revenue", "Prosenttia myynnistä") with { IsPercent = true },
        Choice("included", YesNo, "Included", "Mukana"),
        Notes(2000, "lisätiedot"),
    ])
    {
        MaxRows = 2000,
        Rules = row =>
        {
            var needed = row.Word("type") switch { "fixed" => "amount", "variable" => "percent", _ => null };
            if (needed is not null && row.IsEmpty(needed))
            {
                row.Fail(needed, new UserMessage("templateRequired"));
            }
        },
    };

    // Equipment Checkout

    private static SuiteTemplate Equipment() => new("equipment-checkout-equipment", 1,
    [
        Text("assetTag", 40, "Asset tag", "Välinetunnus", "asset_tag") with { Required = true, IsCode = true, Check = AssetTag },
        Text("name", 200, "Name", "Nimi") with { Required = true },
        Text("category", 100, "Category", "Luokka"),
        Text("serialNumber", 200, "Serial number", "Sarjanumero", "serial_number") with { IsCode = true },
        Text("location", 200, "Location", "Säilytyspaikka"),
        Choice(
            "condition",
            [
                new("new", "New", "Uusi"),
                new("good", "Good", "Hyvä"),
                new("fair", "Fair", "Tyydyttävä"),
                new("poor", "Poor", "Heikko"),
                new("damaged", "Damaged", "Vaurioitunut"),
            ],
            "Condition", "Kunto"),
        Choice(
            "status",
            [
                new("active", "In use", "Käytössä", "active"),
                new("maintenance", "In maintenance", "Huollossa", "maintenance"),
                new("retired", "Retired", "Poistettu käytöstä"),
            ],
            "Status", "Käyttötila"),
        Text("description", 2000, "Description", "Kuvaus") with { LineBreaks = true },
        Notes(2000),
        Text("externalRef", 200, "External reference", "Ulkoinen viite", "external_ref"),
        Date("inspectionDue", new DateOnly(1900, 1, 1), new DateOnly(2200, 12, 31), "Inspection due", "Tarkastuspäivä", "inspection_due"),
        Date("calibrationDue", new DateOnly(1900, 1, 1), new DateOnly(2200, 12, 31), "Calibration due", "Kalibrointipäivä", "calibration_due"),
        Date("warrantyEnds", new DateOnly(1900, 1, 1), new DateOnly(2200, 12, 31), "Warranty end", "Takuun päättyminen", "warranty_ends"),
    ])
    {
        MaxRows = 5000,
        MaxBytes = MegaByte,
        Unique = row => ("assetTag", Key(row.Text("assetTag"))),
    };

    private static UserMessage? AssetTag(string value) =>
        value.All(c => char.IsLetter(c) || char.IsDigit(c) || "-_./# ".Contains(c, StringComparison.Ordinal)) ? null : new UserMessage("templateAssetTag");

    private static SuiteTemplate Borrowers() => new("equipment-checkout-borrowers", 1,
    [
        Text("name", 200, "Name", "Nimi") with { Required = true },
        Text("reference", 100, "Reference", "Viite") with { IsCode = true },
        Text("group", 100, "Group", "Ryhmä"),
        Text("email", 254, "Email", "Sähköposti", "e-mail") with { Check = Email },
        Choice("active", [new("yes", "Yes", "Kyllä", "true", "1", "x", "active", "aktiivinen"), new("no", "No", "Ei", "false", "0", "inactive", "ei aktiivinen", "passiivinen")], "Active", "Aktiivinen"),
        Notes(500),
    ])
    {
        MaxRows = 5000,
        MaxBytes = MegaByte,
        Unique = row => row.IsEmpty("reference") ? null : ("reference", Key(row.Text("reference"))),
    };

    private static UserMessage? Email(string value) => EmailPattern().IsMatch(value) ? null : new UserMessage("templateEmail");

    /// <summary>Stricter than the app: plain addresses without quotation marks, spaces or names.</summary>
    [GeneratedRegex(@"^[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+(\.[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+)*@[\p{L}\p{Nd}-]+(\.[\p{L}\p{Nd}-]+)+\z", RegexOptions.CultureInvariant)]
    private static partial Regex EmailPattern();

    private static string Key(string text) => text.ToLowerInvariant();
}
