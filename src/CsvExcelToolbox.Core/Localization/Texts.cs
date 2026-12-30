using System.Globalization;

namespace CsvExcelToolbox.Core.Localization;

/// <summary>The texts of <see cref="Strings"/> in one language, with numbers written as the language writes them.</summary>
public sealed class Texts
{
    private readonly IReadOnlyDictionary<string, string> _texts;

    /// <param name="language">"en" or "fi". Other languages get English.</param>
    public Texts(string language)
    {
        Language = Languages.Contains(language) ? language : "en";
        _texts = Language == "fi" ? Strings.Finnish : Strings.English;
        Culture = CultureInfo.GetCultureInfo(Language == "fi" ? "fi-FI" : "en-US");
    }

    public static IReadOnlyList<string> Languages { get; } = ["en", "fi"];

    /// <summary>"en" or "fi".</summary>
    public string Language { get; }

    /// <summary>The culture of the language, for formatting numbers in messages.</summary>
    public CultureInfo Culture { get; }

    public string this[string key] => _texts.TryGetValue(key, out var text) ? text : Strings.English.TryGetValue(key, out var english) ? english : key;

    /// <summary>The language for a culture: Finnish for Finnish, otherwise English.</summary>
    public static string LanguageFor(CultureInfo culture) => culture.TwoLetterISOLanguageName == "fi" ? "fi" : "en";

    public string Format(string key, params object[] args) => string.Format(Culture, this[key], args.Select(FormatArg).ToArray());

    public string Format(UserMessage message) => Format(message.Key, message.Args);

    private object FormatArg(object arg) => arg switch
    {
        int or long => string.Format(Culture, "{0:N0}", arg),
        decimal number => number.ToString("#,0.############", Culture),
        UserMessage message => Format(message),
        _ => arg,
    };
}
