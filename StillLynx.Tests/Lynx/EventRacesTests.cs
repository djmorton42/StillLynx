using StillLynx.Core.Lynx;

namespace StillLynx.Tests.Lynx;

public class EventRacesTests
{
    private const string LynxEvt = "10CD,,,Final\r\n,12,1\r\n,16,2\r\n,44,3\r\n";

    private static readonly DateTime Noon = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);

    private static LifRace Race(string number, int minute = 0, params string[] ids) =>
        new($"{number}-1-01.lif", number, "Final", [.. ids.Select((id, i) => new LifResult($"{i + 1}", id, i + 1, "L" + id, "F", "", $"1:0{i}.000", ""))])
        {
            Round = 1,
            Heat = 1,
            WriteTimeUtc = Noon.AddMinutes(minute),
        };

    private static IReadOnlyList<EventRace> Match(IReadOnlyList<LifRace> races, params string[] events) =>
        EventRaces.Match(LifFile.InRaceOrder(races), events, () => LynxEvt);

    private static IEnumerable<string> Skaters(EventRace race) => race.Race.Results.Select(result => $"{result.Race}:{result.Id}");

    [Fact]
    public void Races_with_their_own_event_stay_apart_and_Lynx_evt_is_not_read()
    {
        var rows = EventRaces.Match([Race("10C"), Race("10D")], ["a (10C-1-1).evn", "a (10D-1-1).evn"], () => throw new InvalidOperationException());

        Assert.Equal([("10C", EventFileStatus.Found), ("10D", EventFileStatus.Found)], rows.Select(row => (row.Race.RaceNumber, row.EventFile.Status)));
    }

    [Fact]
    public void The_files_of_an_unmerged_race_are_one_race_with_the_merged_event()
    {
        var rows = Match([Race("10B"), Race("10C", 1, "12", "16"), Race("10D", 2, "44"), Race("11A")], "a (10B-1-1).evn", "a (10CD-1-1).evn", "a (11A-1-1).evn");

        Assert.Equal(["10B", "10CD", "11A"], rows.Select(row => row.Race.RaceNumber));
        var merged = rows[1];
        Assert.Equal("a (10CD-1-1).evn", merged.EventFile.Path);
        Assert.Equal(["10C-1-01.lif", "10D-1-01.lif"], merged.LifFiles);
        Assert.Equal(["10C", "10D"], merged.Race.Parts);
        Assert.Equal(["10C:12", "10C:16", "10D:44"], Skaters(merged));
        Assert.Equal(Noon.AddMinutes(2), merged.Race.WriteTimeUtc);
        Assert.Empty(merged.Missing);
    }

    [Fact]
    public void A_race_that_is_still_merged_takes_the_race_of_each_skater_from_Lynx_evt()
    {
        var row = Assert.Single(Match([Race("10CD", 0, "44", "12", "16")], "a (10CD-1-1).evn"));

        Assert.Equal(["10D:44", "10C:12", "10C:16"], Skaters(row));
        Assert.False(row.RacesUnknown);
    }

    [Fact]
    public void A_merged_race_that_is_not_in_Lynx_evt_is_one_race_with_the_races_not_known()
    {
        var row = Assert.Single(EventRaces.Match([Race("10CD", 0, "44", "12")], ["a (10CD-1-1).evn"], () => null));

        Assert.True(row.RacesUnknown);
        Assert.Empty(row.Race.Parts);
        Assert.Equal(EventFileStatus.Found, row.EventFile.Status);
    }

    [Fact]
    public void The_key_stays_when_the_file_is_unmerged() =>
        Assert.Equal(
            Match([Race("10CD", 0, "44", "12")], "a (10CD-1-1).evn")[0].Key,
            Match([Race("10C", 1, "12"), Race("10D", 1, "44")], "a (10CD-1-1).evn")[0].Key);

    [Fact]
    public void A_merged_file_written_again_after_the_unmerge_has_the_results_and_the_races_files_say_who_is_where()
    {
        var races = new[] { Race("10C", 1, "12", "16"), Race("10D", 1, "44"), Race("10CD", 5, "16", "44", "12") };

        var row = Assert.Single(EventRaces.Match(LifFile.InRaceOrder(races), ["a (10CD-1-1).evn"], () => null));

        Assert.Equal(["10CD-1-01.lif"], row.LifFiles);
        Assert.Equal(["10C:16", "10D:44", "10C:12"], Skaters(row));
    }

    [Fact]
    public void A_race_without_its_file_is_missing()
    {
        var row = Assert.Single(Match([Race("10C", 1, "12", "16")], "a (10CD-1-1).evn"));

        Assert.Equal(("10CD", "10D"), (row.Race.RaceNumber, Assert.Single(row.Missing)));
    }

    [Fact]
    public void Two_merged_events_with_the_same_race_are_not_guessed()
    {
        var rows = Match([Race("15A"), Race("15B")], "a (15AB-1-1).evn", "a (15ABC-1-1).evn");

        Assert.Equal([("15A", EventFileStatus.Several), ("15B", EventFileStatus.Several)], rows.Select(row => (row.Race.RaceNumber, row.EventFile.Status)));
    }

    [Fact]
    public void A_merged_event_of_another_heat_does_not_take_the_race()
    {
        var rows = Match([Race("10C"), Race("10D")], "a (10CD-1-2).evn");

        Assert.All(rows, row => Assert.Equal(EventFileStatus.NotFound, row.EventFile.Status));
        Assert.Equal(2, rows.Count);
    }

    [Fact]
    public void The_same_files_give_an_equal_race_at_each_scan()
    {
        LifRace[] races = [Race("10C", 1, "12", "16"), Race("10D", 1, "44")];

        Assert.Equal(Match(races, "a (10CD-1-1).evn")[0].Race, Match(races, "a (10CD-1-1).evn")[0].Race);
    }

    [Fact]
    public void Lynx_evt_keeps_its_last_text_when_it_cannot_be_read()
    {
        using var folder = new TempFolder();
        var file = new LynxEvtFile(folder.Path);
        Assert.Null(file.Read());

        var path = Path.Combine(folder.Path, "Lynx.evt");
        File.WriteAllText(path, LynxEvt, System.Text.Encoding.Unicode);
        Assert.Equal(LynxEvt, file.Read());

        File.Delete(path);
        Assert.Equal(LynxEvt, file.Read());

        File.WriteAllText(path, "11A,,,x\r\n");
        Assert.Equal("11A,,,x\r\n", file.Read());
    }
}
