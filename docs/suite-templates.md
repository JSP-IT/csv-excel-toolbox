# Business Suite templates

A template is a step that turns the rows of any table into the CSV file that another Business Suite app imports. It
chooses and renames the columns, writes dates, numbers and words the way the app reads them, and checks every row
against the limits of the app before anything is written. You then import the file in the app yourself: the toolbox
does not connect to any app.

- [How a template works](#how-a-template-works)
- [The templates](#the-templates)
- [How the templates were verified](#how-the-templates-were-verified)
- [Apps without a template](#apps-without-a-template)
- [Changing a template](#changing-a-template)

## How a template works

**In the app**: *Add a step → Business Suite template*, choose the app, look at the columns and the list of mistakes,
and export. The template is always the last step, so clean, filter and sort before it. **On the command line**:

```bash
./csv-toolbox --template mileage-tracker-journeys --template-language fi --culture fi-FI \
  --report mistakes.csv --output journeys.csv my-journeys.xlsx
```

- **Columns** are found by their names in Finnish and English, in any order and in upper or lower case, also by the
  other names that the app itself accepts. In the app you can choose the column for each field yourself, or choose
  that a field is not used. Columns that no field uses are left out, and a note names them.
- **Values for empty cells**: a field may have one value for every row where the cell is empty, or for a column that
  does not exist, for example the vehicle or the type *business*.
- **Dates** are read as `2026-02-17` and `17.2.2026`. For dates such as `7/2/2026`, choose whether the day or the
  month comes first; the toolbox does not guess. A date with another time than midnight is a mistake.
- **Numbers** are read with a decimal comma or point, spaces between thousands, and the signs € and %. `1,234` and
  `1.234` can mean two different numbers, so they are a mistake until you choose the decimal separator. In a
  percentage they are always decimals.
- **Codes** stay as they are, with their leading zeros. A code that a spreadsheet has turned into a number such as
  `6,41E+12` is a mistake, because digits have been lost.
- **Mistakes** have the row number of the table that comes to the step, the column, the value and what is wrong. When
  the steps before have removed or sorted rows, or files are merged, the number is not the line of the original
  file. The list can be saved as a CSV file. Nothing is exported while there are mistakes, unless you choose *Leave
  out rows with mistakes*. Empty rows are left out.
- **The file** has the headings and words in the language you choose. It is UTF-8 with a byte order mark and CRLF line
  endings; Finnish files have semicolons and decimal commas, English files commas and decimal points. Dates are
  `2026-02-17`. Cells that a spreadsheet would run as a formula get an apostrophe in front. These cannot be changed,
  because the apps rely on them. Only the columns that have data in your table are written.
- **Too many rows or bytes** for one import are refused. Split the export by the number of rows, and import the files
  one after another.

A template can be saved in a preset with the other steps.

## The templates

All templates are version 1. *Needed* means that every row must have the value.

| Template | App | Import in the app | Rows and size of one file |
|---|---|---|---|
| `mileage-tracker-journeys` | [Mileage Tracker](https://github.com/JSP-IT/mileage-tracker) (Ajopäiväkirja) | *Settings → Import journeys* | 10,000 rows, 5 MB |
| `stock-counter-products` | [Stock Counter](https://github.com/JSP-IT/stock-counter) (Inventaariolaskuri) | Product list | 50,000 rows, 10 MB |
| `price-list-builder-rows` | [Price List Builder](https://github.com/JSP-IT/price-list-builder) (Hinnastotyökalu) | Rows of a price list | 5,000 rows, 2 MB |
| `cashflow-planner-actual-payments` | [Cashflow Planner](https://github.com/JSP-IT/cashflow-planner) (Kassavirtasuunnittelu) | Actual payments | 5,000 rows, 2 MB |
| `cashflow-planner-planned-payments` | Cashflow Planner | Planned payments | 5,000 rows, 2 MB |
| `expense-calculator-expenses` | [Expense Calculator](https://github.com/JSP-IT/expense-calculator) (Kululaskuri) | Expenses | 2,000 rows |
| `equipment-checkout-equipment` | [Equipment Checkout](https://github.com/JSP-IT/equipment-checkout) (Lainausrekisteri) | Equipment | 5,000 rows, 1 MB |
| `equipment-checkout-borrowers` | Equipment Checkout | Borrowers | 5,000 rows, 1 MB |

### Mileage Tracker: journeys

| English | Finnish | Rules |
|---|---|---|
| Date | Päivä | Needed. From 1990 to today. |
| Vehicle | Ajoneuvo | 80 characters |
| Plate | Rekisteritunnus | 20 characters |
| From, To | Mistä, Minne | Needed. 120 characters. |
| Purpose | Tarkoitus | 200 characters. Needed for business journeys. |
| Type | Laji | `business` or `private`; `työ` or `yksityinen`. Without the column every journey is a business journey. |
| Distance km | Matka km | 0.001 to 10,000, 3 decimals. Needed, unless both readings are given. |
| Odometer start, Odometer end | Mittari alussa, Mittari lopussa | Whole numbers to 9,999,999. Both or neither, and the end is not smaller than the start. |
| Rate EUR/km | Korvaus EUR/km | 0 to 100, 4 decimals |
| Compensation EUR | Korvaus EUR | 0 to 1,000,000, 2 decimals. At most a cent from the distance times the rate. Not for private journeys. |
| Notes | Muistiinpanot | 1,000 characters |
| Customer, Customer ID | Asiakas, Asiakkaan tunniste | Name 200 characters. The identifier is `app/id`, for example `customer-management/customer:12`, and needs the name. |
| Project code, Project, Project ID | Projektin koodi, Projekti, Projektin tunniste | Code 30 characters, name 200 characters. The identifier is `app/id` and needs the name. |

Private journeys cannot have a customer or project identifier. The app leaves out a customer or project that has only
a name. The files of the app itself have the same columns, so they go through the template unchanged in meaning.

### Stock Counter: product list

| English | Finnish | Rules |
|---|---|---|
| SKU | Tuotekoodi | 100 characters. The SKU or the name is needed. |
| Barcode | Viivakoodi | At most 20 codes of 100 characters, separated with spaces, commas, semicolons or `\|`; written with `\|` |
| Name | Nimi | 300 characters |
| Location | Sijainti | 100 characters. The same product may be in several locations, but only once in each. |
| Unit | Yksikkö | 20 characters |
| Expected | Saldo | 3 decimals |
| Unit cost | Yksikköhinta | Not negative. The app rounds it to cents. |

Known gap: the app does not remove the apostrophe that protects a cell from being run as a formula, so a product
called `-10 % coffee` arrives as `'-10 % coffee`. The toolbox warns about it. Leave out the character at the start of
the name if it matters.

### Price List Builder: rows of a price list

| English | Finnish | Rules |
|---|---|---|
| Category | Kategoria | 200 characters |
| Name | Nimi | Needed. 200 characters. |
| Description | Kuvaus | 2,000 characters |
| Unit | Yksikkö | 30 characters |
| Price, Price excl. VAT, Price incl. VAT | Hinta, Hinta alv 0, Hinta sis. alv | At least one of the columns, and no gaps in it. Not negative, 2 decimals. |
| VAT | Alv | 0 to 100, 2 decimals, as a percentage |
| From price | Alkaen | `yes` or `no`; `kyllä` or `ei` |

The app skips rows whose VAT rate is not in its settings, and a price list has at most 200 categories. The toolbox
cannot know the first and does not count the second. The app shows both before it saves anything.

### Cashflow Planner: actual payments

| English | Finnish | Rules |
|---|---|---|
| Date | Päivä | Needed. From 2000 to 2099. |
| Name | Nimi | 120 characters. If the column is there, no gaps. |
| Direction | Suunta | `income` or `payment`; `tulo` or `meno` |
| Amount | Summa | Needed. 2 decimals. With a direction the amount has no sign; without one, negative amounts are payments. |
| Category | Kategoria | 120 characters |
| Notes | Muistiinpanot | 1,000 characters |

A bank statement saved as CSV usually goes through without choosing any columns.

### Cashflow Planner: planned payments

| English | Finnish | Rules |
|---|---|---|
| Name | Nimi | Needed. 120 characters. |
| Direction, Amount | Suunta, Summa | As in actual payments |
| Date | Päivä | Needed. The first date, from 2000 to 2099. |
| Repeat | Toisto | `once`, `weekly`, `monthly`, `quarterly`, `yearly`; `kerran`, `viikoittain`, `kuukausittain`, `neljännesvuosittain`, `vuosittain` |
| Every | Välein | 1 to 99, or 1 to 33 for quarters |
| Until | Päättyy | Not before the date |
| Occurrences | Kertoja | 1 to 9,999 |
| Weekend | Viikonloppu | `none`, `previous weekday`, `next weekday`; `ei siirtoa`, `edellinen arkipäivä`, `seuraava arkipäivä` |
| Category, Scenario | Kategoria, Skenaario | 120 characters |
| Notes | Muistiinpanot | 1,000 characters |

The app refuses rows with a scenario that it does not have. The toolbox cannot know them.

### Expense Calculator: expenses

| English | Finnish | Rules |
|---|---|---|
| Name | Nimi | Needed. 120 characters. |
| Category | Kategoria | 120 characters |
| Type | Tyyppi | Needed. `fixed` or `variable`; `kiinteä` or `muuttuva` |
| Amount | Summa | Needed for fixed expenses. Not negative, 2 decimals. |
| Period | Jakso | `monthly`, `quarterly`, `annual`; `kuukausittain`, `neljännesvuosittain`, `vuosittain` |
| Payment month | Maksukuukausi | 1 to 12 |
| VAT % | Alv % | 0 to 100, 4 decimals |
| Amount includes VAT | Summa sisältää alv:n | `yes` or `no`; `kyllä` or `ei` |
| Percent of revenue | Prosenttia myynnistä | Needed for variable expenses. 0 to 100, 4 decimals. |
| Included | Mukana | `yes` or `no`; `kyllä` or `ei` |
| Notes | Muistiinpanot | 2,000 characters |

The language of the file does not have to be the language of the app. One mistake refuses the whole file in the app, so
the template checks the same things before.

### Equipment Checkout: equipment

| English | Finnish | Rules |
|---|---|---|
| Asset tag | Välinetunnus | Needed. 40 characters: letters, digits, spaces and `-` `_` `.` `/` `#`. Once in a file. |
| Name | Nimi | Needed. 200 characters. |
| Category | Luokka | 100 characters |
| Serial number, Location, External reference | Sarjanumero, Säilytyspaikka, Ulkoinen viite | 200 characters |
| Condition | Kunto | New, Good, Fair, Poor, Damaged; Uusi, Hyvä, Tyydyttävä, Heikko, Vaurioitunut |
| Status | Käyttötila | In use, In maintenance, Retired; Käytössä, Huollossa, Poistettu käytöstä |
| Description, Notes | Kuvaus, Muistiinpanot | 2,000 characters |
| Inspection due, Calibration due, Warranty end | Tarkastuspäivä, Kalibrointipäivä, Takuun päättyminen | Dates |

A row whose asset tag is in the register already updates that item. Columns that are not in the file stay as they are,
but an empty cell empties the field. The `ID` column of the app's own export is not in the template. The limit of
1 MB is stricter than the app's, because the app sends the file twice, the second time encoded in a larger form.

### Equipment Checkout: borrowers

| English | Finnish | Rules |
|---|---|---|
| Name | Nimi | Needed. 200 characters. |
| Reference | Viite | 100 characters. Once in a file. |
| Group | Ryhmä | 100 characters |
| Email | Sähköposti | A plain email address |
| Active | Aktiivinen | Yes or No; Kyllä or Ei |
| Notes | Muistiinpanot | 500 characters |

The file has personal data: delete it when it is no longer needed.

## How the templates were verified

Each folder in [samples/suite-templates](../samples/suite-templates) has `source.csv`, a table such as people have, and
the files that the toolbox makes of it: `v1-en.csv` and `v1-fi.csv`. A test makes them again on every change and
compares every byte. On 31 December 2026 the same files were given to the import code of the apps, at these commits
of their `main`, and the result was checked: every row accepted, and the English and the Finnish file giving the same
data.

| App | Templates | Commit and version | Source | How |
|---|---|---|---|---|
| Mileage Tracker | journeys | [`29b5d0f`](https://github.com/JSP-IT/mileage-tracker/commit/29b5d0f), [pull request 10](https://github.com/JSP-IT/mileage-tracker/pull/10); after 0.1.1 | `CsvImport.kt`, `CsvColumn.kt`, `docs/data-formats.md` | The app's own import read the files. They are also fixtures in its tests, so it notices if it stops accepting them. |
| Stock Counter | product list | [`a728619`](https://github.com/JSP-IT/stock-counter/commit/a728619), after 0.2.1 | `ProductImport.kt`, `Csv.kt` | The import code of the app, compiled without the Android interface, read the files. |
| Price List Builder | rows | [`2be2abe`](https://github.com/JSP-IT/price-list-builder/commit/2be2abe), after 0.8.0 | `src/io/csv.ts`, `types.ts` | The import code read the files and added the rows to a list, for lists with prices without and with VAT. |
| Cashflow Planner | actual and planned payments | [`9c49a9c`](https://github.com/JSP-IT/cashflow-planner/commit/9c49a9c), after 0.6.0 | `src/io/csv.ts`, `types.ts` | The import code read the files, with the app in English and in Finnish. |
| Expense Calculator | expenses | [`4cac2c0`](https://github.com/JSP-IT/expense-calculator/commit/4cac2c0), after 0.1.1 | `io/Csv.kt`, `i18n/Formats.kt` | The import code, compiled without the interface, read the files, with the app in English and in Finnish. |
| Equipment Checkout | equipment, borrowers | [`3b609c4`](https://github.com/JSP-IT/equipment-checkout/commit/3b609c4), 0.6.0 | `internal/web/handlers_import.go`, `internal/store/imports.go`, `internal/csvio` | The server of the app got the files through its import page: the preview and the import. The records were read back from its database. |

What was not tested: the import buttons and file dialogs of the apps, and other versions than these. The largest files
that the apps accept were not tried; the toolbox refuses more rows or bytes than the documents and the code allow.

The names, words and limits in the templates are from the files in the column *Source* at the same commits.

## Apps without a template

A template is made only for an import that the app has on its `main`. On 31 December 2026 these apps had none for CSV
files:

- Customer Management, Quotation Calculator, Invoicing and Project Management have no CSV import. Business Calendar
  restores only its own backup, and Business Checklists imports only a JSON file of tasks.
- Timesheet, Staff Manager, Contract Reminder and Document Expiry Tracker write CSV files but do not import them.
  You can open those files in the toolbox like any other.

## Changing a template

The templates are in `src/CsvExcelToolbox.Core/Suite/SuiteTemplates.cs`. When an app changes its import:

1. Take the names, words and limits from the app's code and documents, not from memory.
2. If a file made with the old template is no longer accepted, or means something else, raise the version, and keep the
   identifier: presets have it. New examples get the new number, for example `v2-en.csv`.
3. Give the examples to the import code of the app again, and update the commit and the date in the table above.
