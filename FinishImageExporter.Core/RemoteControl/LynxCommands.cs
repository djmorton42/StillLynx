using System.Globalization;
using System.Text;
using FinishImageExporter.Core.Lynx;

namespace FinishImageExporter.Core.RemoteControl;

/// <summary>What <c>ImageGetInfo</c> replied for a camera window. A value the reply did not have is null.</summary>
public sealed record ImageInfo
{
    /// <summary><c>Left</c> or <c>Right</c>.</summary>
    public string? Orientation { get; init; }

    public int? ZoomPercent { get; init; }

    /// <summary>The width of the image at the current zoom. At 100 % one pixel column is one captured frame.</summary>
    public int? Width { get; init; }

    public int? Height { get; init; }

    /// <summary>The column of the hash line, in image coordinates at the current zoom.</summary>
    public int? HashX { get; init; }

    /// <summary>The time of the frame at the hash line, from the start of the race.</summary>
    public TimeSpan? Time { get; init; }

    /// <summary>Frames per second.</summary>
    public double? Rate { get; init; }

    public TimeSpan? FirstTime { get; init; }

    public TimeSpan? LastTime { get; init; }

    public static ImageInfo From(LynxReply reply) => new()
    {
        Orientation = reply["Orientation"],
        ZoomPercent = Integer(reply["Zoom"]?.TrimEnd('%')),
        Width = Pair(reply["ImageSize"]).First,
        Height = Pair(reply["ImageSize"]).Second,
        HashX = Pair(reply["Hash"]).First,
        Time = reply["Time"] is { } time ? LifFile.ParseTime(time) : null,
        Rate = double.TryParse(reply["Rate"], NumberStyles.Float, CultureInfo.InvariantCulture, out var rate) && rate > 0 ? rate : null,
        FirstTime = reply["FirstTime"] is { } first ? LifFile.ParseTime(first) : null,
        LastTime = reply["LastTime"] is { } last ? LifFile.ParseTime(last) : null,
    };

    private static (int? First, int? Second) Pair(string? text)
    {
        var parts = (text ?? "").Split(',');
        return (Integer(parts[0]), parts.Length > 1 ? Integer(parts[1]) : null);
    }

    private static int? Integer(string? text) =>
        int.TryParse(text?.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number : null;
}

/// <summary>The bits of <c>ImageGetInfo</c>'s <c>Options</c>: which values the reply has.</summary>
[Flags]
public enum ImageInfoOptions
{
    /// <summary>All values: <c>Options=;</c>.</summary>
    All = 0,
    Orientation = 1,
    Zoom = 2,
    ImageSize = 4,
    Origin = 8,
    WindowSize = 16,
    Hash = 32,
    Time = 64,
    Rate = 128,
    FirstTime = 256,
    LastTime = 512,
}

/// <summary>The FinishLynx remote-control commands that the export uses.</summary>
public static class LynxCommands
{
    /// <summary>
    /// A command packet without the line end: <c>Command=name;Name=Value;…</c>.
    /// Only a value with <c>;</c> is in double quotes. Reason: FinishLynx showed "error opening file" for a quoted path with spaces,
    /// so it probably reads the quotes as part of the name; a space or <c>=</c> in a value needs no quotes, as pairs end at <c>;</c>.
    /// </summary>
    public static string Format(string command, params (string Name, string Value)[] options)
    {
        var packet = new StringBuilder($"Command={command};");
        foreach (var (name, value) in options)
        {
            packet.Append(name).Append('=').Append(Quote(value)).Append(';');
        }

        return packet.ToString();
    }

    /// <summary>A time as FinishLynx reads it: <c>m:ss.ffff</c>, or <c>h:mm:ss.ffff</c> from one hour.</summary>
    public static string FormatTime(TimeSpan time)
    {
        var ticks = Math.Round(time.Ticks / 1000.0) * 1000; // To 0.1 ms.
        var rounded = TimeSpan.FromTicks((long)ticks);
        return rounded.TotalHours >= 1
            ? string.Create(CultureInfo.InvariantCulture, $"{(int)rounded.TotalHours}:{rounded.Minutes:00}:{rounded.Seconds:00}.{rounded.Ticks % TimeSpan.TicksPerSecond / 1000:0000}")
            : string.Create(CultureInfo.InvariantCulture, $"{rounded.Minutes}:{rounded.Seconds:00}.{rounded.Ticks % TimeSpan.TicksPerSecond / 1000:0000}");
    }

    public static Task<LynxReply> EventOpenAsync(this ILynxRemote remote, string path, CancellationToken cancellationToken = default) =>
        remote.SendAsync(Format("EventOpen", ("File", path)), cancellationToken);

    public static async Task<ImageInfo> GetImageInfoAsync(this ILynxRemote remote, int window, ImageInfoOptions options, CancellationToken cancellationToken = default)
    {
        var mask = options == ImageInfoOptions.All ? "" : ((int)options).ToString(CultureInfo.InvariantCulture);
        return ImageInfo.From(await remote.SendAsync(Format("ImageGetInfo", Window(window), ("Options", mask)), cancellationToken).ConfigureAwait(false));
    }

    public static Task<LynxReply> SetZoomAsync(this ILynxRemote remote, int window, int percent, CancellationToken cancellationToken = default) =>
        remote.SendAsync(Format("ImageDraw", Window(window), ("Zoom", percent.ToString(CultureInfo.InvariantCulture) + "%")), cancellationToken);

    /// <summary>Moves the hash line to the frame closest to <paramref name="time"/>.</summary>
    public static Task<LynxReply> HashTimeAsync(this ILynxRemote remote, int window, TimeSpan time, CancellationToken cancellationToken = default) =>
        remote.SendAsync(Format("ImageDraw", Window(window), ("HashTime", FormatTime(time))), cancellationToken);

    /// <summary>
    /// Exports the whole image of a window at the current zoom to a JPEG.
    /// <paramref name="path"/> is a file name only: FinishLynx writes it to its output folder (where it writes .lif files). A full path replies Error.
    /// </summary>
    public static Task<LynxReply> ExportAsync(this ILynxRemote remote, int window, string path, CancellationToken cancellationToken = default) =>
        remote.SendAsync(Format("ImageExport", Window(window), ("Area", "0a,0a,-1a,-1a"), ("File", path)), cancellationToken);

    private static (string, string) Window(int window) => ("Window", window.ToString(CultureInfo.InvariantCulture));

    private static string Quote(string value) =>
        value.Contains(';', StringComparison.Ordinal) ? "\"" + value.Replace("\"", "", StringComparison.Ordinal) + "\"" : value;
}
