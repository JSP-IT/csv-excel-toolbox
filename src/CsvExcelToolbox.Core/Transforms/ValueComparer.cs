using System.Globalization;

namespace CsvExcelToolbox.Core.Transforms;

/// <summary>
/// Compares cell values as numbers, dates or text. In <see cref="SortMode.Auto"/>, two numbers compare as numbers,
/// two dates as dates, numbers come before text, and text compares alphabetically in the user's language (so in
/// Finnish, Å, Ä and Ö come after Z).
/// </summary>
public sealed class ValueComparer(CultureInfo culture, SortMode mode, bool ignoreCase) : IComparer<string>
{
    private static readonly string[] IsoFormats =
    [
        "yyyy-MM-dd", "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss",
        "yyyy-MM-ddTHH:mm:ss.FFFFFFF", "yyyy-MM-ddTHH:mm:ssZ", "yyyy-MM-ddTHH:mm:ss.FFFFFFFZ",
    ];

    private readonly CompareInfo _compare = culture.CompareInfo;
    private readonly CompareOptions _options = ignoreCase ? CompareOptions.IgnoreCase : CompareOptions.None;

    public int Compare(string? x, string? y)
    {
        x ??= string.Empty;
        y ??= string.Empty;
        switch (mode)
        {
            case SortMode.Text:
                return CompareText(x, y);
            case SortMode.Number:
                return CompareTyped(x, y, TryParseNumber);
            case SortMode.Date:
                return CompareTyped(x, y, TryParseDate);
            default:
                var xIsNumber = TryParseNumber(x, out var xn);
                var yIsNumber = TryParseNumber(y, out var yn);
                if (xIsNumber && yIsNumber)
                {
                    return xn.CompareTo(yn);
                }
                if (TryParseDate(x, out var xd) && TryParseDate(y, out var yd))
                {
                    return xd.CompareTo(yd);
                }
                if (xIsNumber != yIsNumber)
                {
                    return xIsNumber ? -1 : 1;
                }
                return CompareText(x, y);
        }
    }

    private delegate bool Parser(string value, out double result);

    private int CompareTyped(string x, string y, Parser parse)
    {
        var xOk = parse(x, out var xv);
        var yOk = parse(y, out var yv);
        if (xOk && yOk)
        {
            return xv.CompareTo(yv);
        }
        if (xOk != yOk)
        {
            return xOk ? -1 : 1;
        }
        return CompareText(x, y);
    }

    private int CompareText(string x, string y)
    {
        var c = _compare.Compare(x, y, _options);
        return c != 0 ? c : string.CompareOrdinal(x, y);
    }

    /// <summary>A number written with a decimal point, or as the user's language writes it (for example 1 234,5 in Finnish).</summary>
    public bool TryParseNumber(string value, out double result)
    {
        var text = value.Trim();
        if (text.Length == 0)
        {
            result = 0;
            return false;
        }
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out result)
            || double.TryParse(text.Replace('\u00A0', ' ').Replace('\u202F', ' '), NumberStyles.Number, culture, out result);
    }

    /// <summary>A date in ISO 8601 or in the user's language (for example 24.12.2026 in Finnish), as days.</summary>
    public bool TryParseDate(string value, out double result)
    {
        var text = value.Trim();
        result = 0;
        if (text.Length < 6 || !text.Any(char.IsAsciiDigit))
        {
            return false;
        }
        if (DateTime.TryParseExact(text, IsoFormats, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var date)
            || DateTime.TryParse(text, culture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out date))
        {
            result = date.Ticks / (double)TimeSpan.TicksPerDay;
            return true;
        }
        return false;
    }
}
