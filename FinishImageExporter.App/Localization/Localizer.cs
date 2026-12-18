using System.Globalization;
using System.Resources;
using CommunityToolkit.Mvvm.ComponentModel;

namespace FinishImageExporter.App.Localization;

/// <summary>UI text in the selected language. Bind to it with an indexer: <c>{Binding L[MenuFile]}</c>.</summary>
public sealed class Localizer : ObservableObject
{
    public static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");
    public static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr");

    private static readonly ResourceManager Strings = new("FinishImageExporter.App.Localization.Strings", typeof(Localizer).Assembly);

    public CultureInfo Culture { get; private set; } = English;

    /// <summary>The text for <paramref name="key"/>, or the key in brackets if there is no text for it.</summary>
    public string this[string key] => Strings.GetString(key, Culture) ?? $"[{key}]";

    /// <summary>The text for <paramref name="key"/> with <paramref name="args"/> in its <c>{0}</c>, <c>{1}</c>, ….</summary>
    public string Format(string key, params object?[] args) => string.Format(Culture, this[key], args);

    /// <summary>
    /// A local time with the clock of the language, with seconds: <c>3:12:09 PM</c> in English, <c>15:12:09</c> in French.
    /// Reason: English readers in Canada expect a 12-hour clock, and Quebec French uses a 24-hour clock.
    /// </summary>
    public string Time(DateTime localTime) => localTime.ToString("T", Culture);

    public void SetCulture(CultureInfo culture)
    {
        Culture = culture;
        // Tells indexer bindings ({Binding L[Key]}) to read their text again.
        OnPropertyChanged("Item[]");
    }
}
