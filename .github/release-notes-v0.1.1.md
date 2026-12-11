CSV and Excel Toolbox 0.1.1 is a security update: the packages now include the .NET 10.0.16 runtime. Everyone using 0.1.0 should update.

## Security

- **.NET 10.0.16 runtime**: fixes a denial of service vulnerability in .NET 10.0.15 and earlier ([GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg), CVE-2026-128145). A crafted JSON file, such as a preset received from someone else, could make the application hang or use excessive memory.

No other changes. Presets, settings and files work as before.

## Downloads

| System | Package |
|---|---|
| Windows 10 and 11 (x64) | `csv-excel-toolbox-v0.1.1-win-x64.zip` |
| macOS 14 or later, Apple Silicon | `csv-excel-toolbox-v0.1.1-osx-arm64.zip` |
| macOS 14 or later, Intel | `csv-excel-toolbox-v0.1.1-osx-x64.zip` |
| Linux x64 | `csv-excel-toolbox-v0.1.1-linux-x64.tar.gz` |

The packages are self-contained (the .NET runtime is included). Check them against `SHA256SUMS`. They are not signed with a code-signing certificate: see the README for how to open the app on Windows and macOS the first time.

See the [changelog](https://github.com/JSP-IT/csv-excel-toolbox/blob/main/CHANGELOG.md) for details.
