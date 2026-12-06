# Dependency licences

CSV and Excel Toolbox is released under the [MIT License](../LICENSE). Every NuGet package is checked in CI by
`dotnet run scripts/check-licenses.cs` against an allow-list of permissive licences (MIT, Apache-2.0, BSD-2-Clause,
BSD-3-Clause, ISC, MS-PL). Packages that ship their licence as a file were read and are pinned by the file's SHA-256
hash. The full licence texts of everything in the release packages are in
[THIRD-PARTY-NOTICES.txt](../THIRD-PARTY-NOTICES.txt), which is included in every package.

## Shipped with the application

| Component | Version | Licence | Used for |
|---|---|---|---|
| .NET runtime | 10 | MIT | Runtime, included in the self-contained packages |
| Avalonia (Avalonia, Desktop, Themes.Fluent, Skia, HarfBuzz, Win32, X11, Native, FreeDesktop, …) | 12.2.1 | MIT | User interface |
| Avalonia.Angle.Windows.Natives (ANGLE) | 2.1 | BSD-3-Clause | Graphics on Windows |
| Avalonia.Fonts.Inter | 12.2.1 | MIT; the Inter font: SIL Open Font License 1.1 | Font |
| SkiaSharp, HarfBuzzSharp and their native assets | 3.119 / 8.3 | MIT (native libraries: notices in THIRD-PARTY-NOTICES.txt) | Rendering and text shaping |
| MicroCom.Runtime, Tmds.DBus.Protocol | 0.11 / 0.94 | MIT | Avalonia platform integration |
| CommunityToolkit.Mvvm | 8.4.2 | MIT | View models |
| CsvHelper | 34.1.0 | MS-PL OR Apache-2.0 (used under Apache-2.0) | Reading and writing CSV |
| DocumentFormat.OpenXml, DocumentFormat.OpenXml.Framework | 3.5.1 | MIT | Reading XLSX |
| System.IO.Packaging, System.IO.Hashing | 10 / 11 | MIT | Workbook packages, duplicate detection |

## Development and tests only

| Component | Licence |
|---|---|
| xUnit v3 and Microsoft.Testing.Platform | Apache-2.0 / MIT |
| Avalonia.Headless | MIT |

No dependency uses a copyleft licence. The Inter font's SIL Open Font License allows bundling it with software
under any licence.
