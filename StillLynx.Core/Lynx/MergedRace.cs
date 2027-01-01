using StillLynx.Core.Races;

namespace StillLynx.Core.Lynx;

/// <summary>
/// Merged races. GcpvLynx can merge a race with one skater into the race before it, so FinishLynx times them as one event:
/// <c>10C</c> and <c>10D</c> are the event <c>10CD</c>. After the race it unmerges <c>10CD-1-01.lif</c> into <c>10C-1-01.lif</c> and <c>10D-1-01.lif</c>,
/// with the lanes and places of each race. FinishLynx still has only the event <c>10CD</c>, with everyone in its image.
/// </summary>
public static class MergedRace
{
    /// <summary>
    /// The races merged into a race number: <c>10C</c> and <c>10D</c> for <c>10CD</c>. Empty if it is not a merged race number.
    /// The letters are in order, as GcpvLynx merges a race only into one before it. Reason: a race typed by hand, such as <c>12SF</c>, is not a merged race.
    /// </summary>
    public static IReadOnlyList<string> PartsOf(string raceNumber)
    {
        var number = RaceNumber.Normalize(raceNumber);
        var series = new string(number.TakeWhile(char.IsAsciiDigit).ToArray());
        var letters = number[series.Length..];
        return series.Length > 0 && letters.Length > 1 && letters.All(char.IsAsciiLetterUpper) && letters.Zip(letters.Skip(1)).All(pair => pair.First < pair.Second)
            ? [.. letters.Select(letter => series + letter)]
            : [];
    }

    /// <summary>
    /// The race of each skater, by ID, from the block of a merged race in <c>Lynx.evt</c>. Empty if the file does not have the race.
    /// GcpvLynx adds each lone skater after the skaters of the race before, so the last skater of <c>10CD</c> is the one of <c>10D</c>, and the others are in <c>10C</c>.
    /// </summary>
    /// <param name="lynxEvt">The text of <c>Lynx.evt</c>: a race line (<c>10CD,,,title,…</c>), then a line for each skater (<c>,ID,lane,…</c>).</param>
    public static IReadOnlyDictionary<string, string> RacesInLynxEvt(string lynxEvt, string raceNumber, int round, int heat)
    {
        var races = new Dictionary<string, string>(StringComparer.Ordinal);
        var parts = PartsOf(raceNumber);
        var ids = new List<string>();
        var inRace = false;
        foreach (var line in LifFile.Lines(lynxEvt).Where(line => !line.StartsWith(';')))
        {
            var fields = LifFile.Fields(line);
            if (fields[0].Trim().Length > 0)
            {
                if (inRace)
                {
                    break;
                }

                inRace = RaceNumber.Comparer.Compare(fields[0], raceNumber) == 0 && NumberOrOne(fields, 1) == round && NumberOrOne(fields, 2) == heat;
            }
            else if (inRace && fields.Count > 1 && fields[1].Trim() is { Length: > 0 } id)
            {
                ids.Add(id);
            }
        }

        if (parts.Count == 0 || ids.Count < parts.Count)
        {
            return races;
        }

        var inFirst = ids.Count - (parts.Count - 1);
        for (var i = 0; i < ids.Count; i++)
        {
            races.TryAdd(ids[i], parts[Math.Max(0, i - inFirst + 1)]);
        }

        return races;
    }

    /// <summary>The race of each skater, by ID, from the files of the races themselves.</summary>
    public static IReadOnlyDictionary<string, string> RacesInFiles(IEnumerable<LifRace> parts)
    {
        var races = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (part, id) in parts.SelectMany(part => part.Results.Select(result => (part, result.Id))).Where(pair => pair.Id.Length > 0))
        {
            races.TryAdd(id, RaceNumber.Normalize(part.RaceNumber));
        }

        return races;
    }

    /// <summary>
    /// One race from the files of a merged race: the file of the merged race itself (<c>10CD</c>), or the files of its races (<c>10C</c> and <c>10D</c>),
    /// with the race of each skater in <see cref="LifResult.Race"/>. The results stay in the order of the files, as they are written there.
    /// The one file of a race that is not merged comes back as it is.
    /// </summary>
    /// <param name="raceOfSkater">For the file of the merged race: the race of each skater by ID. Empty if it is not known; then the result has no <see cref="LifRace.Parts"/>.</param>
    public static LifRace Combine(string raceNumber, IReadOnlyList<LifRace> files, IReadOnlyDictionary<string, string> raceOfSkater)
    {
        var parts = PartsOf(raceNumber);
        if (parts.Count == 0)
        {
            return files[0];
        }

        if (files.Count == 1 && RaceNumber.Comparer.Compare(files[0].RaceNumber, raceNumber) == 0)
        {
            return raceOfSkater.Count == 0
                ? files[0]
                : files[0] with { Parts = parts, Results = [.. files[0].Results.Select(result => result with { Race = raceOfSkater.GetValueOrDefault(result.Id, "") })] };
        }

        return files[0] with
        {
            RaceNumber = RaceNumber.Normalize(raceNumber),
            Parts = parts,
            Results = [.. files.SelectMany(file => file.Results.Select(result => result with { Race = RaceNumber.Normalize(file.RaceNumber) }))],
            WriteTimeUtc = files.Max(file => file.WriteTimeUtc),
        };
    }

    private static int NumberOrOne(List<string> fields, int index) => index < fields.Count && int.TryParse(fields[index], out var number) ? number : 1;
}
