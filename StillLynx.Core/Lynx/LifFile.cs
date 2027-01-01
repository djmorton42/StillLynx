using System.Globalization;
using System.Text;

namespace StillLynx.Core.Lynx;

/// <summary>A FinishLynx result file (<c>.lif</c>) for one race.</summary>
/// <param name="FileName">The file name, for example <c>01A-1-01.lif</c>.</param>
/// <param name="RaceNumber">The race number in the first line, for example <c>1A</c>.</param>
/// <param name="EventName">The event name in the first line.</param>
public sealed record LifRace(string FileName, string RaceNumber, string EventName, IReadOnlyList<LifResult> Results)
{
    /// <summary>The round in the first line, or null if it is not a number.</summary>
    public int? Round { get; init; }

    /// <summary>The heat in the first line, or null if it is not a number.</summary>
    public int? Heat { get; init; }

    /// <summary>The results with a time: the skaters that get a line on the finish image.</summary>
    public IEnumerable<LifResult> Finishers => Results.Where(result => result.TimeValue is not null);

    /// <summary>The write time of the file when it was read, or null if it is not known.</summary>
    public DateTime? WriteTimeUtc { get; init; }

    /// <summary>
    /// The races of a merged race (<c>10C</c> and <c>10D</c> for <c>10CD</c>), when it is known which skater is in which: <see cref="LifResult.Race"/>.
    /// Empty for other races. See <see cref="MergedRace"/>.
    /// </summary>
    public IReadOnlyList<string> Parts { get; init; } = [];

    /// <summary>Equal races have equal results and parts. Reason: a record compares lists by reference, and a merged race is put together again at each scan.</summary>
    public bool Equals(LifRace? other) =>
        other is not null && FileName == other.FileName && RaceNumber == other.RaceNumber && EventName == other.EventName
        && Round == other.Round && Heat == other.Heat && WriteTimeUtc == other.WriteTimeUtc
        && Parts.SequenceEqual(other.Parts) && Results.SequenceEqual(other.Results);

    public override int GetHashCode() => HashCode.Combine(FileName, RaceNumber, EventName, Round, Heat, WriteTimeUtc);
}

/// <summary>One line of results in a <c>.lif</c> file.</summary>
/// <param name="Place">The place as FinishLynx writes it: a number, a code such as <c>DNF</c>, or empty.</param>
/// <param name="Id">The FinishLynx ID: the helmet number or the SSC number, as text. See <see cref="LynxId"/>.</param>
/// <param name="Time">The time as FinishLynx writes it, for example <c>1:04.989</c>.</param>
/// <param name="Delta">The time after the skater before.</param>
public sealed record LifResult(string Place, string Id, int? Lane, string LastName, string FirstName, string Affiliation, string Time, string Delta)
{
    /// <summary>The place as a number, or null for a code or an empty place. Reason: sorting.</summary>
    public int? PlaceNumber => int.TryParse(Place, NumberStyles.None, CultureInfo.InvariantCulture, out var place) ? place : null;

    /// <summary>The ID as a number, or null if it is not one. Reason: sorting.</summary>
    public int? IdNumber => int.TryParse(Id, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;

    /// <summary>The time, or null if there is none. Reason: sorting.</summary>
    public TimeSpan? TimeValue => LifFile.ParseTime(Time);

    /// <summary>The splits (field 11), in order: <c>15.933 (15.933),28.563 (12.630),…</c>. Empty if there are none.</summary>
    public IReadOnlyList<LifSplit> Splits { get; init; } = [];

    /// <summary>The race of the skater in a merged race, for example <c>10D</c> in <c>10CD</c>. Empty if the race is not merged, or it is not known.</summary>
    public string Race { get; init; } = "";

    /// <summary>Equal results have equal fields and equal splits. Reason: a record compares the split list by reference.</summary>
    public bool Equals(LifResult? other) =>
        other is not null && Place == other.Place && Id == other.Id && Lane == other.Lane && LastName == other.LastName && FirstName == other.FirstName
        && Affiliation == other.Affiliation && Time == other.Time && Delta == other.Delta && Race == other.Race && Splits.SequenceEqual(other.Splits);

    public override int GetHashCode() => HashCode.Combine(Place, Id, Lane, LastName, FirstName, Affiliation, Time, Delta);

    /// <summary>The last split with a time, or null. Reason: its line shows how far the split timing is from the photo finish.</summary>
    public LifSplit? LastSplit => Splits.LastOrDefault(split => split.TimeValue is not null);
}

/// <summary>A split of a result: the time from the start, and the lap time (the time since the split before).</summary>
public sealed record LifSplit(string Time, string Lap)
{
    public TimeSpan? TimeValue => LifFile.ParseTime(Time);

