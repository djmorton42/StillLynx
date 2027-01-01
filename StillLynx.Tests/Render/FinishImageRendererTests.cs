using StillLynx.Core.Render;
using SkiaSharp;

namespace StillLynx.Tests.Render;

public class FinishImageRendererTests
{
    /// <summary>A dark grey image, like ice in shadow, so the yellow line stands out when read back.</summary>
    private static SKBitmap Image(int width = 2000, int height = 200)
    {
        var bitmap = new SKBitmap(width, height);
        bitmap.Erase(new SKColor(0x50, 0x50, 0x50));
        return bitmap;
    }

    private static bool IsYellow(SKColor c) => c.Red > 200 && c.Green > 180 && c.Blue < 110;

    [Fact]
    public void Each_line_is_at_its_column_of_the_source_image()
    {
        using var image = Image();
        FinishMark[] marks = [new(1000, "L4  2:47.652", false), new(1250, "L1  2:47.900", false)];

        var (jpeg, layout) = FinishImageRenderer.Render(image, marks, ["38D  M 1000 Semi", "Camera 1"], [], new RenderOptions(true, 100));

        using var result = SKBitmap.Decode(jpeg);
        Assert.Equal((layout.Width, layout.Height), (result.Width, result.Height));
        var y = layout.ImageTop + 150; // Below the labels.
        foreach (var mark in marks)
        {
            var x = layout.ImageLeft + mark.X - layout.CropLeft;
            Assert.True(IsYellow(result.GetPixel(x, y)), $"column {x}: {result.GetPixel(x, y)}");
            Assert.False(IsYellow(result.GetPixel(x - 6, y)));
            Assert.False(IsYellow(result.GetPixel(x + 6, y)));
        }
    }

    [Fact]
    public void The_line_has_the_chosen_colour_and_no_outline_when_the_outline_is_off()
    {
        using var image = Image();
        image.Erase(new SKColor(0xC0, 0xC0, 0xC0)); // Light, like ice: a dark outline would show.

        var (withJpeg, withLayout) = FinishImageRenderer.Render(image, [new(1000, "L4", false)], [], [], new RenderOptions(true, 100, "#FF0000", Outline: true));
        var (withoutJpeg, withoutLayout) = FinishImageRenderer.Render(image, [new(1000, "L4", false)], [], [], new RenderOptions(true, 100, "FF0000", Outline: false));

        using var with = SKBitmap.Decode(withJpeg);
        using var without = SKBitmap.Decode(withoutJpeg);
        var x = withLayout.ImageLeft + 1000 - withLayout.CropLeft;
        var y = withLayout.ImageTop + 150;
        var red = without.GetPixel(x, y);
        Assert.True(red.Red > 200 && red.Green < 80 && red.Blue < 80, red.ToString());
        Assert.True(with.GetPixel(x + 1, y).Red < 100, "outline");
        Assert.True(without.GetPixel(x + 1, y).Red > 150, "no outline");
    }

    [Fact]
    public void A_skater_of_another_race_of_a_merged_race_has_a_line_in_another_colour()
    {
        using var image = Image();
        FinishMark[] marks = [new(1000, "L4", false), new(1250, "10D  L1", false, MarkKind.Finish, Race: 1)];

        var (jpeg, layout) = FinishImageRenderer.Render(image, marks, ["10C + 10D", "Camera 1"], [], new RenderOptions(true, 100) { Races = ["10C", "10D"] });

        using var result = SKBitmap.Decode(jpeg);
        var y = layout.ImageTop + 150;
        Assert.True(IsYellow(result.GetPixel(layout.ColumnOf(1000)!.Value, y)));
        var other = result.GetPixel(layout.ColumnOf(1250)!.Value, y);
        Assert.True(other.Red > 200 && other.Green < 130 && other.Blue > 160, other.ToString());
    }

    [Fact]
    public void The_colour_of_another_race_is_not_one_the_operator_chose()
    {
        var (magenta, cyan) = (new SKColor(0xFF, 0x40, 0xE0), new SKColor(0x00, 0xE5, 0xFF));

        var colours = FinishImageRenderer.ColoursOfOtherRaces(magenta, cyan);

        Assert.Equal(3, colours.Distinct().Count());
        Assert.Equal(new SKColor(0xFF, 0x8A, 0x1F), colours[0]);
        Assert.Equal(new SKColor(0xFF, 0x4F, 0xD8), colours[^1]);
    }

