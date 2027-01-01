# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [0.3.0] - 2027-01-01

### Added

- Business Suite templates: a step that makes an import file for another app. There are eight: journeys for Mileage
  Tracker, a product list for Stock Counter, rows for Price List Builder, actual and planned payments for Cashflow
  Planner, expenses for Expense Calculator, and equipment and borrowers for Equipment Checkout. Columns are found by
  their Finnish and English names or chosen by hand, and dates, numbers, codes and words are written the way the app
  reads them.
- Every row is checked against the limits of the app before anything is written. The mistakes are shown with the row,
  the column and the value, and can be saved to a file. Rows with mistakes are left out only when you choose so.
- `csv-toolbox` has the options `--template`, `--template-language` and `--report`. `--preset` is no longer needed when a
  template is given. A preset may also have a template, and then version 0.2.0 and older cannot open it.
- The columns and limits of each template, and how it was tested with the app, are in `docs/suite-templates.md`. Examples
  are in `samples/suite-templates`.

## [0.2.0] - 2026-12-26

### Added

- Command-line tool `csv-toolbox` in the packages: runs a preset on files without a window, for example from a
  scheduled task or on a server. It reads, merges, splits and writes files as the app does, has messages and
  `--help` in Finnish and English, and exit codes for scripts. Files being read are never replaced, and other
  existing files only with `--overwrite`. The packages are larger, because the tool has its own .NET runtime.
- The README tells which operating modes there are and how the app works with other JSP-IT apps.

### Fixed

- The README gives the right folder of settings and presets on macOS: `~/Library/Application Support/CsvExcelToolbox`.
- The licence notices give the version of Avalonia that is in the packages (12.2.2).

## [0.1.2] - 2026-12-13

### Changed

- System.IO.Hashing 11.0.1 (was 11.0.0), used to find duplicate rows. No visible changes.

## [0.1.1] - 2026-12-11

### Security

- The packages include the .NET 10.0.16 runtime, which fixes two denial of service vulnerabilities in .NET 10.0.15
  and earlier ([GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg),
  CVE-2026-128145): a crafted JSON file, such as an imported preset, could make the application hang or use
  excessive memory. The build pins the .NET SDK to 10.0.405 or later in `global.json`.

## [0.1.0] - 2026-12-06

### Added

- Desktop application for Windows, macOS and Linux (.NET 10, Avalonia 12) with a Finnish and English interface and
  light, dark and system themes.
- Opening CSV, TSV and text files with automatic delimiter and encoding detection, and Excel workbooks (`.xlsx`,
  `.xlsm`) sheet by sheet, from a dialog, by drag and drop or from the command line.
- Merging several files by column name, optionally with a column naming the source file.
- Steps: trim spaces, find and replace (also with regular expressions), remove empty rows and columns, remove
  duplicates, rename, reorder and remove columns, filter rows and sort (on disk for large data).
- Live preview of the result and the original.
- Export as CSV (delimiter, encoding, line endings, formula injection protection) or XLSX, as one file or split by
  row count or by the values of a column. Replacing existing files and opened files is confirmed.
- Presets: save, apply, delete, import and export the steps as validated JSON files.
- Sample files and a sample preset.
- Self-contained packages for Windows x64, Linux x64 and macOS (Intel and Apple Silicon) with SHA-256 checksums.

[Unreleased]: https://github.com/JSP-IT/csv-excel-toolbox/compare/v0.3.0...HEAD
[0.3.0]: https://github.com/JSP-IT/csv-excel-toolbox/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/JSP-IT/csv-excel-toolbox/compare/v0.1.2...v0.2.0
[0.1.2]: https://github.com/JSP-IT/csv-excel-toolbox/compare/v0.1.1...v0.1.2
[0.1.1]: https://github.com/JSP-IT/csv-excel-toolbox/compare/v0.1.0...v0.1.1
[0.1.0]: https://github.com/JSP-IT/csv-excel-toolbox/releases/tag/v0.1.0
