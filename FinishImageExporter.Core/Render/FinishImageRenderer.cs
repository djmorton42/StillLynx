using SkiaSharp;

namespace FinishImageExporter.Core.Render;

/// <summary>A line on the finish image.</summary>
/// <param name="X">The pixel column in the exported image: the column of the hash line at the skater's time.</param>
/// <param name="Label">The text at the top of the line, for example <c>L4  2:47.652</c>.</param>
/// <param name="Approximate">True if the time is in a capture gap: the line is dotted.</param>
public sealed record FinishMark(int X, string Label, bool Approximate, MarkKind Kind = MarkKind.Finish);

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
/// <param name="CropWidth">How many columns of the source image are in the result.</param>
/// <param name="ImageLeft">The column of the result where the source image starts.</param>
/// <param name="ImageTop">The row of the result where the source image starts (under the header).</param>
/// <param name="Labels">The box of each label, in mark order.</param>
public sealed record RenderLayout(int CropLeft, int CropWidth, int ImageLeft, int ImageTop, int Width, int Height, IReadOnlyList<SKRectI> Labels);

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
        var (cropLeft, cropRight) = CropRange(image.Width, finishes.Count > 0 ? finishes : marks.Select(mark => mark.X), options);
        var cropWidth = cropRight - cropLeft + 1;

        var headerWidth = header.Count == 0 ? 0 : (int)Math.Ceiling(header.Max(line => headerFont.MeasureText(line))) + 2 * Padding;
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

        canvas.DrawBitmap(image, new SKRect(cropLeft, 0, cropRight + 1, image.Height), new SKRect(imageLeft, headerHeight, imageLeft + cropWidth, headerHeight + image.Height));

        var finishColour = RenderOptions.ParseColour(options.LineColour) ?? RenderOptions.ParseColour(RenderOptions.DefaultLineColour)!.Value;
        var splitColour = RenderOptions.ParseColour(options.SplitColour) ?? RenderOptions.ParseColour(RenderOptions.DefaultSplitColour)!.Value;
        SKColor ColourOf(FinishMark mark) => mark.Kind == MarkKind.Split ? splitColour : finishColour;

        // Marks outside the crop (a split far from the finish) are not drawn.
        var shown = marks.Where(mark => mark.X >= cropLeft && mark.X <= cropRight).ToList();
        var columns = shown.Select(mark => imageLeft + mark.X - cropLeft).ToList();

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
            var indexes = Enumerable.Range(0, shown.Count).Where(i => shown[i].Kind == kind).ToList();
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
        for (var i = 0; i < shown.Count; i++)
        {
            var box = boxes[i];
            canvas.DrawRoundRect(new SKRect(box.Left, box.Top, box.Right, box.Bottom), 3, 3, boxPaint);
            // A bar in the line's colour on the side of the label nearest the image's middle, so the label's line is clear.
            using var barPaint = new SKPaint { Color = ColourOf(shown[i]), IsAntialias = false };
            var barTop = shown[i].Kind == MarkKind.Finish ? box.Bottom - 2 : box.Top;
            canvas.DrawRect(new SKRect(box.Left + 3, barTop, box.Right - 3, barTop + 2), barPaint);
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
        return (data.ToArray(), new RenderLayout(cropLeft, cropWidth, imageLeft, headerHeight, width, height, labels));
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
    /// The box of each label. A label is right of its line; if it does not fit there, left of it.
    /// A label that would overlap one already placed goes on the next row. Reason: skaters can finish within a few pixels of each other.
    /// </summary>
    /// <param name="labels">The column of each line and the width of its label, in mark order.</param>
    internal static IReadOnlyList<SKRectI> PlaceLabels(IReadOnlyList<(int X, int Width)> labels, int left, int right, int top, int rowHeight)
    {
        var rows = new List<List<SKRectI>>();
        var boxes = new SKRectI[labels.Count];
        foreach (var i in Enumerable.Range(0, labels.Count).OrderBy(i => labels[i].X))
        {
            var (x, width) = labels[i];
            var boxLeft = x + 3 + width <= right ? x + 3 : Math.Max(left, x - 2 - width);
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