    [Fact]
    public void A_split_line_has_the_split_colour_and_its_label_is_at_the_bottom_of_the_image()
    {
        using var image = Image();
        image.Erase(new SKColor(0xC0, 0xC0, 0xC0));
        FinishMark[] marks = [new(1000, "L4  2:47.652", false), new(1040, "L4  2:47.690", false, MarkKind.Split)];

        var (jpeg, layout) = FinishImageRenderer.Render(image, marks, [], [], new RenderOptions(true, 100, "#FF0000", Outline: false, SplitColour: "#0000FF"));

        using var result = SKBitmap.Decode(jpeg);
        var y = layout.ImageTop + image.Height / 2;
        var finish = result.GetPixel(layout.ImageLeft + 1000 - layout.CropLeft, y);
        var split = result.GetPixel(layout.ImageLeft + 1040 - layout.CropLeft, y);
        Assert.True(finish.Red > 200 && finish.Blue < 80, finish.ToString());
        Assert.True(split.Blue > 200 && split.Red < 80, split.ToString());
        Assert.True(layout.Labels[0].Top < layout.ImageTop + 20, "finish label at the top");
        Assert.True(layout.Labels[1].Bottom > layout.ImageTop + image.Height - 20, "split label at the bottom");
    }

    [Fact]
    public void The_crop_follows_the_finishes_and_a_split_outside_it_is_not_drawn()
    {
        using var image = Image();
        FinishMark[] marks = [new(1000, "finish", false), new(100, "split", false, MarkKind.Split)];

        var (_, layout) = FinishImageRenderer.Render(image, marks, [], [], new RenderOptions(true, 100));

        Assert.Equal(900, layout.CropLeft);
        Assert.Single(layout.Labels);
    }

    [Theory]
    [InlineData("#FFE000", true)]
    [InlineData("ffe000", true)]
    [InlineData(" #00E5FF ", true)]
    [InlineData("#FFE00", false)]
    [InlineData("yellow", false)]
    [InlineData("", false)]
    public void A_colour_is_six_hex_digits(string text, bool valid) => Assert.Equal(valid, RenderOptions.ParseColour(text) is not null);

    /// <summary>The lengths of the yellow runs down the column of a mark at 1000, below the labels.</summary>
    private static List<int> YellowRuns(RenderOptions options, bool approximate, MarkKind kind = MarkKind.Finish)
    {
        using var image = Image();
        var (jpeg, layout) = FinishImageRenderer.Render(image, [new(1000, "L4", approximate, kind)], [], [], options);
        using var result = SKBitmap.Decode(jpeg);
        var x = layout.ImageLeft + 1000 - layout.CropLeft;
        var runs = new List<int>();
        var run = 0;
        foreach (var y in Enumerable.Range(layout.ImageTop + 60, 100))
        {
            if (IsYellow(result.GetPixel(x, y)))
            {
                run++;
            }
            else if (run > 0)
            {
                runs.Add(run);
                run = 0;
            }
        }

        runs.Add(run);
        return runs;
    }

    [Fact]
    public void A_line_is_solid_by_default() =>
        Assert.Equal([100], YellowRuns(new RenderOptions(true, 100), approximate: false));

    [Fact]
    public void A_finish_line_is_dashed_when_asked()
    {
        var runs = YellowRuns(new RenderOptions(true, 100) { FinishDashed = true }, approximate: false);

        Assert.True(runs.Count > 3, string.Join(",", runs));
        Assert.Contains(runs.Max(), new[] { 9, 10, 11 });
    }

    [Fact]
    public void A_split_line_is_dashed_only_by_its_own_setting()
    {
        var options = new RenderOptions(true, 100, SplitColour: "#FFE000");

        Assert.Equal([100], YellowRuns(options with { FinishDashed = true }, approximate: false, MarkKind.Split));
        Assert.True(YellowRuns(options with { SplitDashed = true }, approximate: false, MarkKind.Split).Count > 3);
    }

