using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CsvExcelToolbox.Core.Suite;

/// <summary>How the numbers of the source are read.</summary>
public enum TemplateNumbers
{
    /// <summary>Comma or point, from each number. One that could be read in two ways, such as 1.234, is a mistake.</summary>
    Auto,
    Comma,
    Point,
}

/// <summary>How dates with slashes are read. 2027-02-17 and 17.2.2027 are always understood.</summary>
public enum TemplateDates
{
    /// <summary>A date with slashes is a mistake, because 01/02/2027 is two different days in different countries.</summary>
    Auto,
    DayFirst,
    MonthFirst,
}

/// <summary>Reads the values of a source file and writes them as the receiving apps read them. Nothing is guessed or rounded.</summary>
internal static partial class TemplateValues
{
    /// <summary>Letters and digits in lower case without accents: "Päivä", "PAIVA" and "Päivä " are the same.</summary>
    public static string Plain(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.Replace("€", "eur", StringComparison.Ordinal).Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(c))
            {
                builder.Append(char.ToLowerInvariant(c));
            }
        }
        return builder.ToString();
    }

    /// <summary>The number, or why the text is not one.</summary>
    public static (decimal? Value, UserMessage? Problem) Number(string text, TemplateField field, TemplateNumbers numbers)
    {
        var digits = new string(text.Where(c => !char.IsWhiteSpace(c) && c != '\'').ToArray()).Replace('\u2212', '-');
        digits = Unit(digits, field.IsPercent ? ["%"] : ["€", "EUR"]);
        var negative = digits.StartsWith('-');
        if (negative || digits.StartsWith('+'))
        {
            digits = digits[1..];
        }
        if (digits.Length > 25 || !Digits().IsMatch(digits))
        {
            return (null, new UserMessage("templateNumber"));
        }
        var (plain, ambiguous) = Decimal(digits, numbers, field.IsPercent);
        if (plain is null)
        {
            return (null, new UserMessage(ambiguous ? "templateNumberTwoWays" : "templateNumber"));
        }
        var value = decimal.Parse(plain, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        value = negative ? -value : value;
        if (decimal.Round(value, field.Decimals) != value)
        {
            return field.Decimals == 0 ? (null, new UserMessage("templateWhole")) : (null, new UserMessage("templateDecimals", field.Decimals));
        }
        if (field.RefusesFractions && value is > 0 and < 1)
        {
            return (null, new UserMessage("templateFraction"));
        }
        return value < field.Min || value > field.Max ? (null, new UserMessage("templateRange", field.Min, field.Max)) : (value, null);
    }

    private static string Unit(string text, string[] units)
    {
        foreach (var unit in units)
        {
            if (text.EndsWith(unit, StringComparison.OrdinalIgnoreCase))
            {
                return text[..^unit.Length];
            }
            if (unit != "%" && text.StartsWith(unit, StringComparison.OrdinalIgnoreCase))
            {
                return text[unit.Length..];
            }
        }
        return text;
    }

    /// <summary>The digits with a decimal point and no grouping, or null; and whether there were two ways to read them.</summary>
    private static (string? Plain, bool Ambiguous) Decimal(string digits, TemplateNumbers numbers, bool isPercent)
    {
        var comma = digits.LastIndexOf(',');
        var point = digits.LastIndexOf('.');
        if (comma < 0 && point < 0)
        {
            return (digits, false);
        }
        var last = comma > point ? ',' : '.';
        var chosen = numbers switch { TemplateNumbers.Comma => ',', TemplateNumbers.Point => '.', _ => last };
        if (comma >= 0 && point >= 0)
        {
            // 1.234,50: the last one is the decimal separator, and it has to be the chosen one.
            return chosen == last ? (Ungrouped(digits, last), false) : (null, false);
        }
        if (digits.Count(c => c == last) > 1)
        {
            return numbers != TemplateNumbers.Auto && chosen == last ? (null, false) : (Ungrouped(digits, null), false);
        }
        // A percentage has no thousands: 31,125 % is one number.
        if (numbers == TemplateNumbers.Auto && !isPercent && LooksGrouped().IsMatch(digits))
        {
            return (null, true);
        }
        return chosen == last ? (digits.Replace(',', '.'), false) : (Ungrouped(digits, null), false);
    }

    /// <summary>Removes the separators between thousands, if they are where they belong.</summary>
    private static string? Ungrouped(string digits, char? separator)
    {
        var at = separator is { } c ? digits.IndexOf(c, StringComparison.Ordinal) : -1;
        var whole = at < 0 ? digits : digits[..at];
        var fraction = at < 0 ? string.Empty : digits[(at + 1)..];
        return Grouped().IsMatch(whole) && fraction.All(char.IsAsciiDigit)
            ? whole.Replace(",", string.Empty, StringComparison.Ordinal).Replace(".", string.Empty, StringComparison.Ordinal) + (at < 0 ? string.Empty : "." + fraction)
            : null;
    }

    /// <summary>The number as the receiving apps read it: "1234,50" in Finnish and "1234.50" in English. Amounts have two decimals, the others only those they need.</summary>
    public static string Write(decimal value, TemplateField field, string language)
    {
        var text = value.ToString(field.Decimals == 2 && !field.IsPercent ? "0.00" : "0.############", CultureInfo.InvariantCulture);
        return language == "fi" ? text.Replace('.', ',') : text;
    }

    /// <summary>The day, or why the text is not one. A midnight that a spreadsheet has added is left out.</summary>
    public static (DateOnly? Value, UserMessage? Problem) Date(string text, TemplateField field, TemplateDates dates, DateOnly today)
    {
        var day = Midnight().Replace(text, string.Empty);
        string[] formats = dates switch
        {
            TemplateDates.DayFirst => ["yyyy-MM-dd", "d.M.yyyy", "d/M/yyyy"],
            TemplateDates.MonthFirst => ["yyyy-MM-dd", "d.M.yyyy", "M/d/yyyy"],
            _ => ["yyyy-MM-dd", "d.M.yyyy"],
        };
        if (!DateOnly.TryParseExact(day, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var value))
        {
            return (null, new UserMessage(dates == TemplateDates.Auto && Slashes().IsMatch(day) ? "templateDateOrder" : "templateDate"));
        }
        var until = field.Until ?? today;
        return value < field.From || value > until ? (null, new UserMessage("templateRange", Write(field.From), Write(until))) : (value, null);
    }

    public static string Write(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>A code such as 6410001234567 that a spreadsheet has turned into 6.41E+12. Its digits are lost.</summary>
    public static bool IsScientific(string text) => Scientific().IsMatch(text);

    [GeneratedRegex(@"^[0-9]+([.,][0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex Digits();

    [GeneratedRegex(@"^[0-9]{1,3}(,[0-9]{3})+\z|^[0-9]{1,3}(\.[0-9]{3})+\z|^[0-9]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex Grouped();

    [GeneratedRegex(@"^[1-9][0-9]{0,2}[.,][0-9]{3}\z", RegexOptions.CultureInvariant)]
    private static partial Regex LooksGrouped();

    [GeneratedRegex(@"[T ]00:00(:00)?\z", RegexOptions.CultureInvariant)]
    private static partial Regex Midnight();

    [GeneratedRegex(@"^[0-9]{1,2}/[0-9]{1,2}/[0-9]{4}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Slashes();

    [GeneratedRegex(@"^[0-9]([.,][0-9]+)?[eE]\+?[0-9]{2}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Scientific();
}
