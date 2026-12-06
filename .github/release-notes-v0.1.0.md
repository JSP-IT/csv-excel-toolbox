First release of CSV and Excel Toolbox, a desktop application for cleaning, merging, converting and splitting CSV files and Excel workbooks on Windows, macOS and Linux.

## Highlights

- Open CSV, TSV and text files (delimiter and encoding detected automatically) and Excel workbooks (`.xlsx`, `.xlsm`), from a dialog, by drag and drop or from the command line.
- Merge several files into one table by column name, optionally with a column naming the source file.
- Build a list of steps with a live preview: trim spaces, find and replace (also with regular expressions), remove empty rows and columns, remove duplicates, rename, reorder and remove columns, filter rows and sort.
- Export as CSV (delimiter, encoding, line endings) or XLSX, as one file or split every N rows or by the values of a column.
- Save the steps as presets, apply them to new files, and share them as JSON files.
- Finnish and English interface; light, dark and system themes.
- Sample files and a sample preset to try everything.

## Safety

- Everything stays on your computer: no network connections, no telemetry.
- Formulas in workbooks are never calculated and macros never run; CSV exports are protected against formula injection.
- Nothing is saved until you export, and replacing an existing or opened file always asks first.

## Downloads

| System | Package |
|---|---|
| Windows 10 and 11 (x64) | `csv-excel-toolbox-v0.1.0-win-x64.zip` |
| macOS 14 or later, Apple Silicon | `csv-excel-toolbox-v0.1.0-osx-arm64.zip` |
| macOS 14 or later, Intel | `csv-excel-toolbox-v0.1.0-osx-x64.zip` |
| Linux x64 | `csv-excel-toolbox-v0.1.0-linux-x64.tar.gz` |

The packages are self-contained (the .NET runtime is included). Check them against `SHA256SUMS`. They are not signed with a code-signing certificate: see the README for how to open the app on Windows and macOS the first time.

See the [README](https://github.com/JSP-IT/csv-excel-toolbox#readme) for usage and the [changelog](https://github.com/JSP-IT/csv-excel-toolbox/blob/main/CHANGELOG.md) for details.