    /// <summary>The splits of a <c>.lif</c> field: items apart by commas, each <c>time (lap)</c> or <c>time</c>.</summary>
    public static IReadOnlyList<LifSplit> ParseList(string field) =>
    [
        .. field.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(item =>
        {
            var open = item.IndexOf('(', StringComparison.Ordinal);
            return open < 0
                ? new LifSplit(item, "")
                : new LifSplit(item[..open].Trim(), item[(open + 1)..].TrimEnd(')').Trim());
        }),
    ];
}

/// <summary>Reads FinishLynx result files.</summary>
public static class LifFile
{
    /// <summary>Reads the text of a <c>.lif</c> file. The first line is the race. Each other line is a result: place, ID, lane, last name, first name, affiliation, time, license, delta, reaction time, splits.</summary>
    public static LifRace Parse(string fileName, string text)
    {
        var lines = Lines(text).Select(Fields).ToList();
        var header = lines.FirstOrDefault() ?? [];
        var results = lines.Skip(1).Select(fields => new LifResult(
            Place: Field(fields, 0),
            Id: Field(fields, 1).Trim(),
            Lane: Number(Field(fields, 2)),
            LastName: Field(fields, 3),
            FirstName: Field(fields, 4),
            Affiliation: Field(fields, 5),
            Time: Field(fields, 6),
            Delta: Field(fields, 8))
        {
            Splits = LifSplit.ParseList(Field(fields, 10)),
        });
        return new LifRace(fileName, Field(header, 0), Field(header, 3), [.. results])
        {
            Round = Number(Field(header, 1)),
            Heat = Number(Field(header, 2)),
        };
    }

    /// <summary>The races in race number order. Files without a race number are last, by file name.</summary>
    public static IReadOnlyList<LifRace> InRaceOrder(IEnumerable<LifRace> races) =>
        races
            .OrderBy(race => race.RaceNumber.Length == 0)
            .ThenBy(race => Number(new string(race.RaceNumber.TakeWhile(char.IsAsciiDigit).ToArray())))
            .ThenBy(race => race.RaceNumber, StringComparer.Ordinal)
            .ThenBy(race => race.FileName, StringComparer.Ordinal)
            .ToList();

    /// <summary>A time such as <c>44.978</c> or <c>1:04.989</c>, or null if it is not a time.</summary>
    public static TimeSpan? ParseTime(string text)
    {
        var parts = text.Split(':');
        if (!decimal.TryParse(parts[^1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var seconds))
        {
            return null;
        }

        // Hours and minutes: each part is 60 of the next part.
        var minutes = 0m;
        foreach (var part in parts[..^1])
        {
            if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                return null;
            }

            minutes = minutes * 60 + number;
        }

        return TimeSpan.FromMilliseconds((double)((minutes * 60 + seconds) * 1000));
    }

    /// <summary>
    /// The text of the file. A byte order mark gives the encoding (UTF-8 or UTF-16).
    /// Without one, the text is UTF-8 if it is valid UTF-8, otherwise Latin-1. Reason: FinishLynx writes Unicode or single-byte files.
    /// </summary>
    /// <returns>The text, and the encoding that writes the same kind of file (with the byte order mark if the file has one).</returns>
    public static (string Text, Encoding Encoding) Decode(byte[] bytes)
    {
        using var reader = new StreamReader(new MemoryStream(bytes), Encoding.GetEncoding(Encoding.UTF8.CodePage, EncoderFallback.ReplacementFallback, DecoderFallback.ExceptionFallback), detectEncodingFromByteOrderMarks: true);
        try
        {
            var text = reader.ReadToEnd();
            var encoding = reader.CurrentEncoding;
            return (text, bytes.AsSpan().StartsWith(encoding.Preamble) ? encoding : new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
        catch (DecoderFallbackException)
        {
            return (Encoding.Latin1.GetString(bytes), Encoding.Latin1);
        }
    }

    /// <summary>The lines of a <c>.lif</c> file that are not empty, without line ends. <see cref="Parse"/> reads the same lines.</summary>
    internal static List<string> Lines(string text) => text.Split('\n').Select(line => line.TrimEnd('\r')).Where(line => line.Length > 0).ToList();

    /// <summary>The fields of a CSV line. A field in double quotes can hold commas; two double quotes are one.</summary>
    internal static List<string> Fields(string line)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (quoted && c == '"' && i + 1 < line.Length && line[i + 1] == '"')
            {
                field.Append('"');
                i++;
            }
            else if (c == '"')
            {
                quoted = !quoted;
            }
            else if (c == ',' && !quoted)
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else
            {
                field.Append(c);
            }
        }

        fields.Add(field.ToString());
        return fields;
    }

    private static string Field(List<string> fields, int index) => index < fields.Count ? fields[index].Trim() : "";

    private static int? Number(string text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;
}
