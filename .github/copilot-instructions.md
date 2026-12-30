# Instructions for developers and AI agents

CSV and Excel Toolbox is a desktop app (.NET 10, Avalonia) that cleans, merges, converts and splits CSV and Excel
files with steps that can be saved as presets, and a command-line tool (`csv-toolbox`) that runs the presets. Templates
make checked import files for other Business Suite apps. It is one of the Business Suite apps itself.

## Build and test

```bash
dotnet build CsvExcelToolbox.slnx -c Release          # warnings are errors
dotnet format CsvExcelToolbox.slnx --verify-no-changes
dotnet test --solution CsvExcelToolbox.slnx
dotnet run scripts/check-licenses.cs
```

Packages: `scripts/package.sh linux-x64 dist`. Details: [CONTRIBUTING.md](../CONTRIBUTING.md).

## Lasting rules

- **Works alone**, without the suite, a server or an account.
- **Operating modes**: standalone, offline and headless. Do not add a server, a sign-in, synchronization or a PWA
  without a decision by the maintainers.
- **No network at all.** There is no gate for outbound connections and no `ISOLATED_MODE`, because nothing connects
  anywhere. Do not add HTTP code, telemetry, update checks, or fonts or other content from the web.
- **One implementation**: formats, steps, export and presets are in `CsvExcelToolbox.Core`. The app and the tool only
  call it. The tool has no rules of its own, and `CommandLineToolTests` compares its files with the app's.
- **The tool's options, exit codes (0 done, 1 refused, 2 wrong usage) and preset format are used in people's scripts.**
  Do not change their meaning.
- **Data**: the app owns only its settings and presets. The files belong to the user: never replace one without
  asking (in the tool: `--overwrite`, and never a file being read).
- **Safety**: never run formulas or macros, keep the formula protection of CSV files, give every regular expression a
  time limit, and validate presets strictly.
- **Streaming**: work row by row; do not load whole files into memory.
- **Integrations are optional** and never advertised before they exist. The only ones are the templates, which make
  files one way. A possible new one would send data one way with stable ids, never share a database or synchronize
  both ways.
- **Templates follow the apps**: a template exists only for an import that is on the `main` of the app. Take every name,
  word and limit from the app's import code and documents, never from memory. Give the examples to the app's own
  import code and record the commit in [docs/suite-templates.md](../docs/suite-templates.md). When the output changes,
  raise the version of the template and keep its identifier, because presets and scripts have it.
- **A template never guesses**: a value with two meanings (`1,234`, `7/2/2026`) is a mistake for the user to settle, and
  no row is left out without the user's choice.
- **Texts** in English and Finnish, always both, in `src/CsvExcelToolbox.Core/Localization/Strings.cs`.
- **Accessibility**: everything works with the keyboard, controls have names, and nothing is told by colour alone.
  Check the light and dark themes.

## In the same change

- Tests for the changed behaviour, and a line under *Unreleased* in [CHANGELOG.md](../CHANGELOG.md).
- When a mode or an integration changes: the README sections *Operating Modes and Deployment Options* and
  *Integrations with other JSP-IT applications* with their tables, and the suite's registry (`internal/modules` in
  [jsp-business-suite](https://github.com/JSP-IT/jsp-business-suite)).
- Commit messages are plain English sentences, with no `Co-authored-by` or AI attribution lines.

## Rules of the whole suite

- [New app checklist](https://github.com/JSP-IT/jsp-business-suite/blob/main/docs/new-app-checklist.md)
- [Operating modes](https://github.com/JSP-IT/jsp-business-suite/blob/main/docs/operating-modes.md)
- [Data ownership](https://github.com/JSP-IT/jsp-business-suite/blob/main/docs/data-ownership.md)
- [Integration contract](https://github.com/JSP-IT/jsp-business-suite/blob/main/docs/integration.md)