    [Fact]
    public void An_approximate_line_is_dotted_whatever_the_style()
    {
        foreach (var dashed in new[] { false, true })
        {
            var runs = YellowRuns(new RenderOptions(true, 100) { FinishDashed = dashed }, approximate: true);

            Assert.True(runs.Count > 8, string.Join(",", runs));
            Assert.True(runs.Max() <= 5, string.Join(",", runs));
        }
    }

    [Fact]
    public void The_split_outline_has_its_own_setting()
    {
        using var image = Image();
        image.Erase(new SKColor(0xC0, 0xC0, 0xC0));
        FinishMark[] marks = [new(1000, "L4", false), new(1040, "L4", false, MarkKind.Split)];

        var (jpeg, layout) = FinishImageRenderer.Render(image, marks, [], [], new RenderOptions(true, 100, Outline: true) { SplitOutline = false });

        using var result = SKBitmap.Decode(jpeg);
        var y = layout.ImageTop + image.Height / 2;
        Assert.True(result.GetPixel(layout.ImageLeft + 1000 - layout.CropLeft + 1, y).Red < 100, "finish outline");
        Assert.True(result.GetPixel(layout.ImageLeft + 1040 - layout.CropLeft + 1, y).Red > 150, "no split outline");
    }

    [Fact]
    public void Long_gaps_between_finishes_are_cut_when_asked()
    {
        var options = new RenderOptions(true, 300) { CutGaps = true, GapMargin = 100 };

        // 1000 and 1150 are close; 1150 and 1700 are 550 apart, more than 2 × 100 + the cut.
        Assert.Equal([(700, 1250), (1600, 1999)], FinishImageRenderer.KeptRanges(2000, [1700, 1000, 1150], options));
        Assert.Equal([(700, 1999)], FinishImageRenderer.KeptRanges(2000, [1700, 1000, 1150], options with { CutGaps = false }));
        Assert.Equal([(0, 1999)], FinishImageRenderer.KeptRanges(2000, [1700, 1000], options with { CropToFinish = false }));
    }

    [Fact]
    public void A_cut_image_keeps_both_finishes_and_drops_a_split_in_the_cut()
    {
        using var image = Image();
        FinishMark[] marks = [new(400, "L1", false), new(1600, "L2", false), new(1000, "L3", false, MarkKind.Split)];

        var (jpeg, layout) = FinishImageRenderer.Render(image, marks, [], [], new RenderOptions(true, 50) { CutGaps = true, GapMargin = 50 });

        Assert.Equal(2, layout.Pieces.Count);
        Assert.Equal(101 + FinishImageRenderer.CutWidth + 101, layout.CropWidth);
        Assert.Null(layout.ColumnOf(1000));
        using var result = SKBitmap.Decode(jpeg);
        var y = layout.ImageTop + 150;
        Assert.True(IsYellow(result.GetPixel(layout.ColumnOf(400)!.Value, y)), "first finish");
        Assert.True(IsYellow(result.GetPixel(layout.ColumnOf(1600)!.Value, y)), "second finish");
        Assert.Equal(2, layout.Labels.Count);
    }

    [Theory]
    [InlineData(new[] { 1000, 1250 }, 300, 700, 1550)]
    [InlineData(new[] { 100 }, 300, 0, 400)]
    [InlineData(new[] { 1900 }, 300, 1600, 1999)]
    [InlineData(new int[0], 300, 0, 1999)]
    public void The_crop_is_the_marks_and_the_margin_within_the_image(int[] columns, int margin, int left, int right) =>
        Assert.Equal((left, right), FinishImageRenderer.CropRange(2000, columns, new RenderOptions(true, margin)));

    [Fact]
    public void The_full_image_setting_keeps_every_column() =>
        Assert.Equal((0, 1999), FinishImageRenderer.CropRange(2000, [1000], new RenderOptions(false, 300)));

    [Fact]
    public void The_result_has_the_cropped_width_and_room_for_the_header_and_the_footer()
    {
        using var image = Image(2000, 200);

        var (_, withNotes) = FinishImageRenderer.Render(image, [new(1000, "L4", false)], ["Race", "Camera"], ["DNF  L5"], new RenderOptions(true, 300));
        var (_, without) = FinishImageRenderer.Render(image, [new(1000, "L4", false)], ["Race", "Camera"], [], new RenderOptions(true, 300));

        Assert.Equal(601, withNotes.CropWidth);
        Assert.Equal(601, withNotes.Width);
        Assert.True(withNotes.ImageTop > 0);
        Assert.True(withNotes.Height > without.Height);
        Assert.Equal(without.ImageTop + 200, without.Height);
    }

