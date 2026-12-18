using System.Globalization;
using System.Text.RegularExpressions;
using FinishImageExporter.Core.Races;

namespace FinishImageExporter.Core.Lynx;

/// <summary>Whether a race has its FinishLynx event file.</summary>
public enum EventFileStatus
{
    Found,
    NotFound,

    /// <summary>More than one <c>.evn</c> names the race. The app does not guess which one.</summary>
    Several,
}

/// <summary>The event file of a race: <see cref="Path"/> is set only when <see cref="Status"/> is <see cref="EventFileStatus.Found"/>.</summary>
public sealed record EventFileMatch(EventFileStatus Status, string? Path);

/// <summary>
/// FinishLynx event files. A race is <c>&lt;title&gt; (&lt;race&gt;-&lt;round&gt;-&lt;heat&gt;).evn</c> plus one image file per camera with the same base name:
/// <c>.i01</c>, <c>.i02</c>, …
/// </summary>
public static partial class EventFiles
{
    /// <summary>The race, round and heat in the name of an event file, or null if the name does not end with <c>(race-round-heat).evn</c>.</summary>
    public static (string Race, int Round, int Heat)? KeyOf(string fileName)
    {
        var match = KeyPattern().Match(System.IO.Path.GetFileName(fileName));
        if (!match.Success)
        {
            return null;
        }

        return (match.Groups["race"].Value,
            int.Parse(match.Groups["round"].Value, CultureInfo.InvariantCulture),
            int.Parse(match.Groups["heat"].Value, CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// The event file of a race among <paramref name="eventFiles"/>: the one whose name ends with <c>(race-round-heat).evn</c>.
    /// Race numbers compare with the <see cref="RaceNumber"/> rules, round and heat as numbers (<c>1</c> is <c>01</c>).
    /// Reason: the title before the parentheses can change.
    /// </summary>
    public static EventFileMatch Find(IEnumerable<string> eventFiles, LifRace race)
    {
        if (race.RaceNumber.Length == 0)
        {
            return new EventFileMatch(EventFileStatus.NotFound, null);
        }

        var round = race.Round ?? 1;
        var heat = race.Heat ?? 1;
        var matches = eventFiles
            .Where(path => KeyOf(path) is { } key
                           && RaceNumber.Comparer.Compare(key.Race, race.RaceNumber) == 0
                           && key.Round == round
                           && key.Heat == heat)
            .Take(2)
            .ToList();
        return matches.Count switch
        {
            0 => new EventFileMatch(EventFileStatus.NotFound, null),
            1 => new EventFileMatch(EventFileStatus.Found, matches[0]),
            _ => new EventFileMatch(EventFileStatus.Several, null),
        };
    }

    /// <summary>The <c>.evn</c> files of a folder (not of its subfolders).</summary>
    /// <exception cref="IOException">The folder cannot be read.</exception>
    public static IReadOnlyList<string> List(string folder) =>
        Directory.EnumerateFiles(folder, "*.evn").Where(path => path.EndsWith(".evn", StringComparison.OrdinalIgnoreCase)).ToList();

    /// <summary>The image files of an event: <c>&lt;same base name&gt;.iNN</c> next to it, in camera order.</summary>
    public static IReadOnlyList<string> ImageFiles(string eventFile)
    {
        var folder = System.IO.Path.GetDirectoryName(eventFile) ?? ".";
        var baseName = System.IO.Path.GetFileNameWithoutExtension(eventFile);
        return Directory.EnumerateFiles(folder)
            .Where(path => System.IO.Path.GetFileNameWithoutExtension(path) == baseName && ImageExtension().IsMatch(System.IO.Path.GetExtension(path)))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    [GeneratedRegex(@"\((?<race>[^()]+?)-(?<round>\d+)-(?<heat>\d+)\)\.evn$", RegexOptions.IgnoreCase)]
    private static partial Regex KeyPattern();

    [GeneratedRegex(@"^\.i\d\d$", RegexOptions.IgnoreCase)]
    private static partial Regex ImageExtension();
}
