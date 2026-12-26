# CSV and Excel Toolbox

[![CI](https://github.com/JSP-IT/csv-excel-toolbox/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/JSP-IT/csv-excel-toolbox/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/JSP-IT/csv-excel-toolbox)](https://github.com/JSP-IT/csv-excel-toolbox/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4.svg)](https://dotnet.microsoft.com/)
[![Platforms](https://img.shields.io/badge/platforms-Windows%20%7C%20macOS%20%7C%20Linux-lightgrey.svg)](#installation)

> **Part of [JSP-IT Business Suite](https://github.com/JSP-IT/jsp-business-suite)**: JSP-IT business apps as one self-hosted suite, with single sign-on, a shared dashboard and one Docker Compose setup. People install CSV and Excel Toolbox from the suite dashboard's download page, and it also works on its own, as described below.

A desktop application for **cleaning, merging, converting and splitting CSV files and Excel workbooks** on Windows,
macOS and Linux. Open one or more files, build a list of steps (trim spaces, find and replace, remove empty rows and
duplicates, rename and reorder columns, filter, sort), see the result immediately, and export it as **CSV** or
**XLSX**: one file, or split into several. Save the steps as a **preset** and run them again on next month's file.
The interface is available in **Finnish and English**, in light and dark themes.

Everything happens on your computer. The files are only read; nothing is saved until you export, and an original
file is never replaced without asking. No accounts, cloud services or telemetry.

![Cleaning a customer list: four steps, the result table and the export settings](docs/screenshots/clean-customers.png)

> **Status: v0.1.2.** Maintenance update of the first release. See the [changelog](CHANGELOG.md).

## Contents

- [Features](#features)
- [Screenshots](#screenshots)
- [Installation](#installation)
- [Usage](#usage)
- [Examples](#examples)
- [Running presets without a window](#running-presets-without-a-window)
- [Operating Modes and Deployment Options](#operating-modes-and-deployment-options)
- [Integrations with other JSP-IT applications](#integrations-with-other-jsp-it-applications)
- [Supported files and limits](#supported-files-and-limits)
- [Data, privacy and security](#data-privacy-and-security)
- [Building from source](#building-from-source)
- [Architecture](#architecture)
- [License](#license)

## Features

- **Open CSV, TSV and Excel files** (`.csv`, `.tsv`, `.txt`, `.xlsx`, `.xlsm`) from a dialog, by drag and drop or
  from the command line. The delimiter and the encoding of text files are detected automatically and can be changed;
  for workbooks, choose the sheet.
- **Merge** several files into one table. Columns are matched by name, so files with a different column order or
  extra columns still line up. Optionally add a column with the name of the file each row came from.
- **Steps**, applied in order and shown as you build them:
  - **Trim spaces** at the start and end of cells, and optionally repeated spaces inside them.
  - **Find and replace** in the whole cell or anywhere in it, with or without case, or with a regular expression
    (`$1` in the replacement).
  - **Remove empty rows** and **remove empty columns**.
  - **Remove duplicates** compared on all or chosen columns, optionally ignoring case and surrounding spaces. The
    first row of each set is kept.
  - **Rename, reorder and remove columns.**
  - **Filter rows**: equals, contains, starts or ends with, is empty, greater or less than (numbers as numbers and
    dates as dates), or matches a regular expression.
  - **Sort** by one or more columns, automatically as numbers, dates or text, ascending or descending. Large files
    are sorted on disk.
  - Steps can be switched off, moved and removed. A step that no longer fits (for example a missing column) shows
    what is wrong instead of failing silently.
- **Preview** of the result and the original side by side (the first 1 000 rows), with row and column counts of
  the full result.
- **Export as CSV** with a chosen delimiter, encoding (UTF-8 with or without BOM, UTF-16, Windows-1252, ISO-8859-15)
  and line endings, or **as an XLSX workbook** with a sheet name and numbers written as numbers.
- **Split the export** into a new file every N rows, or one file per value of a column (for example one file per
  region).
- **Presets**: save the steps under a name, apply them to other files, and import or export them as JSON files to
  share with colleagues.
- **Command-line tool** (from the next release): run a saved preset on files from a script or a scheduled task, see
  [Running presets without a window](#running-presets-without-a-window).
- **Safe by default**: protection against spreadsheet formula injection in CSV exports, formulas and macros in
  workbooks are never run, and replacing an existing file, or one of the opened files, is always confirmed.
- **Finnish and English** interface; **light, dark and system** themes.
- **Sample files** in [samples/](samples): a messy customer list, two years of sales with different column orders,
  a workbook with formulas and dates, and a [preset](samples/presets/clean-customers.json) for the customer list.
  The sales files and the workbook also have Finnish twins with the same rows, codes and prices
  ([sales-2025-fi.csv](samples/sales-2025-fi.csv), [sales-2026-fi.csv](samples/sales-2026-fi.csv),
  [products-fi.xlsx](samples/products-fi.xlsx)).

## Screenshots

| | |
|---|---|
| ![Two sales files merged with a file name column, sorted by date, exported to XLSX split by region; Finnish interface](docs/screenshots/merge-split-fi.png) | ![An Excel workbook filtered and with columns renamed, dark theme, with a note about formulas](docs/screenshots/workbook-dark.png) |
| Merging two files and splitting the export (Finnish) | A workbook in the dark theme |
| ![The start view: drop files or open them](docs/screenshots/start.png) | ![Cleaning a customer list](docs/screenshots/clean-customers.png) |
| Start | Cleaning a customer list |

## Installation

Download the package for your system from [Releases](https://github.com/JSP-IT/csv-excel-toolbox/releases) and check
it against `SHA256SUMS`. The packages include the .NET runtime; nothing else needs to be installed.

| System | Package | How to start |
|---|---|---|
| Windows 10 and 11 (x64) | `csv-excel-toolbox-v0.1.2-win-x64.zip` | Extract the folder and run `CsvExcelToolbox.exe` |
| macOS 14 or later, Apple Silicon | `csv-excel-toolbox-v0.1.2-osx-arm64.zip` | Extract and move *CSV and Excel Toolbox* to Applications |
| macOS 14 or later, Intel | `csv-excel-toolbox-v0.1.2-osx-x64.zip` | Extract and move *CSV and Excel Toolbox* to Applications |
| Linux x64 | `csv-excel-toolbox-v0.1.2-linux-x64.tar.gz` | `tar -xzf csv-excel-toolbox-v0.1.2-linux-x64.tar.gz` and run `CsvExcelToolbox` in the folder |

You can also open files directly: `CsvExcelToolbox sales.csv prices.xlsx`.

The packages are not code-signed by a certificate in v0.1.2:

- **Windows** SmartScreen may warn about an unknown publisher: choose *More info → Run anyway*.
- **macOS** blocks apps from unidentified developers on first launch. Try to open the app once, then choose
  *System Settings → Privacy & Security → Open Anyway*. If macOS says the app is damaged, the download was
  quarantined; remove the mark with `xattr -dr com.apple.quarantine "/Applications/CSV and Excel Toolbox.app"`.
- **Linux** needs an X11 or XWayland desktop. Minimal installations may need the packages `libice6`, `libsm6` and
  `libfontconfig1` (Debian and Ubuntu names).

## Usage

1. **Open files** (*Open files…* or drag them onto the window). Check the delimiter, encoding and header row of each
   CSV file, or the sheet of a workbook. Several files are merged by column name.
2. **Add steps** from *Add a step*. Select a step to edit it; the *Result* tab updates as you type, and the
   *Original* tab shows the data before the steps.
3. **Export** (*Export…*): choose CSV or XLSX and the options, and whether to write one file or split it. The
   *Notes* panel lists anything worth knowing, such as rows with broken quotes, characters the chosen encoding
   cannot represent, or cells that had formulas.
4. **Save the steps as a preset** (*Presets → Save steps as a preset…*) to use them again; *Presets → Import a preset
   file…* adds a preset from someone else.

## Examples

**Clean a customer list.** Open [samples/customers.csv](samples/customers.csv) (semicolons, Finnish column names)
and apply the preset [clean-customers.json](samples/presets/clean-customers.json): spaces are trimmed, the empty row
disappears, "ANNA.VIRTANEN@example.com" is recognised as a duplicate of "anna.virtanen@example.com", and the biggest
buyers come first, sorting "2 015,00" above "1 250,50" as numbers. Export as CSV: the cell
`=HYPERLINK(...)` is written as `'=HYPERLINK(...)`, so a spreadsheet shows it as text instead of running it.

**Combine two years of sales and split by region.** Open [sales-2025.csv](samples/sales-2025.csv) and
[sales-2026.csv](samples/sales-2026.csv) together. The 2026 file has its columns in another order; they are matched
by name. Tick *Add a column with the file name*, add *Sort* by *Date*, choose *Excel workbook*, *One file per value of
a column* and *Region*, and export to `sales.xlsx`: you get `sales_East.xlsx`, `sales_North.xlsx` and so on.

**Convert a workbook to CSV.** Open [products.xlsx](samples/products.xlsx), choose the sheet, filter *In stock* greater
than 0, rename or drop columns and export as CSV in the encoding your other system expects. Formula cells give the
values Excel saved; dates are written as ISO dates (2026-03-01).

## Running presets without a window

From the next release, the package has a command-line tool, `csv-toolbox` (`csv-toolbox.exe` on Windows), beside the
app. It runs a preset on files with the same code as the app, so the same preset, files and settings give the same
result. Use it for work that repeats: a nightly file from another system, or a server without a desktop.

```bash
# Clean a Finnish customer list with a preset file
./csv-toolbox --preset samples/presets/clean-customers.json --output clean.csv --culture fi-FI samples/customers.csv

# Combine the sales files, sort them with a preset saved in the app, and write one workbook for each region
./csv-toolbox --preset "Sales by date" --output sales.xlsx --source-column "Source file" --split-column Region samples/sales-202?.csv
```

- `--preset` is a preset file, or the name of a preset saved in the app by the same user.
- The ending of `--output` decides the format: `.csv` or `.xlsx`. As in the app, CSV files get commas, UTF-8 with BOM
  and protection against formulas unless you choose another delimiter or encoding.
- A preset has only the steps. The delimiter, the sheet, the output format and splitting are options of the tool.
- `--culture` tells how numbers and dates are written in the data, for example `fi-FI` for `1 250,50`. Without it the
  tool uses the settings of the computer, as the app does. Give it in scheduled tasks and on servers, where the
  settings are often others than your own.
- Files that are read are never replaced. Other existing files are replaced only with `--overwrite`.
- The result goes to the standard output, and errors and notes to the standard error, in Finnish or English
  (`--lang fi` or `--lang en`). `csv-toolbox --help` shows every option.

| Exit code | Meaning |
|---|---|
| 0 | Done: the files were written |
| 1 | A file, the preset or the data was refused, or a file could not be read or written. Files are not left half-written. |
| 2 | Wrong options |

On macOS, allow the tool once with `xattr -d com.apple.quarantine csv-toolbox` in the extracted folder. On Linux it
needs the ICU library (`libicu`), which desktops have and small server installations may not.

## Operating Modes and Deployment Options

CSV and Excel Toolbox works on its own on one computer, without JSP-IT Business Suite, a server or an account. That is
the default and the way everyone uses it.

| Mode | Support | In this app |
|---|---|---|
| Standalone | Supported | The default. Extract the package and start the app. |
| Server | Not supported | One person works with files on their own computer; there is nothing to share through a server. |
| Local | Not applicable | Meant for apps that run in a browser. This is a desktop app; see Offline. |
| Offline | Supported | Needs no network at all after the package has been downloaded. |
| Isolated | Not applicable | A setting for servers. This app never opens a network connection, so there is nothing to turn off. |
| Headless | Supported **from the next release** | `csv-toolbox` runs saved presets from a script, also without a desktop. |
| Suite-integrated | Partially supported | Installed from the download page of the suite's dashboard. There is no shared sign-in and no data connection. |

| | |
|---|---|
| Needs a server | No |
| Internet and local network | Not needed. Your files may be on a network drive like any other files. |
| Sign-in | None |
| Where the data is | In your own CSV and Excel files, where you keep them |
| Data this app owns | Only its settings and presets |
| Synchronization | None. Copy a preset file to share it. |
| Backup and restore | Back up your files as usual. Save presets to files, or copy the folder in [Data, privacy and security](#data-privacy-and-security). |

### When something is not available

- **No internet**: no effect.
- **The suite's dashboard is away**: no effect; only the download page is there.
- **A network drive disappears while exporting**: the app or the tool says that the file could not be read or written.
  An export gets its final name only when it is complete.

### Examples

- **On your own computer**: open last month's files, build the steps once, save them as a preset, and apply it again
  next month.
- **In a scheduled task**: export the preset from the app to a file, and let the task run
  `csv-toolbox --preset report.json --output report.xlsx --overwrite --culture fi-FI export.csv` every night. Check the
  exit code, and keep the messages for the case that a file is refused.
- **In a closed network**: copy the package and `SHA256SUMS` in on a USB drive. Nothing is downloaded when the app is
  used.

**Limits**: one person at a time; export settings are not part of a preset; see also
[Supported files and limits](#supported-files-and-limits). How the modes work in the whole suite:
[operating modes](https://github.com/JSP-IT/jsp-business-suite/blob/main/docs/operating-modes.md).

## Integrations with other JSP-IT applications

There are none, and none are needed: the app connects to no other application, and has no sign-in, roles or settings
for it. JSP-IT Business Suite offers the app only for download.

It can open the CSV files that you export from other apps, like any CSV file, and you can import its results where an
app accepts them. No app has a special format for it, so check the column names that the receiving app expects.
Each app owns its own data; this one only reads the files you choose and writes new ones.

How the apps of the suite work together:
[app connections](https://github.com/JSP-IT/jsp-business-suite/blob/main/docs/app-connections.md).

## Supported files and limits

| | |
|---|---|
| CSV, TSV, TXT | Any single-character delimiter (`,` `;` tab `\|` detected automatically). Quoted fields with delimiters, quotes and line breaks (RFC 4180). Rows with broken quotes are read as well as possible and reported with their line numbers. |
| Encodings | Detected: UTF-8 (with or without BOM), UTF-16 LE/BE; Windows-1252 and ISO-8859-1/15 can be chosen. |
| Excel | `.xlsx` and `.xlsm` workbooks, read cell by cell. Formulas are not calculated: the value Excel saved is used. Macros are never read or run. Dates are converted to ISO 8601. Legacy `.xls` files are not supported: save them as `.xlsx` first. |
| Size | Files are streamed, not loaded into memory: millions of rows work. Sorting uses temporary files on disk for large data; removing duplicates keeps a 16-byte fingerprint per distinct row. |
| Limits | 16 384 columns, 16 MB per CSV row, 1 048 576 rows per Excel sheet (split larger exports), 32 767 characters per Excel cell (longer text is shortened and reported), 500 files per split export. |

Known limitations: exported workbooks have no formatting (fonts, widths, colours); cell formats other than dates and
numbers are not kept; there is no undo for an export (the original is kept unless you confirm replacing it).

## Data, privacy and security

- The app makes **no network connections** and has **no telemetry**. Files are read only from where you open them
  and written only where you export them.
- Settings (language, theme) and presets are stored in your user profile:
  - Windows: `%APPDATA%\CsvExcelToolbox`
  - macOS: `~/Library/Application Support/CsvExcelToolbox`
  - Linux: `~/.config/CsvExcelToolbox` (or under `$XDG_CONFIG_HOME`)
- Exports are first written to a temporary file next to the target and moved into place only when complete, so a
  failure never leaves a half-written file behind.
- Preset files are validated strictly when imported: unknown step types, invalid or overlong values and oversized
  files are refused, and every regular expression runs with a time limit, so a preset from someone else cannot hang
  or break the app.

See [SECURITY.md](SECURITY.md) for how to report a vulnerability.

## Building from source

Requirements: the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet run --project src/CsvExcelToolbox.App                 # start the app
dotnet run --project src/CsvExcelToolbox.Cli -- --help       # the command-line tool
dotnet test --solution CsvExcelToolbox.slnx                  # unit, file-format and UI tests (headless)
dotnet run scripts/check-licenses.cs                         # licence check of all NuGet packages
CSV_TOOLBOX_SCREENSHOTS=docs/screenshots dotnet test --project tests/CsvExcelToolbox.App.Tests   # README screenshots, Finnish versions in docs/screenshots/fi
scripts/package.sh win-x64 dist                              # self-contained package (win-x64, linux-x64, osx-x64, osx-arm64)
```

macOS packages must be built on a Mac so that the app bundle can be signed (ad hoc).

## Architecture

```mermaid
flowchart LR
  UI[Avalonia UI<br/>views, view models] --> VM[MainViewModel]
  VM --> P[Pipeline<br/>steps]
  P --> S[Sources<br/>CSV, XLSX, merged]
  P --> E[Exporter<br/>CSV, XLSX, split]
  VM --> PR[Presets<br/>JSON]
  CLI[csv-toolbox<br/>command line] --> P
  CLI --> PR
  S --> CH[CsvHelper]
  S --> OX[Open XML SDK]
```

- **.NET 10** and **Avalonia 12** (Fluent theme, Inter font) for the cross-platform desktop UI, with
  **CommunityToolkit.Mvvm** view models.
- `CsvExcelToolbox.Core` has no UI code:
  - `Formats/`: CSV reading and writing with CsvHelper, encoding and delimiter detection, streaming XLSX reading
    with the Open XML SDK, and a streaming XLSX writer.
  - `Transforms/`: steps as plain records (so presets are just JSON), the pipeline that runs them lazily row by
    row, and the on-disk sorter.
  - `Export/`: writing to temporary files, splitting and the confirmed replace.
  - `Presets/`: strict JSON validation and the preset folder.
  - `Localization/`: the texts of both programs (`Strings.cs`, English and Finnish with the same keys, checked by a
    test).
- `CsvExcelToolbox.App`: views, view models and dialogs.
- `CsvExcelToolbox.Cli`: the command-line tool `csv-toolbox`. It only reads the options and calls the core library;
  tests compare its files with those the app writes.
- Tests use xUnit v3; the UI tests run the real windows in Avalonia's headless platform and render the screenshots.

```
csv-excel-toolbox/
├── src/CsvExcelToolbox.Core/    formats, steps, export, presets
├── src/CsvExcelToolbox.App/     the desktop application
├── src/CsvExcelToolbox.Cli/     the command-line tool
├── tests/                       core tests and headless UI tests
├── samples/                     example files and a preset
├── packaging/macos/             Info.plist and icon of the app bundle
├── scripts/                     packaging and licence check
└── docs/                        screenshots and dependency licences
```

Contributions are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md).

## License

[MIT](LICENSE). The libraries shipped with the app use the MIT, Apache 2.0 and BSD 3-Clause licences, and the Inter
font the SIL Open Font License; see [docs/dependency-licenses.md](docs/dependency-licenses.md) and
[THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
