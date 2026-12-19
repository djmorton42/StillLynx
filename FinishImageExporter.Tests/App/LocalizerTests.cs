using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;
using FinishImageExporter.App.Localization;

namespace FinishImageExporter.Tests.App;

public class LocalizerTests
{
    private static readonly ResourceManager Resources = new("FinishImageExporter.App.Localization.Strings", typeof(Localizer).Assembly);

    [Fact]
    public void Every_english_text_has_a_french_translation()
    {
        var englishKeys = Keys(CultureInfo.InvariantCulture);

        Assert.NotEmpty(englishKeys);
        Assert.Equal(englishKeys, Keys(Localizer.French));
    }

    [Fact]
    public void Shows_english_text_until_the_language_changes_to_french()
    {
        var localizer = new Localizer();
        Assert.Equal("_File", localizer["MenuFile"]);

        localizer.SetCulture(Localizer.French);

        Assert.Equal("_Fichier", localizer["MenuFile"]);
    }

    [Fact]
    public void Text_without_a_translation_shows_its_key_in_brackets() => Assert.Equal("[NoSuchText]", new Localizer()["NoSuchText"]);

    [Fact]
    public void Changing_the_language_tells_bound_ui_text_to_update()
    {
        var localizer = new Localizer();
        var changed = new List<string?>();
        localizer.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        localizer.SetCulture(Localizer.French);

        Assert.Contains("Item[]", changed);
    }

    [Fact]
    public void The_placeholders_of_each_text_are_the_same_in_both_languages()
    {
        var english = Set(CultureInfo.InvariantCulture);
        var french = Set(Localizer.French);

        var different = english.Keys.Where(key => Placeholders(english[key]) != Placeholders(french[key]));

        Assert.Empty(different);
    }

    // Quebec (OQLF) typography: a non-breaking space before ":" and inside « », no space between a word and "?", "!" or ";".
    // A drive letter's colon (C:\) is part of a path, not punctuation.
    [Fact]
    public void French_text_follows_quebec_spacing()
    {
        var wrong = Set(Localizer.French)
            .Where(entry => Regex.IsMatch(entry.Value, "[^\u00A0]:(?!\\\\)|^:|[\\w}]\\s[?!;]|«(?!\u00A0)|(?<!\u00A0)»|’"))
            .Select(entry => $"{entry.Key}: {entry.Value}");

        Assert.Empty(wrong);
    }

    private static string Placeholders(string text) => string.Join(",", Regex.Matches(text, @"\{\d+\}").Select(m => m.Value).Order());

    private static Dictionary<string, string> Set(CultureInfo culture) =>
        Resources.GetResourceSet(culture, createIfNotExists: true, tryParents: false)!.Cast<DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!);

    private static SortedSet<string> Keys(CultureInfo culture) => new(Set(culture).Keys);
}
