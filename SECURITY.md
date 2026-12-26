# Security policy

## Reporting a vulnerability

Please **do not open a public issue** for security problems. Report them privately through GitHub's
[private vulnerability reporting](https://github.com/JSP-IT/csv-excel-toolbox/security/advisories/new) for this
repository. Include the affected version, your operating system, a description and, if possible, a file and steps
to reproduce.

We aim to acknowledge reports within 5 business days and will agree on a fix and disclosure timeline with you.

## Supported versions

| Version | Supported |
| --- | --- |
| 0.2.x | Yes |
| 0.1.x | No: update to 0.2.x |

## Scope

CSV and Excel Toolbox is a single-user desktop application without network features. Of particular interest:
crashes, hangs or memory exhaustion caused by a crafted CSV, workbook or preset file; formula injection through
exports; files written or replaced outside what the user chose; and anything that would run code from an opened
file.

## How the application protects you

- **Local only:** no network connections and no telemetry.
- **Workbooks:** formulas are never calculated and macros are never read or run; the values Excel saved are used.
  Workbooks are read as a stream, cell by cell, with a limit on the size of each part.
- **CSV files:** read as a stream with limits on the size of a row and the number of columns; broken quotes are
  reported instead of swallowing the rest of the file.
- **Exports:** CSV cells that a spreadsheet would run as a formula (starting with `=`, `+`, `-`, `@`, tab or
  carriage return, except plain numbers) are prefixed with an apostrophe unless you turn this off; XLSX text is
  always written as text. Files are written to a temporary file and moved into place only when complete; replacing
  an existing file, and especially an opened source file, needs confirmation.
- **Presets:** imported JSON is validated strictly (known step types only, length and count limits, valid regular
  expressions), and regular expressions run with a one-second limit per cell.
- **Packages:** release packages are built by GitHub Actions from the tagged source and published with SHA-256
  checksums. Dependencies are locked and checked for known vulnerabilities and licences in CI.

## Recommendations

- Verify downloaded packages against `SHA256SUMS`.
- Keep the formula injection protection on when the export will be opened in a spreadsheet program.
- Exported files are not encrypted. Protect confidential exports like any other file.

## Known limitations

- The packages are not signed with a code-signing certificate in v0.2.0 (the macOS bundle has an ad hoc signature).
- Sorting large data writes temporary files to the system temporary folder; they are deleted afterwards.
