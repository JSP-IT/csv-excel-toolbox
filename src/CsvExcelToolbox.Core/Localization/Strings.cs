namespace CsvExcelToolbox.Core.Localization;

/// <summary>The texts of the app and of the command-line tool in English and Finnish. Both languages must have the same keys (a test checks this).</summary>
public static class Strings
{
    public static IReadOnlyDictionary<string, string> English { get; } = new Dictionary<string, string>
    {
        ["app.title"] = "CSV and Excel Toolbox",
        ["toolbar.open"] = "Open files…",
        ["toolbar.presets"] = "Presets",
        ["toolbar.savePreset"] = "Save steps as a preset…",
        ["toolbar.importPreset"] = "Import a preset file…",
        ["toolbar.noPresets"] = "No saved presets yet",
        ["toolbar.language"] = "Language",
        ["toolbar.theme"] = "Theme",
        ["preset.applyItem"] = "Apply",
        ["preset.exportItem"] = "Save to a file…",
        ["preset.deleteItem"] = "Delete",

        ["files.title"] = "Files",
        ["files.empty"] = "No files are open yet. Open or drop CSV and Excel files to start.",
        ["files.remove"] = "Remove this file",
        ["source.delimiter"] = "Delimiter",
        ["source.encoding"] = "Encoding",
        ["source.header"] = "First row has column names",
        ["source.sheet"] = "Sheet",
        ["source.reading"] = "Reading…",
        ["source.info"] = "{0} rows · {1} columns",
        ["merge.hint"] = "The files are combined into one table by column name.",
        ["merge.addColumn"] = "Add a column with the file name",
        ["merge.columnName"] = "Column name",

        ["steps.title"] = "Steps",
        ["steps.add"] = "Add a step",
        ["steps.clear"] = "Remove all steps",
        ["steps.empty"] = "Add steps to clean up and reshape the data. The preview shows the result as you go.",
        ["steps.enabled"] = "Use this step",
        ["steps.moveUp"] = "Move up",
        ["steps.moveDown"] = "Move down",
        ["steps.remove"] = "Remove step",
        ["steps.noSettings"] = "This step has no settings.",
        ["steps.selectHint"] = "Select a step to change its settings.",

        ["step.trim"] = "Trim spaces",
        ["step.findReplace"] = "Find and replace",
        ["step.removeEmptyRows"] = "Remove empty rows",
        ["step.removeEmptyColumns"] = "Remove empty columns",
        ["step.removeDuplicates"] = "Remove duplicates",
        ["step.columns"] = "Rename, reorder and remove columns",
        ["step.filter"] = "Filter rows",
        ["step.sort"] = "Sort",

        ["summary.allColumns"] = "all columns",
        ["summary.trim"] = "In {0}",
        ["summary.trimCollapse"] = "In {0}, also repeated spaces",
        ["summary.findEmpty"] = "Enter the text to find",
        ["summary.findReplace"] = "{0} → {1} in {2}",
        ["summary.removeEmptyRows"] = "Rows where every cell is empty",
        ["summary.removeEmptyColumns"] = "Columns where every cell is empty",
        ["summary.removeDuplicates"] = "Compared on {0}",
        ["summary.columns"] = "{0} columns, {1} renamed, {2} removed",
        ["summary.filterNoColumn"] = "Choose a column",
        ["summary.filter"] = "Keep rows where {0} {1} {2}",
        ["summary.sortNoKeys"] = "Choose a column",
        ["summary.sort"] = "By {0}",

        ["field.columns"] = "Columns (none chosen = all)",
        ["field.collapseSpaces"] = "Also replace repeated spaces inside the text with one",
        ["field.find"] = "Find",
        ["field.replace"] = "Replace with",
        ["field.matchCase"] = "Match case",
        ["field.wholeCell"] = "Whole cell only",
        ["field.useRegex"] = "Regular expression ($1 in the replacement)",
        ["field.ignoreCase"] = "Ignore case",
        ["field.ignoreSpaces"] = "Ignore spaces at the start and end",
        ["field.keepOther"] = "Keep columns that are not in the list (for example from other files)",
        ["field.column"] = "Column",
        ["field.condition"] = "Condition",
        ["field.value"] = "Value",
        ["field.descending"] = "Descending",
        ["field.sortAs"] = "Compare as",
        ["field.missing"] = "not in this file",
        ["columns.keep"] = "Keep",
        ["columns.reset"] = "Start over",
        ["sort.addKey"] = "Add a column to sort by",
        ["sort.removeKey"] = "Remove",

        ["operator.Equals"] = "Is",
        ["operator.NotEquals"] = "Is not",
        ["operator.Contains"] = "Contains",
        ["operator.DoesNotContain"] = "Does not contain",
        ["operator.StartsWith"] = "Starts with",
        ["operator.EndsWith"] = "Ends with",
        ["operator.IsEmpty"] = "Is empty",
        ["operator.IsNotEmpty"] = "Is not empty",
        ["operator.GreaterThan"] = "Is greater than",
        ["operator.GreaterOrEqual"] = "Is at least",
        ["operator.LessThan"] = "Is less than",
        ["operator.LessOrEqual"] = "Is at most",
        ["operator.MatchesRegex"] = "Matches the regular expression",
        ["sortMode.Auto"] = "Automatic",
        ["sortMode.Text"] = "Text",
        ["sortMode.Number"] = "Numbers",
        ["sortMode.Date"] = "Dates",

        ["delimiter.comma"] = "Comma ( , )",
        ["delimiter.semicolon"] = "Semicolon ( ; )",
        ["delimiter.tab"] = "Tab",
        ["delimiter.pipe"] = "Vertical bar ( | )",
        ["encoding.auto"] = "Detect automatically",
        ["encoding.utf-8"] = "UTF-8",
        ["encoding.utf-8-bom"] = "UTF-8 with BOM (for Excel)",
        ["encoding.utf-16le"] = "UTF-16 LE",
        ["encoding.utf-16be"] = "UTF-16 BE",
        ["encoding.windows-1252"] = "Windows-1252 (Western)",
        ["encoding.iso-8859-1"] = "ISO-8859-1 (Latin-1)",
        ["encoding.iso-8859-15"] = "ISO-8859-15 (Latin-9, €)",
        ["lineEnding.crlf"] = "Windows (CRLF)",
        ["lineEnding.lf"] = "Unix (LF)",
        ["format.csv"] = "CSV",
        ["format.xlsx"] = "Excel workbook (.xlsx)",
        ["split.none"] = "One file",
        ["split.rowCount"] = "A new file every N rows",
        ["split.columnValue"] = "One file per value of a column",
        ["theme.system"] = "Same as the system",
        ["theme.light"] = "Light",
        ["theme.dark"] = "Dark",
        ["language.en"] = "English",
        ["language.fi"] = "Suomi",

        ["tab.result"] = "Result",
        ["tab.original"] = "Original",
        ["preview.partial"] = "Showing the first {0} of {1} rows · {2} columns",
        ["preview.all"] = "{1} rows · {2} columns",
        ["messages.title"] = "Notes",
        ["message.step"] = "Step {0}: {1}",

        ["drop.title"] = "Drop CSV or Excel files here",
        ["drop.subtitle"] = "or choose them with Open files. The files are only read: nothing is saved until you export, and the originals are never replaced without asking.",
        ["drop.formats"] = "CSV · TSV · TXT · XLSX · XLSM",
        ["drop.release"] = "Release to open",

        ["export.title"] = "Export",
        ["export.format"] = "Format",
        ["export.delimiter"] = "Delimiter",
        ["export.encoding"] = "Encoding",
        ["export.protect"] = "Protect against formula injection",
        ["export.protectHint"] = "Cells that start with = + - or @ get an apostrophe in front, so spreadsheet programs show them as text instead of running them.",
        ["export.lineEnding"] = "Line endings",
        ["export.sheetName"] = "Sheet name",
        ["export.numbers"] = "Write numbers as numbers",
        ["export.numbersHint"] = "Text is always written as text, so formulas in the data are never run.",
        ["export.split"] = "Files",
        ["export.rowsPerFile"] = "Rows per file",
        ["export.splitColumn"] = "Column",
        ["export.button"] = "Export…",
        ["export.blocked"] = "A step has an error. Fix or turn it off to export.",
        ["export.suffix"] = "result",

        ["busy.reading"] = "Reading files…",
        ["busy.preview"] = "Updating the preview…",
        ["busy.export"] = "Exporting…",
        ["busy.cancel"] = "Cancel",

        ["dialog.ok"] = "OK",
        ["dialog.cancel"] = "Cancel",
        ["dialog.open.title"] = "Open files",
        ["dialog.export.title"] = "Export to",
        ["dialog.importPreset.title"] = "Import a preset",
        ["dialog.exportPreset.title"] = "Save the preset to a file",
        ["filetype.tables"] = "CSV and Excel files",
        ["filetype.csv"] = "CSV files",
        ["filetype.xlsx"] = "Excel workbooks",
        ["filetype.preset"] = "Preset files",
        ["filetype.all"] = "All files",

        ["confirm.clearSteps.title"] = "Remove all steps?",
        ["confirm.clearSteps"] = "All steps are removed from the list. Saved presets are not affected.",
        ["confirm.clearSteps.button"] = "Remove all",
        ["confirm.replace.title"] = "Replace existing files?",
        ["confirm.replace"] = "{0} file(s) already exist and will be replaced:\n\n{1}",
        ["confirm.replace.button"] = "Replace",
        ["confirm.replaceSource.title"] = "Replace an original file?",
        ["confirm.replaceSource"] = "The export would replace a file you opened. Its original contents will be lost and cannot be restored.\n\n{1}\n\nTo keep the original, cancel and choose another name.",
        ["confirm.replaceSource.button"] = "Replace the original",
        ["preset.save.title"] = "Save as a preset",
        ["preset.save.prompt"] = "Name of the preset",
        ["preset.replace.title"] = "Replace the preset?",
        ["preset.replace"] = "A preset named “{0}” already exists. Replace it?",
        ["preset.apply.title"] = "Apply the preset?",
        ["preset.apply"] = "The current steps are replaced with the steps of “{0}”.",
        ["preset.apply.button"] = "Apply",
        ["preset.delete.title"] = "Delete the preset?",
        ["preset.delete"] = "The preset “{0}” is deleted.",
        ["preset.delete.button"] = "Delete",

        ["status.skipped"] = "Not opened (not a CSV or Excel file): {0}",
        ["status.exported"] = "Exported {0} rows to {1}.",
        ["status.exportedFiles"] = "Exported {0} rows to {1} files in {2}.",
        ["status.exportCancelled"] = "The export was cancelled. No files were changed.",
        ["status.presetSaved"] = "Saved the preset “{0}”.",
        ["status.presetApplied"] = "Applied the preset “{0}”.",
        ["status.presetImported"] = "Imported the preset “{0}”.",
        ["status.presetExported"] = "Saved the preset to {0}.",
        ["error.fileRead"] = "The file could not be read: {0}",
        ["error.fileWrite"] = "The file could not be written: {0}",

        ["csvBadQuotes"] = "{0} row(s) have broken quotes and were read as well as possible (lines {1}).",
        ["csvRowTooLong"] = "A row is longer than {0} MB (line {1}). The file is probably not a CSV file, or a quote is never closed.",
        ["tooManyColumns"] = "The table has more than {0} columns.",
        ["unknownEncoding"] = "Unknown encoding: {0}",
        ["xlsxEncryptedOrOld"] = "The workbook is password protected or in the old .xls format. Open it in Excel and save it as .xlsx without a password.",
        ["xlsxNotWorkbook"] = "The file is not an Excel workbook, or it is damaged.",
        ["xlsxNoSheets"] = "The workbook has no worksheets.",
        ["xlsxSheetMissing"] = "The workbook has no sheet named “{0}”.",
        ["xlsxFormulasAsValues"] = "{0} cell(s) have formulas. Their values as last saved by Excel are used; formulas are never run.",
        ["xlsxFormulasWithoutValue"] = "{0} formula cell(s) have no saved value and are read as empty. Open and save the workbook in Excel to store the values.",
        ["xlsxTooManyRows"] = "An Excel sheet holds at most {0} rows. Split the export into several files.",
        ["xlsxCellsTruncated"] = "{0} cell(s) were cut to {1} characters, the most Excel allows.",
        ["xlsxCharactersRemoved"] = "{0} control character(s) that Excel cannot store were removed.",
        ["encodingReplaced"] = "{0} character(s) cannot be written in the chosen encoding and were replaced with “?”. Choose UTF-8 to keep them.",
        ["formulasProtected"] = "{0} cell(s) that a spreadsheet would run as formulas got an apostrophe in front.",
        ["columnMissing"] = "There is no column “{0}”.",
        ["columnSkipped"] = "There is no column “{0}”; it was skipped.",
        ["columnNameTwice"] = "Two columns would be named “{0}”.",
        ["noColumnsLeft"] = "No columns would be left.",
        ["regexInvalid"] = "The regular expression is not valid: {0}",
        ["regexTimeout"] = "The regular expression took too long on a cell. Simplify it.",
        ["findEmpty"] = "Enter the text to find.",
        ["filterOperatorInvalid"] = "Unknown condition.",
        ["sortNoKeys"] = "Choose at least one column to sort by.",
        ["sortModeInvalid"] = "Unknown sort type.",
        ["presetInvalid"] = "The preset file is not valid ({0}).",
        ["presetNewerVersion"] = "The preset was made with a newer version of the application.",
        ["presetTooLarge"] = "The preset file is too large.",
        ["pipelineHasErrors"] = "A step has an error. Fix or turn it off to export.",
        ["targetMissing"] = "Choose where to export.",
        ["rowsPerFileInvalid"] = "Rows per file must be at least 1.",
        ["tooManyFiles"] = "The export would create more than {0} files.",
        ["targetExists"] = "The file already exists: {0}",

        ["cli.seeHelp"] = "See csv-toolbox --help.",
        ["cli.unknownOption"] = "Unknown option: {0}",
        ["cli.valueMissing"] = "The option {0} needs a value.",
        ["cli.invalidValue"] = "The option {0} cannot be “{1}”. Use one of: {2}.",
        ["cli.unknownCulture"] = "Unknown culture: {0}. Use for example fi-FI or en-US.",
        ["cli.splitTwice"] = "Use only one of --split-rows and --split-column, once.",
        ["cli.filesRequired"] = "Give at least one CSV or Excel file.",
        ["cli.presetRequired"] = "Give the preset with --preset.",
        ["cli.outputRequired"] = "Give the file to write with --output.",
        ["cli.outputFormat"] = "The output must be a .csv or .xlsx file: {0}",
        ["cli.presetMissing"] = "There is no such preset file, and no preset with this name in {0}.",
        ["cli.fileMissing"] = "The file was not found.",
        ["cli.fileUnsupported"] = "Not a CSV or Excel file (.csv, .tsv, .txt, .xlsx, .xlsm).",
        ["cli.tooManySources"] = "At most {0} files can be combined.",
        ["cli.sourceTarget"] = "This is one of the files being read, and it is never replaced. Choose another output.",
        ["cli.targetExists"] = "The file already exists. Nothing was written. Use --overwrite to replace it.",
        ["cli.help"] = """
            Runs a preset of CSV and Excel Toolbox on files, without a window.

            csv-toolbox --preset <file or name> --output <file> [options] <file>...

            Several files are combined into one table by column name. A name may have * and ?.

            Required:
              -p, --preset <file or name>   Preset file (JSON), or the name of a preset saved in the app
              -o, --output <file>           File to write: .csv or .xlsx

            Reading:
              --read-delimiter <delimiter>  comma, semicolon, tab or pipe (default: detected)
              --read-encoding <encoding>    auto, utf-8, utf-16le, utf-16be, windows-1252, iso-8859-1
                                            or iso-8859-15 (default: auto)
              --no-header                   The first row has data, not column names
              --sheet <name>                Sheet of the workbooks (default: the first one)
              --source-column <name>        Adds a column with the name of the file
              --culture <culture>           How numbers and dates are written in the data, for example
                                            fi-FI (default: the settings of the computer)

            Writing:
              --overwrite                   Replaces existing files, never the files being read
              --delimiter <delimiter>       comma, semicolon, tab or pipe (default: comma)
              --encoding <encoding>         utf-8, utf-8-bom, utf-16le, windows-1252 or iso-8859-15
                                            (default: utf-8-bom)
              --line-ending <crlf or lf>    Line ending of CSV files (default: crlf)
              --split-rows <number>         A new file after every <number> rows
              --split-column <name>         One file for each value of the column

            Other:
              --lang <fi or en>             Language of the messages (default: the language of the system)
              --version                     Shows the version
              -h, --help                    Shows this help

            Exit codes: 0 done, 1 a file, the preset or the data was refused and nothing was written,
            2 wrong options.

            Examples:
              csv-toolbox --preset clean-customers.json --output clean.csv --culture fi-FI customers.csv
              csv-toolbox --preset "Monthly report" --output report.xlsx --overwrite sales-*.csv
              csv-toolbox --preset regions.json --output sales.xlsx --split-column Region sales.csv
            """,
    };

