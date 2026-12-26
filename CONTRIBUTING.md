# Contributing

Thank you for helping to improve CSV and Excel Toolbox. Bug reports, translations, documentation and code are all
welcome.

## Reporting issues

- Search the existing issues first.
- For bugs, describe what you did, what you expected and what happened, and include the version and operating
  system. If a file is read or written wrongly, attach a small example file that shows the problem, with any
  personal or confidential data removed.
- Report security problems privately as described in [SECURITY.md](SECURITY.md), not in public issues.

## Development setup

Requirements: the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet run --project src/CsvExcelToolbox.App -- samples/customers.csv
```

## Before you open a pull request

```bash
dotnet build CsvExcelToolbox.slnx -c Release          # warnings are errors
dotnet format CsvExcelToolbox.slnx --verify-no-changes
dotnet test --solution CsvExcelToolbox.slnx
dotnet run scripts/check-licenses.cs
```

CI runs the same on Linux, Windows and macOS and builds the packages for all platforms. If you change the user
interface, render the screenshots and include the updated images:

```bash
CSV_TOOLBOX_SCREENSHOTS="$PWD/docs/screenshots" dotnet test --project tests/CsvExcelToolbox.App.Tests \
  --filter-class CsvExcelToolbox.App.Tests.Screenshots
```

The same run renders Finnish versions of the English screenshots, with the same files and steps, into
`docs/screenshots/fi` under the same file names.

## Guidelines

The lasting rules of the app, for people and for AI agents, are in
[.github/copilot-instructions.md](.github/copilot-instructions.md); [AGENTS.md](AGENTS.md) points to the same file.

- **Small, focused pull requests** with a clear description of the change and why it is needed.
- **Tests:** add or update tests with every behaviour change. File-format code needs tests with awkward input
  (quotes, line breaks, encodings, empty cells, very long values).
- **Core and UI:** keep file formats, steps and export in `CsvExcelToolbox.Core` without UI code, so
  that the app and the command-line tool give the same result. A new step is a
  record in `Transforms/Steps.cs`, registered for JSON in `Step.cs`, validated in `PresetSerializer`, and gets a
  view model and an editor in the app.
- **Streaming:** steps and formats work row by row; do not load whole files into memory. A step that must see all
  rows (like sorting) needs a bounded-memory approach.
- **Safety:** never evaluate formulas or run macros from workbooks, keep the formula injection protection of CSV
  exports, give every regular expression a timeout, and never replace a file without the user's confirmation.
- **Translations:** every user-visible text goes into both dictionaries in
  `src/CsvExcelToolbox.Core/Localization/Strings.cs` with the same key; a test fails if a key is missing.
- **Dependencies:** avoid new dependencies where possible. New packages must have a permissive licence
  (`dotnet run scripts/check-licenses.cs`); update [docs/dependency-licenses.md](docs/dependency-licenses.md) and
  `THIRD-PARTY-NOTICES.txt`. Package versions are locked (`packages.lock.json`).
- **Changelog:** add a line under *Unreleased* in [CHANGELOG.md](CHANGELOG.md).

## License

By contributing you agree that your contributions are licensed under the [MIT License](LICENSE).
