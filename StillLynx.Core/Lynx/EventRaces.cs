using System.Globalization;
using StillLynx.Core.Races;

namespace StillLynx.Core.Lynx;

/// <summary>A race to export: a FinishLynx event and the <c>.lif</c> files with its results. Mostly one file; a merged race can have one for each of its races.</summary>
/// <param name="Race">The results of all the files.</param>
/// <param name="LifFiles">The file names in the results folder.</param>
public sealed record EventRace(LifRace Race, EventFileMatch EventFile, IReadOnlyList<string> LifFiles)
{
    /// <summary>What tells this race from the others of the folder. A merged race keeps its key when its file is unmerged.</summary>
    public string Key { get; init; } = LifFiles[0];

    /// <summary>The race of each skater, by ID, when the results are in the file of the merged race. Empty otherwise, or if it is not known.</summary>
    public IReadOnlyDictionary<string, string> RaceOfSkater { get; init; } = new Dictionary<string, string>();

    /// <summary>The races of a merged race that have no <c>.lif</c> file: their skaters are not in the results.</summary>
    public IReadOnlyList<string> Missing { get; init; } = [];

    /// <summary>True for a merged race when nothing tells which skater is in which race.</summary>
    public bool RacesUnknown => Race.Parts.Count == 0 && MergedRace.PartsOf(Race.RaceNumber).Count > 0;
}

/// <summary>Puts the <c>.lif</c> files of the results folder with the FinishLynx events.</summary>
public static class EventRaces
{
    /// <summary>
    /// The races to export, in the order of <paramref name="races"/>. Mostly each <c>.lif</c> is a race with its own event (<see cref="EventFiles.Find"/>).
    /// When a <c>.lif</c> has no event of its own but a merged event has its race (<c>10D</c> in <c>10CD</c>), the files of that event's races are one race.
    /// The names of the <c>.evn</c> files say which events there are. Reason: the <c>.evn</c> is the file FinishLynx must open, and its name has the merged race number.
    /// </summary>
    /// <param name="lynxEvt">
    /// Gives the text of <c>Lynx.evt</c>, or null. Read only for a merged race that is not unmerged: then only that file tells which skater is in which race.
    /// </param>
    public static IReadOnlyList<EventRace> Match(IReadOnlyList<LifRace> races, IReadOnlyList<string> eventFiles, Func<string?> lynxEvt)
    {
        var merged = eventFiles
            .Select(EventFiles.KeyOf)
            .OfType<(string Race, int Round, int Heat)>()
            .Select(key => new MergedEvent(RaceNumber.Normalize(key.Race), key.Round, key.Heat))
            .Where(e => MergedRace.PartsOf(e.Number).Count > 0)
            .Distinct()
            .ToList();
        // Two merged events with the same race (15AB and 15ABC): nothing says which one the race was skated in, and the app does not guess.
        var doubtful = merged.Where(e => merged.Any(other => other != e && other.Round == e.Round && other.Heat == e.Heat && other.Parts.Intersect(e.Parts).Any())).ToHashSet();

        var rowOf = new Dictionary<LifRace, EventRace>(ReferenceEqualityComparer.Instance);
        foreach (var e in merged)
        {
            var (files, row) = Row(e, doubtful.Contains(e), races, eventFiles, lynxEvt);
            foreach (var file in files)
            {
                rowOf[file] = row!;
            }
        }

        var rows = new List<EventRace>();
        foreach (var race in races)
        {
            if (!rowOf.TryGetValue(race, out var row))
            {
                var match = EventFiles.Find(eventFiles, race);
                rows.Add(new EventRace(race,
                    match.Status == EventFileStatus.NotFound && doubtful.Any(e => e.Parts.Any(part => e.Is(race, part))) ? new EventFileMatch(EventFileStatus.Several, null) : match,
                    [race.FileName]));
            }
            else if (!rows.Contains(row, ReferenceEqualityComparer.Instance))
            {
                rows.Add(row);
            }
        }

        return rows;
    }

