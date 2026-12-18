using System.Text;
using FinishImageExporter.Core.Lynx;

namespace FinishImageExporter.Tests.Lynx;

public class LifFileTests : IDisposable
{
    private const string Race20B =
        "20B,1,1,\"Delta, Mixed Genders 400m Heat (1 + 2)\",,,,,,,13:04:37.6632\r\n" +
        "1,1168,3,Baptista,Benjamin,Milton,44.978,,44.978,,,13:04:37.664,,,,44.978,44.978,\r\n" +
        "2,900,2,Mankar,Samar,Toronto,1:04.989,,0.011,,,13:04:37.664,,,,0.011,0.011,\r\n" +
        "DNF,1237,5,Kim,Jack (Taewoo),Kitchener-Waterloo,,,,,,13:04:37.664,,,,,,\r\n";

    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Reads_the_race_and_each_result()
    {
        var race = LifFile.Parse("20B-1-01.lif", Race20B);

        Assert.Equal(("20B-1-01.lif", "20B", "Delta, Mixed Genders 400m Heat (1 + 2)"), (race.FileName, race.RaceNumber, race.EventName));
        Assert.Equal(
            [
                new LifResult("1", "1168", 3, "Baptista", "Benjamin", "Milton", "44.978", "44.978"),
                new LifResult("2", "900", 2, "Mankar", "Samar", "Toronto", "1:04.989", "0.011"),
                new LifResult("DNF", "1237", 5, "Kim", "Jack (Taewoo)", "Kitchener-Waterloo", "", ""),
            ],
            race.Results);
    }

    [Fact]
    public void A_result_has_a_number_place_and_a_time_for_sorting()
    {
        var results = LifFile.Parse("20B-1-01.lif", Race20B).Results;

        Assert.Equal([1, 2, null], results.Select(result => result.PlaceNumber));
        Assert.Equal([TimeSpan.FromSeconds(44.978), new TimeSpan(0, 0, 1, 4, 989), null], results.Select(result => result.TimeValue));
    }

    [Fact]
    public void A_race_that_was_not_run_has_empty_places_and_times()
    {
        var race = LifFile.Parse("1C-1-01.lif", "1C,1,1,\"Alpha, Heat\",,,,,,,8:58:30.9644\r\n,1386,1,Greenman,Alyssa,Newmarket,,,,,,8:58:30.965,,,,,,\r\n");

        var result = Assert.Single(race.Results);
        Assert.Equal(("", (int?)null, ""), (result.Place, result.PlaceNumber, result.Time));
    }

    [Fact]
    public void Missing_or_bad_numbers_are_empty_and_short_lines_are_read()
    {
        var race = LifFile.Parse("x.lif", "5A\n3,abc,x\n\n");

        Assert.Equal("5A", race.RaceNumber);
        Assert.Equal("", race.EventName);
        // The ID is text: an SSC number can have letters.
        Assert.Equal([new LifResult("3", "abc", null, "", "", "", "", "")], race.Results);
    }

    [Fact]
    public void Two_double_quotes_in_a_quoted_field_are_one()
    {
        var race = LifFile.Parse("x.lif", "5A,1,1,\"Final \"\"A\"\", 500m\",,\"\"\n");

        Assert.Equal("Final \"A\", 500m", race.EventName);
    }

    [Theory]
    [InlineData("x:44.978")]
    [InlineData("1:")]
    [InlineData("")]
    public void Text_that_is_not_a_time_has_no_time_value(string time) => Assert.Null(LifFile.ParseTime(time));

    [Fact]
    public void A_time_can_have_hours()
    {
        Assert.Equal(new TimeSpan(0, 1, 2, 3, 456), LifFile.ParseTime("1:02:03.456"));
    }

    [Fact]
    public void An_empty_file_is_a_race_without_a_number_or_results()
    {
        var race = LifFile.Parse("x.lif", "");

        Assert.Equal(("", ""), (race.RaceNumber, race.EventName));
        Assert.Empty(race.Results);
    }

    [Theory]
    [InlineData("utf8")]
    [InlineData("utf8bom")]
    [InlineData("utf16")]
    [InlineData("latin1")]
    public void Reads_accents_in_each_encoding_finishlynx_writes(string encoding)
    {
        var text = "1A,1,1,Final,,,,,,,\r\n1,7,1,Côté,Éloïse,Québec,45.000,,,,,,\r\n";
        var bytes = encoding switch
        {
            "utf8" => new UTF8Encoding(false).GetBytes(text),
            "utf8bom" => [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text)],
            "utf16" => [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes(text)],
            _ => Encoding.Latin1.GetBytes(text),
        };
        File.WriteAllBytes(Path.Combine(_folder.Path, "01A-1-01.lif"), bytes);

        var race = Assert.Single(Scan());

        Assert.Equal(("Côté", "Éloïse", "Québec"), (race.Results[0].LastName, race.Results[0].FirstName, race.Results[0].Affiliation));
    }

    [Fact]
    public void Lists_the_lif_files_of_a_folder_in_race_number_order()
    {
        File.WriteAllText(Path.Combine(_folder.Path, "10A-1-01.lif"), "10A,1,1,Ten,,,,,,,\r\n");
        File.WriteAllText(Path.Combine(_folder.Path, "02B-1-01.lif"), "2B,1,1,Two B,,,,,,,\r\n");
        File.WriteAllText(Path.Combine(_folder.Path, "02A-1-01.lif"), "2A,1,1,Two A,,,,,,,\r\n");
        File.WriteAllText(Path.Combine(_folder.Path, "Lynx.evt"), "not a result");
        Directory.CreateDirectory(Path.Combine(_folder.Path, "backups"));
        File.WriteAllText(Path.Combine(_folder.Path, "backups", "01A-1-01.lif"), "1A,1,1,Old,,,,,,,\r\n");

        Assert.Equal(["2A", "2B", "10A"], Scan().Select(race => race.RaceNumber));
    }

    /// <summary>Reads the folder with no settle time.</summary>
    private IReadOnlyList<LifRace> Scan() => new LifFolderScanner(_folder.Path, TimeSpan.Zero, TimeSpan.FromMinutes(1)).Scan(DateTime.UtcNow.AddSeconds(1));

    [Fact]
    public void A_file_without_a_race_number_is_listed_last_by_its_file_name()
    {
        File.WriteAllText(Path.Combine(_folder.Path, "zz.lif"), "");
        File.WriteAllText(Path.Combine(_folder.Path, "aa.lif"), "");
        File.WriteAllText(Path.Combine(_folder.Path, "02A-1-01.lif"), "2A,1,1,Two A,,,,,,,\r\n");

        Assert.Equal(["02A-1-01.lif", "aa.lif", "zz.lif"], Scan().Select(race => race.FileName));
    }
}
