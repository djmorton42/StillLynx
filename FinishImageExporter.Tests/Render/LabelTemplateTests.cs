using FinishImageExporter.Core.Lynx;
using FinishImageExporter.Core.Render;

namespace FinishImageExporter.Tests.Render;

public sealed class LabelTemplateTests
{
    private static readonly LifResult Result = new("1", "203651", 4, "WANG", "Jianing", "ON", "1:45.121", "0.258")
    {
        Splits = LifSplit.ParseList("1:34.809 (10.195),1:45.119 (10.310)"),
    };

    [Theory]
    [InlineData("{skater}  {time}", "L4  1:45.121")]
    [InlineData("{place}. {LAST}, {First} ({affiliation})", "1. WANG, Jianing (ON)")]
    [InlineData("#{id} lane {lane} +{delta}", "#203651 lane 4 +0.258")]
    [InlineData("{skater}  {split}  {lap}", "L4  1:45.119  10.310")]
    [InlineData("{lane} {nothing}", "4 {nothing}")]
    public void Fields_are_replaced_and_other_text_stays(string template, string label) =>
        Assert.Equal(label, LabelTemplate.Format(template, Result, Result.LastSplit));

    [Fact]
    public void An_empty_field_leaves_no_run_of_spaces()
    {
        var noDelta = Result with { Delta = "" };

        Assert.Equal("L4  1:45.121", LabelTemplate.Format("{skater}  {delta}  {time}  {split}", noDelta));
    }

    [Fact]
    public void Without_a_lane_the_skater_is_the_id()
    {
        Assert.Equal("#28", LabelTemplate.Format("{skater}", Result with { Lane = null, Id = "28" }));
    }

    [Fact]
    public void Splits_are_read_from_the_lif_and_the_last_one_with_a_time_counts()
    {
        var race = LifFile.Parse("27A-1-01.lif",
            "27A,1,1,F 1000\r\n1,203651,4,WANG,Jianing,ON,1:45.121,,1:45.121,,\"15.933 (15.933),28.563 (12.630),1:45.119 (10.310)\",,,,\r\n2,1,1,A,B,C,1:46.000,,,,,,\r\n");

        Assert.Equal(3, race.Results[0].Splits.Count);
        Assert.Equal(new LifSplit("1:45.119", "10.310"), race.Results[0].LastSplit);
        Assert.Equal(new LifSplit("15.933", "15.933"), race.Results[0].Splits[0]);
        Assert.Null(race.Results[1].LastSplit);
    }
}
