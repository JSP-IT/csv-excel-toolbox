CSV and Excel Toolbox 0.3.0 makes ready import files for six other JSP-IT apps.

## Added

- Business Suite templates: a step that makes an import file for another app. There are eight: journeys for Mileage Tracker, a product list for Stock Counter, rows for Price List Builder, actual and planned payments for Cashflow Planner, expenses for Expense Calculator, and equipment and borrowers for Equipment Checkout. Columns are found by their Finnish and English names or chosen by hand, and dates, numbers, codes and words are written the way the app reads them.
- Every row is checked against the limits of the app before anything is written. The mistakes are shown with the row, the column and the value, and can be saved to a file. Rows with mistakes are left out only when you choose so.
- `csv-toolbox` has the options `--template`, `--template-language` and `--report`. `--preset` is no longer needed when a template is given. A preset may also have a template, and then version 0.2.0 and older cannot open it.
- The columns and limits of each template, and how it was tested with the app, are in `docs/suite-templates.md`. Examples are in `samples/suite-templates`.

## Downloads

| System | Package |
|---|---|
| Windows 10 and 11 (x64) | `csv-excel-toolbox-v0.3.0-win-x64.zip` |
| macOS 14 or later, Apple Silicon | `csv-excel-toolbox-v0.3.0-osx-arm64.zip` |
| macOS 14 or later, Intel | `csv-excel-toolbox-v0.3.0-osx-x64.zip` |
| Linux x64 | `csv-excel-toolbox-v0.3.0-linux-x64.tar.gz` |

The packages are self-contained (the .NET runtime is included). Check them against `SHA256SUMS`. They are not signed with a code-signing certificate: see the README for how to open the app on Windows and macOS the first time.

See the [changelog](https://github.com/JSP-IT/csv-excel-toolbox/blob/main/CHANGELOG.md) for details.
