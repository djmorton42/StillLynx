using FinishImageExporter.Core.Lynx;

namespace FinishImageExporter.Tests.Lynx;

public class EventFilesTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private static LifRace Race(string number, int round = 1, int heat = 1) => new("x.lif", number, "", []) { Round = round, Heat = heat };

    [Fact]
    public void Finds_the_event_by_race_round_and_heat_with_spaces_and_parentheses_in_the_title()
    {
        string[] files = ["/e/M 1000 Semi 38D (38D-1-1).evn", "/e/M 1000 Semi 38C (38C-1-1).evn"];

        var match = EventFiles.Find(files, Race("38D"));

        Assert.Equal(new EventFileMatch(EventFileStatus.Found, "/e/M 1000 Semi 38D (38D-1-1).evn"), match);
    }

    [Theory]
    [InlineData("F 1000 (05a-01-01).evn")]
    [InlineData("F 1000 (5A-1-1).EVN")]
    [InlineData("Another title (5A-1-1).evn")]
    public void Race_numbers_compare_by_the_race_number_rules_and_round_and_heat_as_numbers(string file) =>
        Assert.Equal(EventFileStatus.Found, EventFiles.Find([file], Race("5A")).Status);

    [Theory]
    [InlineData("F 1000 (5A-1-2).evn")]
    [InlineData("F 1000 (5A-2-1).evn")]
    [InlineData("F 1000 (5B-1-1).evn")]
    [InlineData("F 1000 (15A-1-1).evn")]
    [InlineData("F 1000 5A-1-1.evn")]
    [InlineData("1000template.evn")]
    public void Another_race_round_or_heat_is_not_the_event(string file) =>
        Assert.Equal(new EventFileMatch(EventFileStatus.NotFound, null), EventFiles.Find([file], Race("5A")));

    [Fact]
    public void A_heat_other_than_1_is_matched()
    {
        var match = EventFiles.Find(["a (7C-1-1).evn", "a (7C-1-3).evn"], Race("7C", heat: 3));

        Assert.Equal("a (7C-1-3).evn", match.Path);
    }

    [Fact]
    public void Two_events_for_the_same_race_are_not_guessed()
    {
        var match = EventFiles.Find(["Old title (38D-1-1).evn", "New title (38D-1-1).evn"], Race("38D"));

        Assert.Equal(new EventFileMatch(EventFileStatus.Several, null), match);
    }

    [Fact]
    public void A_race_without_a_number_has_no_event() =>
        Assert.Equal(EventFileStatus.NotFound, EventFiles.Find(["a (1-1-1).evn"], Race("")).Status);

    [Fact]
    public void The_images_of_an_event_are_its_iNN_files_with_the_same_base_name()
    {
        foreach (var name in new[] { "M 1000 (38D-1-1).evn", "M 1000 (38D-1-1).i02", "M 1000 (38D-1-1).i01", "M 1000 (38D-1-1).lif", "M 1000 (38D-1-1).ixx", "Other (38C-1-1).i01" })
        {
            File.WriteAllText(Path.Combine(_folder.Path, name), "");
        }

        var images = EventFiles.ImageFiles(Path.Combine(_folder.Path, "M 1000 (38D-1-1).evn"));

        Assert.Equal(["M 1000 (38D-1-1).i01", "M 1000 (38D-1-1).i02"], images.Select(Path.GetFileName));
    }

    [Fact]
    public void Lists_the_evn_files_of_a_folder()
    {
        File.WriteAllText(Path.Combine(_folder.Path, "a (1A-1-1).evn"), "");
        File.WriteAllText(Path.Combine(_folder.Path, "a (1A-1-1).i01"), "");
        Directory.CreateDirectory(Path.Combine(_folder.Path, "sub"));
        File.WriteAllText(Path.Combine(_folder.Path, "sub", "b (1B-1-1).evn"), "");

        Assert.Equal(["a (1A-1-1).evn"], EventFiles.List(_folder.Path).Select(Path.GetFileName));
    }
}