    /// <summary>The race of a merged event, and the files it takes from the list. No files if the event has no results yet.</summary>
    private static (IReadOnlyList<LifRace> Files, EventRace? Row) Row(MergedEvent e, bool doubtful, IReadOnlyList<LifRace> races, IReadOnlyList<string> eventFiles, Func<string?> lynxEvt)
    {
        // Two files of one race: the newest, as in GcpvLynx.
        LifRace? FileOf(string raceNumber) => races.Where(race => e.Is(race, raceNumber)).MaxBy(race => race.WriteTimeUtc);

        var mergedFile = FileOf(e.Number);
        var parts = e.Parts.Select(FileOf).OfType<LifRace>().ToList();
        if (doubtful || parts.All(part => EventFiles.Find(eventFiles, part).Status != EventFileStatus.NotFound))
        {
            // Each race with results has its own event: they were skated apart.
            parts = [];
        }

        List<LifRace> files = [.. parts, .. mergedFile is null ? (LifRace[])[] : [mergedFile]];
        if (files.Count == 0)
        {
            return ([], null);
        }

        // An unmerge takes the merged file away, so if it is there with the files of the races, FinishLynx wrote it again after the unmerge.
        // If a file of a race is newer all the same, that is the result.
        var complete = parts.Count == e.Parts.Count;
        var useMerged = mergedFile is not null && !(complete && parts.Max(part => part.WriteTimeUtc) > mergedFile.WriteTimeUtc);
        IReadOnlyList<LifRace> sources = useMerged ? [mergedFile!] : parts;
        var raceOfSkater = !useMerged ? new Dictionary<string, string>()
            : complete ? MergedRace.RacesInFiles(parts)
            : lynxEvt() is { } text ? MergedRace.RacesInLynxEvt(text, e.Number, e.Round, e.Heat)
            : new Dictionary<string, string>();
        var race = MergedRace.Combine(e.Number, sources, raceOfSkater);
        return (files, new EventRace(race, EventFiles.Find(eventFiles, new LifRace("", e.Number, "", []) { Round = e.Round, Heat = e.Heat }), [.. sources.Select(source => source.FileName)])
        {
            Key = string.Create(CultureInfo.InvariantCulture, $"{e.Number}-{e.Round}-{e.Heat}"),
            RaceOfSkater = raceOfSkater,
            Missing = useMerged ? [] : [.. e.Parts.Where(part => !parts.Any(file => e.Is(file, part)))],
        });
    }

    private sealed record MergedEvent(string Number, int Round, int Heat)
    {
        public IReadOnlyList<string> Parts { get; } = MergedRace.PartsOf(Number);

        /// <summary>True if the file has the race with this number, in the round and heat of the event.</summary>
        public bool Is(LifRace race, string raceNumber) =>
            RaceNumber.Comparer.Compare(race.RaceNumber, raceNumber) == 0 && (race.Round ?? 1) == Round && (race.Heat ?? 1) == Heat;

        public bool Equals(MergedEvent? other) => other is not null && Number == other.Number && Round == other.Round && Heat == other.Heat;

        public override int GetHashCode() => HashCode.Combine(Number, Round, Heat);
    }
}

/// <summary>
/// The text of <c>Lynx.evt</c> in the events folder, read again only when the file changes.
/// A read that fails gives the last text. Reason: GcpvLynx can be writing the file.
/// </summary>
public sealed class LynxEvtFile(string folder)
{
    private (long Length, DateTime WriteTimeUtc)? _signature;
    private string? _text;

    public string Folder { get; } = folder;

    public string? Read()
    {
        try
        {
            var file = new FileInfo(Path.Combine(Folder, "Lynx.evt"));
            if (file.Exists && (file.Length, file.LastWriteTimeUtc) is var signature && signature != _signature)
            {
                // Shared with a writer. Reason: this read must never stop GcpvLynx from replacing the file.
                using var input = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var memory = new MemoryStream();
                input.CopyTo(memory);
                _text = LifFile.Decode(memory.ToArray()).Text;
                _signature = signature;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The last text. The next scan reads it again.
        }

        return _text;
    }
}
