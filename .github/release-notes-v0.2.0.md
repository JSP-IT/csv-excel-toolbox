CSV and Excel Toolbox 0.2.0 adds a command-line tool, so that a saved preset can be run on files without opening the app. The app itself works as before.

## Added

- **`csv-toolbox`** in every package, beside the app: it runs a preset on one or more files from a script, a scheduled task or a server without a desktop. It reads, merges, splits and writes files as the app does.
- Messages and `--help` in Finnish and English, and exit codes for scripts.
- Files being read are never replaced, and other existing files only with `--overwrite`.

An example: `./csv-toolbox --preset clean-customers.json --output clean.csv customers.csv`. See [Running presets without a window](https://github.com/JSP-IT/csv-excel-toolbox#running-presets-without-a-window).

## Fixed

- The README gives the right folder of settings and presets on macOS, and the licence notices the version of Avalonia that is in the packages.

Presets, settings and files work as before. The packages are larger, because the tool has its own .NET runtime.

## Downloads

| System | Package |
|---|---|
| Windows 10 and 11 (x64) | `csv-excel-toolbox-v0.2.0-win-x64.zip` |
| macOS 14 or later, Apple Silicon | `csv-excel-toolbox-v0.2.0-osx-arm64.zip` |
| macOS 14 or later, Intel | `csv-excel-toolbox-v0.2.0-osx-x64.zip` |
| Linux x64 | `csv-excel-toolbox-v0.2.0-linux-x64.tar.gz` |

The packages are self-contained (the .NET runtime is included). Check them against `SHA256SUMS`. They are not signed with a code-signing certificate: see the README for how to open the app on Windows and macOS the first time.

See the [changelog](https://github.com/JSP-IT/csv-excel-toolbox/blob/main/CHANGELOG.md) for details.
