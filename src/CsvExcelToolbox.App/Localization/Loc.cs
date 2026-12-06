using System.ComponentModel;
using System.Globalization;
using Avalonia.Data;
using Avalonia.Markup.Xaml;
using CsvExcelToolbox.Core;

namespace CsvExcelToolbox.App.Localization;

/// <summary>
/// The texts of the user interface in the chosen language. Views bind to the indexer, so changing the language
/// updates every text at once.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Instance { get; } = new();

    public static IReadOnlyList<string> Languages { get; } = ["en", "fi"];

    private IReadOnlyDictionary<string, string> _texts = Strings.English;

    private Loc()
    {
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>"en" or "fi".</summary>
    public string Language { get; private set; } = "en";

    /// <summary>The culture of the language, for formatting numbers in messages.</summary>
    public CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo("en-US");

    public string this[string key] => _texts.TryGetValue(key, out var text) ? text : Strings.English.TryGetValue(key, out var english) ? english : key;

    public void SetLanguage(string language)
    {
        language = Languages.Contains(language) ? language : "en";
        Language = language;
        _texts = language == "fi" ? Strings.Finnish : Strings.English;
        Culture = CultureInfo.GetCultureInfo(language == "fi" ? "fi-FI" : "en-US");
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Raised after the language has changed, for texts that are built in code.</summary>
    public event EventHandler? LanguageChanged;

    /// <summary>The language for a culture: Finnish for Finnish, otherwise English.</summary>
    public static string LanguageFor(CultureInfo culture) => culture.TwoLetterISOLanguageName == "fi" ? "fi" : "en";

    public string Format(string key, params object[] args) => string.Format(Culture, this[key], args.Select(FormatArg).ToArray());

    public string Format(UserMessage message) => Format(message.Key, message.Args);

    private object FormatArg(object arg) => arg switch
    {
        int or long => string.Format(Culture, "{0:N0}", arg),
        _ => arg,
    };
}

/// <summary>A translated text in XAML: <c>Text="{l:T Open}"</c>.</summary>
public sealed class TExtension(string key) : MarkupExtension
{
    public string Key { get; } = key;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new ReflectionBinding($"[{Key}]") { Source = Loc.Instance, Mode = BindingMode.OneWay };
}
