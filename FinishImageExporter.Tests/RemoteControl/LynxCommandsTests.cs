using FinishImageExporter.Core.RemoteControl;

namespace FinishImageExporter.Tests.RemoteControl;

public class LynxCommandsTests
{
    [Fact]
    public void A_value_with_spaces_is_not_quoted()
    {
        var command = LynxCommands.Format("EventOpen", ("File", @"C:\Users\Timing Laptop\tmp\38D-20261217-101500\38D.evn"));

        Assert.Equal(@"Command=EventOpen;File=C:\Users\Timing Laptop\tmp\38D-20261217-101500\38D.evn;", command);
    }

    [Fact]
    public void Only_a_value_with_a_semicolon_is_in_double_quotes() =>
        Assert.Equal("Command=EventOpen;File=\"C:\\a;b\\38D.evn\";", LynxCommands.Format("EventOpen", ("File", @"C:\a;b\38D.evn")));

    [Fact]
    public void A_plain_value_is_not_quoted() =>
        Assert.Equal("Command=ImageExport;Window=2;Area=0a,0a,-1a,-1a;File=C:\\t\\cam2.jpg;",
            LynxCommands.Format("ImageExport", ("Window", "2"), ("Area", "0a,0a,-1a,-1a"), ("File", @"C:\t\cam2.jpg")));

    [Theory]
    [InlineData(44.978, "0:44.9780")]
    [InlineData(167.652, "2:47.6520")]
    [InlineData(181.78864, "3:01.7886")]
    [InlineData(3725.5, "1:02:05.5000")]
    public void Times_are_written_as_minutes_seconds_and_four_decimals(double seconds, string expected) =>
        Assert.Equal(expected, LynxCommands.FormatTime(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Reads_all_the_values_of_image_get_info()
    {
        var info = ImageInfo.From(LynxReply.Parse(
            "Reply=Ok;Orientation=Right;Zoom=200%;ImageSize=5867,1279;Origin=2553,330;WindowSize=728,447;Hash=3060,694;Time=3:01.7886;Rate=1000;FirstTime=2:46.8726;LastTime=3:16.5986;"));

        Assert.Equal("Right", info.Orientation);
        Assert.Equal(200, info.ZoomPercent);
        Assert.Equal((5867, 1279), (info.Width, info.Height));
        Assert.Equal(3060, info.HashX);
        Assert.Equal(TimeSpan.FromSeconds(181.7886), info.Time);
        Assert.Equal(1000, info.Rate);
        Assert.Equal(TimeSpan.FromSeconds(166.8726), info.FirstTime);
        Assert.Equal(TimeSpan.FromSeconds(196.5986), info.LastTime);
    }

    [Fact]
    public void A_reply_without_values_has_none()
    {
        var info = ImageInfo.From(LynxReply.Parse("Reply=Ok;"));

        Assert.Equal(new ImageInfo(), info);
    }

    [Fact]
    public void A_quoted_reply_value_can_hold_semicolons()
    {
        var reply = LynxReply.Parse("Reply=Ok;File=\"a;b=c\";X=1;");

        Assert.Equal(("a;b=c", "1"), (reply["File"], reply["X"]));
    }

    [Fact]
    public void Options_ask_for_the_sum_of_their_bits_or_all_with_an_empty_value()
    {
        Assert.Equal(96, (int)(ImageInfoOptions.Hash | ImageInfoOptions.Time));
        Assert.Equal(0, (int)ImageInfoOptions.All);
    }
}