    public static IReadOnlyDictionary<string, string> Finnish { get; } = new Dictionary<string, string>
    {
        ["app.title"] = "CSV- ja Excel-työkalut",
        ["toolbar.open"] = "Avaa tiedostoja…",
        ["toolbar.presets"] = "Esiasetukset",
        ["toolbar.savePreset"] = "Tallenna vaiheet esiasetukseksi…",
        ["toolbar.importPreset"] = "Tuo esiasetustiedosto…",
        ["toolbar.noPresets"] = "Ei vielä tallennettuja esiasetuksia",
        ["toolbar.language"] = "Kieli",
        ["toolbar.theme"] = "Teema",
        ["preset.applyItem"] = "Käytä",
        ["preset.exportItem"] = "Tallenna tiedostoon…",
        ["preset.deleteItem"] = "Poista",

        ["files.title"] = "Tiedostot",
        ["files.empty"] = "Tiedostoja ei ole vielä avattu. Aloita avaamalla tai pudottamalla CSV- ja Excel-tiedostoja.",
        ["files.remove"] = "Poista tämä tiedosto",
        ["source.delimiter"] = "Erotin",
        ["source.encoding"] = "Merkistö",
        ["source.header"] = "Ensimmäisellä rivillä on sarakkeiden nimet",
        ["source.sheet"] = "Taulukko",
        ["source.reading"] = "Luetaan…",
        ["source.info"] = "{0} riviä · {1} saraketta",
        ["merge.hint"] = "Tiedostot yhdistetään yhdeksi taulukoksi sarakkeiden nimien mukaan.",
        ["merge.addColumn"] = "Lisää sarake, jossa on tiedoston nimi",
        ["merge.columnName"] = "Sarakkeen nimi",

        ["steps.title"] = "Vaiheet",
        ["steps.add"] = "Lisää vaihe",
        ["steps.clear"] = "Poista kaikki vaiheet",
        ["steps.empty"] = "Lisää vaiheita aineiston siistimiseen ja muokkaamiseen. Esikatselu näyttää tuloksen heti.",
        ["steps.enabled"] = "Käytä tätä vaihetta",
        ["steps.moveUp"] = "Siirrä ylös",
        ["steps.moveDown"] = "Siirrä alas",
        ["steps.remove"] = "Poista vaihe",
        ["steps.noSettings"] = "Tällä vaiheella ei ole asetuksia.",
        ["steps.selectHint"] = "Valitse vaihe muuttaaksesi sen asetuksia.",

        ["step.trim"] = "Poista ylimääräiset välilyönnit",
        ["step.findReplace"] = "Etsi ja korvaa",
        ["step.removeEmptyRows"] = "Poista tyhjät rivit",
        ["step.removeEmptyColumns"] = "Poista tyhjät sarakkeet",
        ["step.removeDuplicates"] = "Poista kaksoiskappaleet",
        ["step.columns"] = "Nimeä, järjestä ja poista sarakkeita",
        ["step.filter"] = "Suodata rivejä",
        ["step.sort"] = "Lajittele",

        ["summary.allColumns"] = "kaikki sarakkeet",
        ["summary.trim"] = "Sarakkeet: {0}",
        ["summary.trimCollapse"] = "Sarakkeet: {0}, myös toistuvat välilyönnit",
        ["summary.findEmpty"] = "Kirjoita etsittävä teksti",
        ["summary.findReplace"] = "{0} → {1}, sarakkeet: {2}",
        ["summary.removeEmptyRows"] = "Rivit, joiden kaikki solut ovat tyhjiä",
        ["summary.removeEmptyColumns"] = "Sarakkeet, joiden kaikki solut ovat tyhjiä",
        ["summary.removeDuplicates"] = "Verrataan: {0}",
        ["summary.columns"] = "{0} saraketta, {1} nimetty uudelleen, {2} poistettu",
        ["summary.filterNoColumn"] = "Valitse sarake",
        ["summary.filter"] = "Säilytä rivit, joilla {0} {1} {2}",
        ["summary.sortNoKeys"] = "Valitse sarake",
        ["summary.sort"] = "Järjestys: {0}",

        ["field.columns"] = "Sarakkeet (ei valintaa = kaikki)",
        ["field.collapseSpaces"] = "Korvaa myös tekstin sisällä toistuvat välilyönnit yhdellä",
        ["field.find"] = "Etsi",
        ["field.replace"] = "Korvaa tällä",
        ["field.matchCase"] = "Sama kirjainkoko",
        ["field.wholeCell"] = "Vain koko solu",
        ["field.useRegex"] = "Säännöllinen lauseke ($1 korvaavassa tekstissä)",
        ["field.ignoreCase"] = "Älä huomioi kirjainkokoa",
        ["field.ignoreSpaces"] = "Älä huomioi alun ja lopun välilyöntejä",
        ["field.keepOther"] = "Säilytä sarakkeet, joita ei ole luettelossa (esimerkiksi muista tiedostoista)",
        ["field.column"] = "Sarake",
        ["field.condition"] = "Ehto",
        ["field.value"] = "Arvo",
        ["field.descending"] = "Laskeva",
        ["field.sortAs"] = "Vertaa",
        ["field.missing"] = "ei tässä tiedostossa",
        ["columns.keep"] = "Säilytä",
        ["columns.reset"] = "Aloita alusta",
        ["sort.addKey"] = "Lisää lajittelusarake",
        ["sort.removeKey"] = "Poista",

        ["operator.Equals"] = "On",
        ["operator.NotEquals"] = "Ei ole",
        ["operator.Contains"] = "Sisältää",
        ["operator.DoesNotContain"] = "Ei sisällä",
        ["operator.StartsWith"] = "Alkaa",
        ["operator.EndsWith"] = "Päättyy",
        ["operator.IsEmpty"] = "On tyhjä",
        ["operator.IsNotEmpty"] = "Ei ole tyhjä",
        ["operator.GreaterThan"] = "On suurempi kuin",
        ["operator.GreaterOrEqual"] = "On vähintään",
        ["operator.LessThan"] = "On pienempi kuin",
        ["operator.LessOrEqual"] = "On enintään",
        ["operator.MatchesRegex"] = "Vastaa säännöllistä lauseketta",
        ["sortMode.Auto"] = "Automaattisesti",
        ["sortMode.Text"] = "Tekstinä",
        ["sortMode.Number"] = "Lukuina",
        ["sortMode.Date"] = "Päivämäärinä",

        ["delimiter.comma"] = "Pilkku ( , )",
        ["delimiter.semicolon"] = "Puolipiste ( ; )",
        ["delimiter.tab"] = "Sarkain",
        ["delimiter.pipe"] = "Pystyviiva ( | )",
        ["encoding.auto"] = "Tunnista automaattisesti",
        ["encoding.utf-8"] = "UTF-8",
        ["encoding.utf-8-bom"] = "UTF-8 ja BOM (Exceliä varten)",
        ["encoding.utf-16le"] = "UTF-16 LE",
        ["encoding.utf-16be"] = "UTF-16 BE",
        ["encoding.windows-1252"] = "Windows-1252 (länsieurooppalainen)",
        ["encoding.iso-8859-1"] = "ISO-8859-1 (Latin-1)",
        ["encoding.iso-8859-15"] = "ISO-8859-15 (Latin-9, €)",
        ["lineEnding.crlf"] = "Windows (CRLF)",
        ["lineEnding.lf"] = "Unix (LF)",
        ["format.csv"] = "CSV",
        ["format.xlsx"] = "Excel-työkirja (.xlsx)",
        ["split.none"] = "Yksi tiedosto",
        ["split.rowCount"] = "Uusi tiedosto N rivin välein",
        ["split.columnValue"] = "Oma tiedosto kullekin arvolle",
        ["theme.system"] = "Järjestelmän mukaan",
        ["theme.light"] = "Vaalea",
        ["theme.dark"] = "Tumma",
        ["language.en"] = "English",
        ["language.fi"] = "Suomi",

        ["tab.result"] = "Tulos",
        ["tab.original"] = "Alkuperäinen",
        ["preview.partial"] = "Näytetään {1} rivistä ensimmäiset {0} · {2} saraketta",
        ["preview.all"] = "{1} riviä · {2} saraketta",
        ["messages.title"] = "Huomioita",
        ["message.step"] = "Vaihe {0}: {1}",

        ["drop.title"] = "Pudota CSV- tai Excel-tiedostoja tähän",
        ["drop.subtitle"] = "tai valitse ne painikkeella Avaa tiedostoja. Tiedostot vain luetaan: mitään ei tallenneta ennen vientiä, eikä alkuperäisiä korvata kysymättä.",
        ["drop.formats"] = "CSV · TSV · TXT · XLSX · XLSM",
        ["drop.release"] = "Avaa päästämällä irti",

        ["export.title"] = "Vienti",
        ["export.format"] = "Muoto",
        ["export.delimiter"] = "Erotin",
        ["export.encoding"] = "Merkistö",
        ["export.protect"] = "Suojaa kaavainjektiolta",
        ["export.protectHint"] = "Merkeillä = + - tai @ alkaviin soluihin lisätään heittomerkki, jotta taulukko-ohjelmat näyttävät ne tekstinä eivätkä suorita niitä.",
        ["export.lineEnding"] = "Rivinvaihdot",
        ["export.sheetName"] = "Taulukon nimi",
        ["export.numbers"] = "Kirjoita luvut lukuina",
        ["export.numbersHint"] = "Teksti kirjoitetaan aina tekstinä, joten aineiston kaavoja ei koskaan suoriteta.",
        ["export.split"] = "Tiedostot",
        ["export.rowsPerFile"] = "Rivejä tiedostossa",
        ["export.splitColumn"] = "Sarake",
        ["export.button"] = "Vie…",
        ["export.blocked"] = "Vaiheessa on virhe. Korjaa se tai ota se pois käytöstä viedäksesi.",
        ["export.suffix"] = "tulos",

        ["busy.reading"] = "Luetaan tiedostoja…",
        ["busy.preview"] = "Päivitetään esikatselua…",
        ["busy.export"] = "Viedään…",
        ["busy.cancel"] = "Peruuta",

        ["dialog.ok"] = "OK",
        ["dialog.cancel"] = "Peruuta",
        ["dialog.open.title"] = "Avaa tiedostoja",
        ["dialog.export.title"] = "Vie tiedostoon",
        ["dialog.importPreset.title"] = "Tuo esiasetus",
        ["dialog.exportPreset.title"] = "Tallenna esiasetus tiedostoon",
        ["filetype.tables"] = "CSV- ja Excel-tiedostot",
        ["filetype.csv"] = "CSV-tiedostot",
        ["filetype.xlsx"] = "Excel-työkirjat",
        ["filetype.preset"] = "Esiasetustiedostot",
        ["filetype.all"] = "Kaikki tiedostot",

        ["confirm.clearSteps.title"] = "Poistetaanko kaikki vaiheet?",
        ["confirm.clearSteps"] = "Kaikki vaiheet poistetaan luettelosta. Tallennetut esiasetukset säilyvät.",
        ["confirm.clearSteps.button"] = "Poista kaikki",
        ["confirm.replace.title"] = "Korvataanko olemassa olevat tiedostot?",
        ["confirm.replace"] = "{0} tiedosto(a) on jo olemassa ja ne korvataan:\n\n{1}",
        ["confirm.replace.button"] = "Korvaa",
        ["confirm.replaceSource.title"] = "Korvataanko alkuperäinen tiedosto?",
        ["confirm.replaceSource"] = "Vienti korvaisi avaamasi tiedoston. Sen alkuperäinen sisältö menetetään, eikä sitä voi palauttaa.\n\n{1}\n\nSäilyttääksesi alkuperäisen peruuta ja valitse toinen nimi.",
        ["confirm.replaceSource.button"] = "Korvaa alkuperäinen",
        ["preset.save.title"] = "Tallenna esiasetukseksi",
        ["preset.save.prompt"] = "Esiasetuksen nimi",
        ["preset.replace.title"] = "Korvataanko esiasetus?",
        ["preset.replace"] = "Esiasetus nimeltä ”{0}” on jo olemassa. Korvataanko se?",
        ["preset.apply.title"] = "Otetaanko esiasetus käyttöön?",
        ["preset.apply"] = "Nykyiset vaiheet korvataan esiasetuksen ”{0}” vaiheilla.",
        ["preset.apply.button"] = "Ota käyttöön",
        ["preset.delete.title"] = "Poistetaanko esiasetus?",
        ["preset.delete"] = "Esiasetus ”{0}” poistetaan.",
        ["preset.delete.button"] = "Poista",

        ["status.skipped"] = "Ei avattu (ei CSV- tai Excel-tiedosto): {0}",
        ["status.exported"] = "Vietiin {0} riviä tiedostoon {1}.",
        ["status.exportedFiles"] = "Vietiin {0} riviä {1} tiedostoon kansioon {2}.",
        ["status.exportCancelled"] = "Vienti peruttiin. Tiedostoja ei muutettu.",
        ["status.presetSaved"] = "Esiasetus ”{0}” tallennettiin.",
        ["status.presetApplied"] = "Esiasetus ”{0}” otettiin käyttöön.",
        ["status.presetImported"] = "Esiasetus ”{0}” tuotiin.",
        ["status.presetExported"] = "Esiasetus tallennettiin tiedostoon {0}.",
        ["error.fileRead"] = "Tiedostoa ei voitu lukea: {0}",
        ["error.fileWrite"] = "Tiedostoa ei voitu kirjoittaa: {0}",

        ["csvBadQuotes"] = "{0} rivillä on rikkinäiset lainausmerkit, ja ne luettiin parhaan mukaan (rivit {1}).",
        ["csvRowTooLong"] = "Rivi on yli {0} Mt pitkä (rivi {1}). Tiedosto ei luultavasti ole CSV-tiedosto, tai lainausmerkki jää sulkematta.",
        ["tooManyColumns"] = "Taulukossa on yli {0} saraketta.",
        ["unknownEncoding"] = "Tuntematon merkistö: {0}",
        ["xlsxEncryptedOrOld"] = "Työkirja on suojattu salasanalla tai vanhassa .xls-muodossa. Avaa se Excelissä ja tallenna .xlsx-muodossa ilman salasanaa.",
        ["xlsxNotWorkbook"] = "Tiedosto ei ole Excel-työkirja, tai se on vioittunut.",
        ["xlsxNoSheets"] = "Työkirjassa ei ole taulukoita.",
        ["xlsxSheetMissing"] = "Työkirjassa ei ole taulukkoa nimeltä ”{0}”.",
        ["xlsxFormulasAsValues"] = "{0} solussa on kaava. Käytetään arvoja, jotka Excel viimeksi tallensi; kaavoja ei koskaan suoriteta.",
        ["xlsxFormulasWithoutValue"] = "{0} kaavasolulla ei ole tallennettua arvoa, ja ne luetaan tyhjinä. Avaa ja tallenna työkirja Excelissä arvojen tallentamiseksi.",
        ["xlsxTooManyRows"] = "Excel-taulukkoon mahtuu enintään {0} riviä. Jaa vienti useaan tiedostoon.",
        ["xlsxCellsTruncated"] = "{0} solua lyhennettiin {1} merkkiin, joka on Excelin enimmäispituus.",
        ["xlsxCharactersRemoved"] = "Poistettiin {0} ohjausmerkkiä, joita Excel ei voi tallentaa.",
        ["encodingReplaced"] = "{0} merkkiä ei voi kirjoittaa valitulla merkistöllä, ja ne korvattiin merkillä ”?”. Valitse UTF-8 säilyttääksesi ne.",
        ["formulasProtected"] = "{0} soluun, jonka taulukko-ohjelma suorittaisi kaavana, lisättiin heittomerkki.",
        ["columnMissing"] = "Saraketta ”{0}” ei ole.",
        ["columnSkipped"] = "Saraketta ”{0}” ei ole; se ohitettiin.",
        ["columnNameTwice"] = "Kahdella sarakkeella olisi nimi ”{0}”.",
        ["noColumnsLeft"] = "Yhtään saraketta ei jäisi.",
        ["regexInvalid"] = "Säännöllinen lauseke ei kelpaa: {0}",
        ["regexTimeout"] = "Säännöllinen lauseke kesti solussa liian kauan. Yksinkertaista sitä.",
        ["findEmpty"] = "Kirjoita etsittävä teksti.",
        ["filterOperatorInvalid"] = "Tuntematon ehto.",
        ["sortNoKeys"] = "Valitse vähintään yksi lajittelusarake.",
        ["sortModeInvalid"] = "Tuntematon lajittelutapa.",
        ["presetInvalid"] = "Esiasetustiedosto ei kelpaa ({0}).",
        ["presetNewerVersion"] = "Esiasetus on tehty sovelluksen uudemmalla versiolla.",
        ["presetTooLarge"] = "Esiasetustiedosto on liian suuri.",
        ["pipelineHasErrors"] = "Vaiheessa on virhe. Korjaa se tai ota se pois käytöstä viedäksesi.",
        ["targetMissing"] = "Valitse, minne viedään.",
        ["rowsPerFileInvalid"] = "Rivejä tiedostossa on oltava vähintään 1.",
        ["tooManyFiles"] = "Vienti loisi yli {0} tiedostoa.",
        ["targetExists"] = "Tiedosto on jo olemassa: {0}",

        ["cli.seeHelp"] = "Katso csv-toolbox --help --lang fi.",
        ["cli.unknownOption"] = "Tuntematon valitsin: {0}",
        ["cli.valueMissing"] = "Valitsin {0} tarvitsee arvon.",
        ["cli.invalidValue"] = "Valitsimen {0} arvo ei voi olla ”{1}”. Käytä jotain näistä: {2}.",
        ["cli.unknownCulture"] = "Tuntematon kulttuuri: {0}. Käytä esimerkiksi arvoa fi-FI tai en-US.",
        ["cli.splitTwice"] = "Käytä vain toista valitsimista --split-rows ja --split-column, kerran.",
        ["cli.filesRequired"] = "Anna ainakin yksi CSV- tai Excel-tiedosto.",
        ["cli.presetRequired"] = "Anna esiasetus valitsimella --preset.",
        ["cli.outputRequired"] = "Anna kirjoitettava tiedosto valitsimella --output.",
        ["cli.outputFormat"] = "Tulostiedoston pitää olla .csv tai .xlsx: {0}",
        ["cli.presetMissing"] = "Esiasetustiedostoa ei löydy, eikä kansiossa {0} ole tämän nimistä esiasetusta.",
        ["cli.fileMissing"] = "Tiedostoa ei löydy.",
        ["cli.fileUnsupported"] = "Ei ole CSV- tai Excel-tiedosto (.csv, .tsv, .txt, .xlsx, .xlsm).",
        ["cli.tooManySources"] = "Enintään {0} tiedostoa voi yhdistää.",
        ["cli.sourceTarget"] = "Tämä on yksi luettavista tiedostoista, eikä sitä koskaan korvata. Valitse toinen tulostiedosto.",
        ["cli.targetExists"] = "Tiedosto on jo olemassa. Mitään ei kirjoitettu. Korvaa se valitsimella --overwrite.",
        ["cli.help"] = """
            Ajaa CSV- ja Excel-työkalujen esiasetuksen tiedostoille ilman ikkunaa.

            csv-toolbox --preset <tiedosto tai nimi> --output <tiedosto> [valitsimet] <tiedosto>...

            Useat tiedostot yhdistetään yhdeksi taulukoksi sarakkeiden nimien mukaan. Nimessä voi olla * ja ?.

            Pakolliset:
              -p, --preset <tiedosto tai nimi>  Esiasetustiedosto (JSON) tai sovellukseen tallennetun
                                                esiasetuksen nimi
              -o, --output <tiedosto>           Kirjoitettava tiedosto: .csv tai .xlsx

            Lukeminen:
              --read-delimiter <erotin>         comma, semicolon, tab tai pipe (oletus: tunnistetaan)
              --read-encoding <merkistö>        auto, utf-8, utf-16le, utf-16be, windows-1252, iso-8859-1
                                                tai iso-8859-15 (oletus: auto)
              --no-header                       Ensimmäisellä rivillä on dataa eikä sarakkeiden nimiä
              --sheet <nimi>                    Työkirjojen taulukko (oletus: ensimmäinen)
              --source-column <nimi>            Lisää sarakkeen, jossa on tiedoston nimi
              --culture <kulttuuri>             Miten luvut ja päivämäärät on kirjoitettu datassa,
                                                esimerkiksi fi-FI (oletus: tietokoneen asetukset)

            Kirjoittaminen:
              --overwrite                       Korvaa olemassa olevat tiedostot, ei koskaan luettavia
              --delimiter <erotin>              comma, semicolon, tab tai pipe (oletus: comma)
              --encoding <merkistö>             utf-8, utf-8-bom, utf-16le, windows-1252 tai iso-8859-15
                                                (oletus: utf-8-bom)
              --line-ending <crlf tai lf>       CSV-tiedoston rivinvaihto (oletus: crlf)
              --split-rows <määrä>              Uusi tiedosto aina <määrä> rivin jälkeen
              --split-column <nimi>             Oma tiedosto jokaiselle sarakkeen arvolle

            Muut:
              --lang <fi tai en>                Viestien kieli (oletus: järjestelmän kieli)
              --version                         Näyttää version
              -h, --help                        Näyttää tämän ohjeen

            Paluukoodit: 0 valmis, 1 tiedosto, esiasetus tai data ei kelvannut eikä mitään kirjoitettu,
            2 väärät valitsimet.

            Esimerkkejä:
              csv-toolbox --preset clean-customers.json --output siistit.csv --culture fi-FI customers.csv
              csv-toolbox --preset "Kuukausiraportti" --output raportti.xlsx --overwrite myynti-*.csv
              csv-toolbox --preset alueet.json --output myynti.xlsx --split-column Alue myynti.csv
            """,
    };
}
