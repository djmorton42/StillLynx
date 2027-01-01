using SkiaSharp;

namespace StillLynx.Core.Render;

/// <summary>A line on the finish image.</summary>
/// <param name="X">The pixel column in the exported image: the column of the hash line at the skater's time.</param>
/// <param name="Label">The text at the top of the line, for example <c>L4  2:47.652</c>.</param>
/// <param name="Approximate">True if the time is in a capture gap: the line is dotted.</param>
/// <param name="Race">The position of the skater's race in <see cref="RenderOptions.Races"/>. A finish line of a race after the first has its own colour.</param>
public sealed record FinishMark(int X, string Label, bool Approximate, MarkKind Kind = MarkKind.Finish, int Race = 0);

/// <summary>What a line marks. Finish labels go along the top of the image, split labels along the bottom.</summary>
public enum MarkKind
{
    Finish,
    Split,
}

/// <summary>How much of the image to keep, and how the lines look.</summary>
/// <param name="CropToFinish">True: from the first mark − margin to the last mark + margin. False: the full image.</param>
/// <param name="Margin">Pixels kept on each side of the marks.</param>
/// <param name="LineColour">The colour of the 1 px line at each finish, as <c>#RRGGBB</c>. Not a colour: the default yellow.</param>
/// <param name="SplitColour">The colour of the line at each split. Not a colour: the default cyan.</param>
/// <param name="Outline">True: a 1 px dark outline on each side of the finish lines, so they show on ice and on dark suits. False: the line alone, and the frames beside it stay visible.</param>
public sealed record RenderOptions(bool CropToFinish = true, int Margin = 300, string LineColour = RenderOptions.DefaultLineColour, bool Outline = true,
    string SplitColour = RenderOptions.DefaultSplitColour)
{
    /// <summary>True: the dark outline on the split lines too. Like <see cref="Outline"/> for the finish lines.</summary>
    public bool SplitOutline { get; init; } = true;

    /// <summary>True: the finish lines are dashed. False: solid.</summary>
    public bool FinishDashed { get; init; }

    /// <summary>True: the split lines are dashed. False: solid.</summary>
    public bool SplitDashed { get; init; }

    /// <summary>
    /// True, with <see cref="CropToFinish"/>: a stretch between two finish lines more than 2 × <see cref="GapMargin"/> apart is cut out.
    /// Reason: lapped skaters' passes between the finishes.
    /// </summary>
    public bool CutGaps { get; init; }

    /// <summary>Pixels kept on each side of a cut, next to the finish lines around it.</summary>
    public int GapMargin { get; init; } = 150;

    /// <summary>The legend of the finish lines at the right of the header, or null for none.</summary>
    public string? FinishLegend { get; init; }

    /// <summary>The legend of the split lines at the right of the header, or null for none. Shown only when the image has a split line.</summary>
    public string? SplitLegend { get; init; }

    /// <summary>The races of a merged race, for example <c>10C</c> and <c>10D</c>. Each has its own entry in the legend. Empty for other races.</summary>
    public IReadOnlyList<string> Races { get; init; } = [];

    public const string DefaultLineColour = "#FFE000";
    public const string DefaultSplitColour = "#00E5FF";

    /// <summary>A colour as <c>#RRGGBB</c> (the <c>#</c> can be left out), or null if the text is not one.</summary>
    public static SKColor? ParseColour(string text)
    {
        var hex = text.Trim().TrimStart('#');
        return hex.Length == 6 && uint.TryParse(hex, System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture, out var rgb)
            ? new SKColor((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)
            : null;
    }
}

/// <summary>Where the renderer put things, in the pixels of the result. For tests.</summary>
/// <param name="CropLeft">The first column of the source image that is in the result.</param>
/// <param name="CropWidth">How many columns of the result the image takes, cuts included.</param>
/// <param name="ImageLeft">The column of the result where the source image starts.</param>
/// <param name="ImageTop">The row of the result where the source image starts (under the header).</param>
/// <param name="Labels">The box of each label, in mark order.</param>
/// <param name="Pieces">The stretches of the source image that are kept, left to right, with the column of the result where each starts.</param>
public sealed record RenderLayout(int CropLeft, int CropWidth, int ImageLeft, int ImageTop, int Width, int Height, IReadOnlyList<SKRectI> Labels,
    IReadOnlyList<ImagePiece> Pieces)
{
    /// <summary>The column of the result that shows column <paramref name="x"/> of the source image, or null if it was cut out.</summary>
    public int? ColumnOf(int x) => Pieces.FirstOrDefault(piece => x >= piece.SourceLeft && x <= piece.SourceRight) is { } piece ? piece.Left + x - piece.SourceLeft : null;
}

/// <summary>A stretch of the source image in the result: source columns <paramref name="SourceLeft"/> to <paramref name="SourceRight"/>, from result column <paramref name="Left"/>.</summary>
public sealed record ImagePiece(int SourceLeft, int SourceRight, int Left);

/// <summary>
/// Draws the finish lines on an exported FinishLynx image, with SkiaSharp:
/// a header above the image, a yellow line at each mark with its label at the top, and a footer below.
/// </summary>
public static class FinishImageRenderer
{
    public const int JpegQuality = 92;

    private const float HeaderFontSize = 18;
    private const float LabelFontSize = 15;
    private const float FooterFontSize = 15;
    private const int Padding = 10;
    private const int LabelPadding = 4;
    private const int LabelGap = 6;
    private const int LabelRowGap = 3;
    private const int MaxLabelRows = 8;
    private const int LegendSampleWidth = 12;
    private const int LegendGap = 16;

    /// <summary>The finish lines of the other races of a merged race: magenta, orange, green. Not the default finish colour or split colour.</summary>
    private static readonly SKColor[] OtherRaceColours = [new(0xFF, 0x4F, 0xD8), new(0xFF, 0x8A, 0x1F), new(0x4D, 0xF0, 0x5A)];

    private static readonly SKColor OutlineColour = new(0x10, 0x10, 0x10);
    private static readonly SKColor LabelBoxColour = new(0x10, 0x18, 0x24, 0xD0);
    private static readonly SKColor BandColour = new(0x13, 0x20, 0x2E);
    private static readonly SKColor BandTextColour = SKColors.White;
    private static readonly SKColor FooterTextColour = new(0xFF, 0xE0, 0x80);

    /// <summary>Draws the overlays and encodes the result as a JPEG.</summary>
    /// <param name="image">The image that FinishLynx exported.</param>
    /// <param name="header">The lines above the image: race and event, camera and export time.</param>
    /// <param name="footer">The notes below the image. No footer if empty.</param>
    public static (byte[] Jpeg, RenderLayout Layout) Render(SKBitmap image, IReadOnlyList<FinishMark> marks, IReadOnlyList<string> header, IReadOnlyList<string> footer, RenderOptions options)
    {
        using var typeface = Typeface(SKFontStyle.Normal);
        using var boldTypeface = Typeface(SKFontStyle.Bold);
        using var headerFont = new SKFont(boldTypeface, HeaderFontSize);
        using var labelFont = new SKFont(boldTypeface, LabelFontSize);
        using var footerFont = new SKFont(typeface, FooterFontSize);

        // The crop is around the finishes only. Reason: a split far from the finish must not widen the image.
        var finishes = marks.Where(mark => mark.Kind == MarkKind.Finish).Select(mark => mark.X).ToList();
        var ranges = KeptRanges(image.Width, finishes.Count > 0 ? finishes : marks.Select(mark => mark.X), options);
        var cropLeft = ranges[0].Left;
        var cropWidth = ranges.Sum(range => range.Right - range.Left + 1) + (ranges.Count - 1) * CutWidth;

        var finishColour = RenderOptions.ParseColour(options.LineColour) ?? RenderOptions.ParseColour(RenderOptions.DefaultLineColour)!.Value;
        var splitColour = RenderOptions.ParseColour(options.SplitColour) ?? RenderOptions.ParseColour(RenderOptions.DefaultSplitColour)!.Value;
        var otherColours = ColoursOfOtherRaces(finishColour, splitColour);
        SKColor RaceColour(int race) => race == 0 ? finishColour : otherColours[(race - 1) % otherColours.Count];
        SKColor ColourOf(FinishMark mark) => mark.Kind == MarkKind.Split ? splitColour : RaceColour(mark.Race);

        // A legend at the right of the header: a sample of each kind of line on the image, with its name.
        List<(string Text, SKColor Colour)> legend = [];
        if (header.Count > 0 && options.Races.Count > 1)
        {
            // A merged race: an entry for each race with a finish line, also when the legend has no text. Reason: it says which colour is which race.
            legend.AddRange(Enumerable.Range(0, options.Races.Count)
                .Where(race => marks.Any(mark => mark.Kind == MarkKind.Finish && mark.Race == race))
                .Select(race => ($"{options.FinishLegend} {options.Races[race]}".Trim(), RaceColour(race))));
        }
        else if (header.Count > 0 && options.FinishLegend is { Length: > 0 } finishLegend && marks.Any(mark => mark.Kind == MarkKind.Finish))
        {
            legend.Add((finishLegend, finishColour));
        }

        if (header.Count > 0 && options.SplitLegend is { Length: > 0 } splitLegend && marks.Any(mark => mark.Kind == MarkKind.Split))
        {
            legend.Add((splitLegend, splitColour));
        }

        var legendWidth = legend.Sum(entry => LegendSampleWidth + (int)Math.Ceiling(labelFont.MeasureText(entry.Text)) + LegendGap);
        var headerWidth = header.Count == 0 ? 0 : (int)Math.Ceiling(header.Max(line => headerFont.MeasureText(line))) + 2 * Padding + (legendWidth > 0 ? legendWidth + 2 * LegendGap : 0);
        var width = Math.Max(cropWidth, headerWidth);
        var imageLeft = (width - cropWidth) / 2;

        var headerLineHeight = (int)Math.Ceiling(HeaderFontSize * 1.35);
        var headerHeight = header.Count == 0 ? 0 : header.Count * headerLineHeight + 2 * Padding;
        var footerLines = Wrap(footer, footerFont, width - 2 * Padding);
        var footerLineHeight = (int)Math.Ceiling(FooterFontSize * 1.4);
        var footerHeight = footerLines.Count == 0 ? 0 : footerLines.Count * footerLineHeight + 2 * Padding;
        var height = headerHeight + image.Height + footerHeight;

        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        var canvas = surface.Canvas;
        canvas.Clear(BandColour);

        using var textPaint = new SKPaint { Color = BandTextColour, IsAntialias = true };
        for (var i = 0; i < header.Count; i++)
        {
            canvas.DrawText(header[i], Padding, Padding + i * headerLineHeight + HeaderFontSize, SKTextAlign.Left, headerFont, textPaint);
        }

        var legendX = width - Padding - legendWidth + LegendGap;
        foreach (var (text, colour) in legend)
        {
            var sampleTop = Padding + 2;
            using var sample = new SKPaint { Color = colour, IsAntialias = false };
            canvas.DrawRect(new SKRect(legendX, sampleTop, legendX + 4, sampleTop + HeaderFontSize), sample);
            canvas.DrawText(text, legendX + LegendSampleWidth, Padding + HeaderFontSize - 1, SKTextAlign.Left, labelFont, textPaint);
            legendX += LegendSampleWidth + (int)Math.Ceiling(labelFont.MeasureText(text)) + LegendGap;
        }

        var pieces = new List<ImagePiece>();
        var pieceLeft = imageLeft;
        foreach (var (left, right) in ranges)
        {
            if (pieces.Count > 0)
            {
                DrawCut(canvas, pieceLeft, headerHeight, headerHeight + image.Height);
                pieceLeft += CutWidth;
            }

            canvas.DrawBitmap(image, new SKRect(left, 0, right + 1, image.Height), new SKRect(pieceLeft, headerHeight, pieceLeft + right - left + 1, headerHeight + image.Height));
            pieces.Add(new ImagePiece(left, right, pieceLeft));
            pieceLeft += right - left + 1;
        }

        int? ColumnOf(int x) => pieces.FirstOrDefault(piece => x >= piece.SourceLeft && x <= piece.SourceRight) is { } piece ? piece.Left + x - piece.SourceLeft : null;

        // Marks outside the kept stretches (a split far from the finish, or in a cut) are not drawn.
        var shown = marks.Where(mark => ColumnOf(mark.X) is not null).ToList();
        var columns = shown.Select(mark => ColumnOf(mark.X)!.Value).ToList();

        // Splits first, so a finish line on the same column is on top.
        foreach (var i in Enumerable.Range(0, shown.Count).OrderBy(i => shown[i].Kind == MarkKind.Finish))
        {
            var mark = shown[i];
            var split = mark.Kind == MarkKind.Split;
            var style = mark.Approximate ? LineStyle.Dotted : (split ? options.SplitDashed : options.FinishDashed) ? LineStyle.Dashed : LineStyle.Solid;
            DrawLine(canvas, columns[i], headerHeight, headerHeight + image.Height, style, ColourOf(mark), split ? options.SplitOutline : options.Outline);
        }

        var rowHeight = (int)Math.Ceiling(LabelFontSize * 1.3) + 2;
        var boxes = new SKRectI[shown.Count];
        foreach (var kind in new[] { MarkKind.Finish, MarkKind.Split })
        {
            // A mark with an empty label (an empty label template) gets no box. Reason: an empty box shows as a small coloured oval.
            var indexes = Enumerable.Range(0, shown.Count).Where(i => shown[i].Kind == kind && HasLabel(shown[i])).ToList();
            var placed = PlaceLabels(
                [.. indexes.Select(i => (columns[i], (int)Math.Ceiling(labelFont.MeasureText(shown[i].Label)) + 2 * LabelPadding))],
                imageLeft, imageLeft + cropWidth, 0, rowHeight);
            var imageBottom = headerHeight + image.Height;
            for (var j = 0; j < indexes.Count; j++)
            {
                var box = placed[j];
                // Finish labels in rows down from the top of the image; split labels in rows up from its bottom.
                var top = kind == MarkKind.Finish ? headerHeight + 4 + box.Top : imageBottom - 4 - box.Bottom;
                boxes[indexes[j]] = new SKRectI(box.Left, top, box.Right, top + box.Height);
            }
        }

        using var boxPaint = new SKPaint { Color = LabelBoxColour, IsAntialias = true };
        foreach (var i in Enumerable.Range(0, shown.Count).Where(i => HasLabel(shown[i])))
        {
            DrawLeader(canvas, boxes[i], columns[i], ColourOf(shown[i]));
        }

        foreach (var i in Enumerable.Range(0, shown.Count).Where(i => HasLabel(shown[i])))
        {
            var box = boxes[i];
            canvas.DrawRoundRect(new SKRect(box.Left, box.Top, box.Right, box.Bottom), 3, 3, boxPaint);
            // A border in the line's colour, so a label goes with the lines of its colour.
            using var borderPaint = new SKPaint { Color = ColourOf(shown[i]), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1 };
            canvas.DrawRoundRect(new SKRect(box.Left + 0.5f, box.Top + 0.5f, box.Right - 0.5f, box.Bottom - 0.5f), 3, 3, borderPaint);
            canvas.DrawText(shown[i].Label, box.Left + LabelPadding, box.Top + (box.Height + LabelFontSize * 0.72f) / 2, SKTextAlign.Left, labelFont, textPaint);
        }

        var labels = boxes;

        using var footerPaint = new SKPaint { Color = FooterTextColour, IsAntialias = true };
        for (var i = 0; i < footerLines.Count; i++)
        {
            canvas.DrawText(footerLines[i], Padding, headerHeight + image.Height + Padding + i * footerLineHeight + FooterFontSize, SKTextAlign.Left, footerFont, footerPaint);
        }

        // Colour at full resolution (4:4:4). Reason: the usual 4:2:0 halves the colour resolution, and a 1 px yellow line turns grey.
        using var snapshot = surface.Snapshot();
        using var pixels = snapshot.PeekPixels() ?? throw new InvalidOperationException("The rendered image has no pixels in memory.");
        using var data = pixels.Encode(new SKJpegEncoderOptions(JpegQuality, SKJpegEncoderDownsample.Downsample444, SKJpegEncoderAlphaOption.Ignore))
                         ?? throw new InvalidOperationException("SkiaSharp could not encode the JPEG.");
        return (data.ToArray(), new RenderLayout(cropLeft, cropWidth, imageLeft, headerHeight, width, height, labels, pieces));
    }

    /// <summary>
    /// The colours for the other races of a merged race. One that looks like the finish colour or the split colour goes last.
    /// Reason: the operator chooses those two, and a merged race must still show its races apart.
    /// </summary>
    internal static IReadOnlyList<SKColor> ColoursOfOtherRaces(SKColor finish, SKColor split)
    {
        static bool Alike(SKColor a, SKColor b) => Math.Abs(a.Red - b.Red) + Math.Abs(a.Green - b.Green) + Math.Abs(a.Blue - b.Blue) < 160;
        return [.. OtherRaceColours.OrderBy(colour => Alike(colour, finish) || Alike(colour, split))];
    }

    private static bool HasLabel(FinishMark mark) => !string.IsNullOrWhiteSpace(mark.Label);

    /// <summary>The width of the mark where a stretch was cut out.</summary>
    public const int CutWidth = 12;

    /// <summary>
    /// The stretches of the image to keep, left to right. One, from <see cref="CropRange"/>, unless <see cref="RenderOptions.CutGaps"/> is on:
    /// then each gap between two finish columns wider than 2 × <see cref="RenderOptions.GapMargin"/> + <see cref="CutWidth"/> is cut,
    /// keeping the gap margin next to each of the two finishes. The outer edges keep <see cref="RenderOptions.Margin"/>.
    /// </summary>
    internal static IReadOnlyList<(int Left, int Right)> KeptRanges(int imageWidth, IEnumerable<int> columns, RenderOptions options)
    {
        var list = columns.Order().ToList();
        var (left, right) = CropRange(imageWidth, list, options);
        if (!options.CropToFinish || !options.CutGaps || list.Count < 2)
        {
            return [(left, right)];
        }

        var gapMargin = Math.Max(0, options.GapMargin);
        var ranges = new List<(int Left, int Right)>();
        var start = left;
        for (var i = 1; i < list.Count; i++)
        {
            if (list[i] - list[i - 1] > 2 * gapMargin + CutWidth)
            {
                ranges.Add((start, list[i - 1] + gapMargin));
                start = list[i] - gapMargin;
            }
        }

        ranges.Add((start, right));
        return ranges;
    }

    /// <summary>The mark where a stretch was cut out: a dark band with a light zigzag down it.</summary>
    private static void DrawCut(SKCanvas canvas, int left, int top, int bottom)
    {
        using var band = new SKPaint { Color = BandColour, IsAntialias = false };
        canvas.DrawRect(new SKRect(left, top, left + CutWidth, bottom), band);
        using var zigzag = new SKPaint { Color = new SKColor(0xD0, 0xD8, 0xE0), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f };
        using var path = new SKPath();
        path.MoveTo(left + 3, top);
        for (var y = top; y < bottom; y += 8)
        {
            path.LineTo(left + CutWidth - 3, y + 4);
            path.LineTo(left + 3, y + 8);
        }

        canvas.DrawPath(path, zigzag);
    }

    /// <summary>
    /// The columns of the image to keep: from the first mark − margin to the last mark + margin, within the image;
    /// or the whole image when <see cref="RenderOptions.CropToFinish"/> is false or there is no mark.
    /// Reason: with auto-capture the image also holds every lap crossing before the finish.
    /// </summary>
    internal static (int Left, int Right) CropRange(int imageWidth, IEnumerable<int> columns, RenderOptions options)
    {
        var list = columns.ToList();
        if (!options.CropToFinish || list.Count == 0)
        {
            return (0, imageWidth - 1);
        }

        var margin = Math.Max(0, options.Margin);
        return (Math.Clamp(list.Min() - margin, 0, imageWidth - 1), Math.Clamp(list.Max() + margin, 0, imageWidth - 1));
    }

    /// <summary>
    /// The box of each label. A lone label is right of its line; if it does not fit there, left of it.
    /// Lines so close that a label beside one would cover the next form a group: the labels of the left half of the group go left of the group,
    /// the others right of it, so no label covers a line of the group; the renderer joins each to its line with a leader.
    /// A label that would overlap one already placed goes on the next row.
    /// </summary>
    /// <param name="labels">The column of each line and the width of its label, in mark order.</param>
    internal static IReadOnlyList<SKRectI> PlaceLabels(IReadOnlyList<(int X, int Width)> labels, int left, int right, int top, int rowHeight)
    {
        var order = Enumerable.Range(0, labels.Count).OrderBy(i => labels[i].X).ToList();

        // Groups of close lines, left to right.
        var groups = new List<List<int>>();
        foreach (var i in order)
        {
            if (groups.Count > 0 && groups[^1][^1] is var previous && labels[i].X <= labels[previous].X + 3 + labels[previous].Width + LabelGap)
            {
                groups[^1].Add(i);
            }
            else
            {
                groups.Add([i]);
            }
        }

        var lefts = new int[labels.Count];
        foreach (var group in groups)
        {
            var groupLeft = labels[group[0]].X;
            var groupRight = labels[group[^1]].X;
            var leftCount = group.Count == 1 ? 0 : (group.Count + 1) / 2;
            for (var k = 0; k < group.Count; k++)
            {
                var width = labels[group[k]].Width;
                var onRight = groupRight + 3;
                var onLeft = groupLeft - 2 - width;
                // The side asked for, or the other side if the label does not fit in the image there.
                lefts[group[k]] = k < leftCount
                    ? onLeft >= left ? onLeft : onRight + width <= right ? onRight : Math.Max(left, onLeft)
                    : onRight + width <= right ? onRight : Math.Max(left, onLeft);
            }
        }

        var rows = new List<List<SKRectI>>();
        var boxes = new SKRectI[labels.Count];
        foreach (var i in order)
        {
            var width = labels[i].Width;
            var boxLeft = lefts[i];
            var row = 0;
            while (row < rows.Count && row < MaxLabelRows - 1 && rows[row].Any(placed => placed.Left < boxLeft + width + LabelGap && boxLeft < placed.Right + LabelGap))
            {
                row++;
            }

            if (row == rows.Count)
            {
                rows.Add([]);
            }

            var boxTop = top + row * (rowHeight + LabelRowGap);
            var box = new SKRectI(boxLeft, boxTop, boxLeft + width, boxTop + rowHeight);
            rows[row].Add(box);
            boxes[i] = box;
        }

        return boxes;
    }

    /// <summary>
    /// A leader from a label to its line, when the label is not right beside the line: a line in the line's colour at the label's middle,
    /// with a dot on the line. Reason: in a group of close lines, the label's side alone does not say which line it belongs to.
    /// </summary>
    private static void DrawLeader(SKCanvas canvas, SKRectI box, int x, SKColor colour)
    {
        var from = box.Left > x ? box.Left : box.Right;
        if (Math.Abs(from - x) <= 4)
        {
            return;
        }

        var y = box.MidY;
        var (start, end) = from < x ? (from, x) : (x, from);
        using var outline = new SKPaint { Color = OutlineColour, IsAntialias = false };
        using var line = new SKPaint { Color = colour, IsAntialias = false };
        canvas.DrawRect(new SKRect(start, y - 1, end + 1, y + 2), outline);
        canvas.DrawRect(new SKRect(start, y, end + 1, y + 1), line);
        canvas.DrawRect(new SKRect(x - 3, y - 3, x + 4, y + 4), outline);
        canvas.DrawRect(new SKRect(x - 2, y - 2, x + 3, y + 3), line);
    }

    /// <summary>A line: solid, dashed (10 px on, 6 off), or dotted (3 on, 4 off) for a time in a capture gap.</summary>
    private enum LineStyle
    {
        Solid,
        Dashed,
        Dotted,
    }

    /// <summary>A 1 px line, with a 1 px dark outline on each side if <paramref name="withOutline"/>.</summary>
    private static void DrawLine(SKCanvas canvas, int x, int top, int bottom, LineStyle style, SKColor colour, bool withOutline)
    {
        var (dash, gap) = style switch
        {
            LineStyle.Dashed => (10, 6),
            LineStyle.Dotted => (3, 4),
            _ => (bottom - top, 0),
        };
        using var outline = new SKPaint { Color = OutlineColour, IsAntialias = false };
        using var line = new SKPaint { Color = colour, IsAntialias = false };
        for (var y = top; y < bottom; y += dash + gap)
        {
            var end = Math.Min(y + dash, bottom);
            if (withOutline)
            {
                canvas.DrawRect(new SKRect(x - 1, y, x + 2, end), outline);
            }

            canvas.DrawRect(new SKRect(x, y, x + 1, end), line);
        }
    }

    /// <summary>The footer items in lines no wider than <paramref name="width"/>. Items on one line are apart by three spaces.</summary>
    private static List<string> Wrap(IReadOnlyList<string> items, SKFont font, int width)
    {
        var lines = new List<string>();
        var current = "";
        foreach (var item in items)
        {
            var joined = current.Length == 0 ? item : current + "   " + item;
            if (current.Length > 0 && font.MeasureText(joined) > width)
            {
                lines.Add(current);
                current = item;
            }
            else
            {
                current = joined;
            }
        }

        if (current.Length > 0)
        {
            lines.Add(current);
        }

        return lines;
    }

    private static SKTypeface Typeface(SKFontStyle style) =>
        SKFontManager.Default.MatchFamily("Arial", style)
        ?? SKFontManager.Default.MatchFamily("Helvetica", style)
        ?? SKTypeface.FromFamilyName(null, style);
}