    [Fact]
    public void Labels_that_would_overlap_go_on_another_row()
    {
        var boxes = FinishImageRenderer.PlaceLabels([(100, 90), (104, 90), (108, 90), (400, 90)], left: 0, right: 1000, top: 10, rowHeight: 20);

        Assert.Equal([10, 33, 10, 10], boxes.Select(box => box.Top));
        for (var i = 0; i < boxes.Count; i++)
        {
            for (var j = i + 1; j < boxes.Count; j++)
            {
                Assert.False(SKRectI.Intersect(boxes[i], boxes[j]) is { IsEmpty: false }, $"{i} and {j} overlap");
            }
        }
    }

    [Fact]
    public void Labels_of_close_lines_go_outside_the_group_and_cover_none_of_its_lines()
    {
        int[] lines = [500, 505, 509, 512];

        var boxes = FinishImageRenderer.PlaceLabels([.. lines.Select(x => (x, 90))], left: 0, right: 1000, top: 0, rowHeight: 20);

        // The left half left of the group, the right half right of it.
        Assert.True(boxes[0].Right < 500 && boxes[1].Right < 500, "left half");
        Assert.True(boxes[2].Left > 512 && boxes[3].Left > 512, "right half");
        Assert.All(boxes, box => Assert.DoesNotContain(lines, x => x >= box.Left && x <= box.Right));
    }

    [Fact]
    public void Close_finishes_get_labels_outside_them_and_a_leader_where_a_label_is_not_beside_its_line()
    {
        using var image = Image();
        image.Erase(new SKColor(0xC0, 0xC0, 0xC0));
        FinishMark[] marks = [new(1000, "L4  2:47.652", false), new(1004, "L1  2:47.656", false), new(1008, "L2  2:47.660", false)];

        var (jpeg, layout) = FinishImageRenderer.Render(image, marks, [], [], new RenderOptions(true, 200));

        using var result = SKBitmap.Decode(jpeg);
        var (a, b, c) = (layout.ColumnOf(1000)!.Value, layout.ColumnOf(1004)!.Value, layout.ColumnOf(1008)!.Value);
        Assert.True(layout.Labels[0].Right < a && layout.Labels[1].Right < a, "first two labels left of the lines");
        Assert.True(layout.Labels[2].Left > c, "last label right of the lines");
        // The second label is not beside its line: a leader runs from it across the first line to its own, with a dot there.
        var middle = layout.Labels[1].MidY;
        Assert.True(IsYellow(result.GetPixel(a - 1, middle)), "leader");
        Assert.True(IsYellow(result.GetPixel(b + 2, middle)), "dot on its line");
        Assert.False(IsYellow(result.GetPixel(b + 2, layout.Labels[0].MidY)), "no dot for the first label, beside its line");
    }

    [Fact]
    public void A_mark_with_an_empty_label_has_its_line_but_no_label_box()
    {
        using var image = Image();
        image.Erase(new SKColor(0xC0, 0xC0, 0xC0));
        FinishMark[] marks = [new(1000, "L4", false), new(1040, "", false, MarkKind.Split)];

        var (jpeg, layout) = FinishImageRenderer.Render(image, marks, [], [], new RenderOptions(true, 100, SplitColour: "#00FF00"));

        Assert.True(layout.Labels[1].IsEmpty);
        using var result = SKBitmap.Decode(jpeg);
        var x = layout.ColumnOf(1040)!.Value;
        var bottom = layout.ImageTop + image.Height - 12;
        // The split line runs to the bottom; right of it is the plain image, not a box.
        Assert.True(result.GetPixel(x, bottom).Green > 200, "split line");
        Assert.All(Enumerable.Range(x + 3, 20), column => Assert.True(Math.Abs(result.GetPixel(column, bottom).Green - 0xC0) < 30, $"column {column}"));
    }

    [Fact]
    public void A_label_near_the_right_edge_goes_left_of_its_line()
    {
        var box = Assert.Single(FinishImageRenderer.PlaceLabels([(990, 90)], left: 0, right: 1000, top: 0, rowHeight: 20));

        Assert.True(box.Right <= 990);
    }
}
