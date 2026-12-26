using System.ComponentModel;
using System.Globalization;
using Avalonia.Data;
using Avalonia.Markup.Xaml;
using CsvExcelToolbox.Core;
using CsvExcelToolbox.Core.Localization;

namespace CsvExcelToolbox.App.Localization;

/// <summary>
/// The texts of the user interface in the chosen language. Views bind to the indexer, so changing the language
/// updates every text at once.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Instance { get; } = new();

    private Texts _texts = new("en");

    private Loc()
    {
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>"en" or "fi".</summary>
    public string Language => _texts.Language;

    /// <summary>The culture of the language, for formatting numbers in messages.</summary>
    public CultureInfo Culture => _texts.Culture;

    public string this[string key] => _texts[key];

    public void SetLanguage(string language)
    {
        _texts = new Texts(language);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Raised after the language has changed, for texts that are built in code.</summary>
    public event EventHandler? LanguageChanged;

    /// <summary>The language for a culture: Finnish for Finnish, otherwise English.</summary>
    public static string LanguageFor(CultureInfo culture) => Texts.LanguageFor(culture);

    public string Format(string key, params object[] args) => _texts.Format(key, args);

    public string Format(UserMessage message) => _texts.Format(message);
}

/// <summary>A translated text in XAML: <c>Text="{l:T Open}"</c>.</summary>
public sealed class TExtension(string key) : MarkupExtension
{
    public string Key { get; } = key;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new ReflectionBinding($"[{Key}]") { Source = Loc.Instance, Mode = BindingMode.OneWay };
}
