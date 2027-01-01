using StillLynx.Core.Lynx;

namespace StillLynx.Tests.Lynx;

public class MergedRaceTests
{
    /// <summary>As GcpvLynx writes it: the lone skater of 10D (44) is after the skaters of 10C, in the next lane.</summary>
    private const string LynxEvt =
        ";Meet\r\n" +
        "10B,,,Group 3 Women 1500m Final,,,,,,,,,13.5\r\n,7,1\r\n,44,2\r\n\r\n" +
        "10CD,,,\"Group 3, Women 1500m Final\",,,,,,,,,13.5\r\n,12,1\r\n,16,2\r\n,30,3\r\n,44,4\r\n\r\n" +
        "11A,,,Group 1 Men 500m,,,,,,,,,4.5\r\n,99,1\r\n";

    [Theory]
    [InlineData("10CD", "10C 10D")]
    [InlineData("05ab", "5A 5B")]
    [InlineData("15ABC", "15A 15B 15C")]
    [InlineData("10AC", "10A 10C")]
    [InlineData("10C", "")]
    [InlineData("12SF", "")]
    [InlineData("12AA", "")]
    [InlineData("AB", "")]
    [InlineData("", "")]
    public void The_parts_of_a_race_number(string number, string parts) =>
        Assert.Equal(parts, string.Join(" ", MergedRace.PartsOf(number)));

    [Fact]
    public void In_Lynx_evt_the_last_skater_of_a_merged_race_is_the_one_of_the_second_race()
    {
        var races = MergedRace.RacesInLynxEvt(LynxEvt, "10CD", 1, 1);

        Assert.Equal([("12", "10C"), ("16", "10C"), ("30", "10C"), ("44", "10D")], races.Select(pair => (pair.Key, pair.Value)).Order());
    }

    [Fact]
    public void Three_merged_races_have_one_skater_each_after_the_first()
    {
        var races = MergedRace.RacesInLynxEvt("15ABC,,,x\r\n,1,1\r\n,2,2\r\n,3,3\r\n", "15ABC", 1, 1);

        Assert.Equal([("1", "15A"), ("2", "15B"), ("3", "15C")], races.Select(pair => (pair.Key, pair.Value)).Order());
    }

    [Theory]
    [InlineData("10CE", 1)]
    [InlineData("10CD", 2)]
    [InlineData("10B", 1)]
    public void A_race_or_heat_that_is_not_in_Lynx_evt_or_not_merged_gives_nothing(string number, int heat) =>
        Assert.Empty(MergedRace.RacesInLynxEvt(LynxEvt, number, 1, heat));
}
