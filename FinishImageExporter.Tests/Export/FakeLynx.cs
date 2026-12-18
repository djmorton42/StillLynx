using System.Globalization;
using FinishImageExporter.Core.Lynx;
using FinishImageExporter.Core.RemoteControl;
using SkiaSharp;

namespace FinishImageExporter.Tests.Export;

/// <summary>A camera window of <see cref="FakeLynx"/>. <see cref="Column"/> gives the column and the frame time nearest a time.</summary>
internal sealed record FakeWindow(int Width, int Height, double Rate, TimeSpan First, TimeSpan Last, Func<TimeSpan, (int X, TimeSpan Frame)> Column)
{
    /// <summary>A window where each column is one frame from <paramref name="first"/>, without capture gaps.</summary>
    public static FakeWindow Linear(int width, int height, double rate, TimeSpan first) =>
        new(width, height, rate, first, first + TimeSpan.FromSeconds((width - 1) / rate),
            time => ((int)Math.Round((time - first).TotalSeconds * rate), time));
}

/// <summary>
/// A fake render FinishLynx: it replies as the tests on equipment showed, and writes a grey JPEG on ImageExport.
/// </summary>
/// <param name="outputFolder">The FinishLynx output folder (where it writes .lif files): ImageExport writes there, and replies Error for a path.</param>
/// <param name="toLocal">Turns a path as FinishLynx sees it into a local path.</param>
internal sealed class FakeLynx(string outputFolder, IReadOnlyList<FakeWindow> windows, Func<string, string>? toLocal = null) : ILynxRemote
{
    private string? _last;

    private readonly Func<string, string> _toLocal = toLocal ?? (path => path);
    private readonly Dictionary<int, (int X, TimeSpan Time)> _hash = [];
    private bool _eventOpen;

    public List<string> Commands { get; } = [];

    public bool Disposed { get; private set; }

    /// <summary>The command that replies Error, if any.</summary>
    public string? FailOn { get; init; }

    /// <summary>If true, ImageExport replies Ok but writes no file.</summary>
    public bool WritesNoImage { get; init; }

    /// <summary>If set, ImageExport writes an image this much wider than the window.</summary>
    public int ExtraWidth { get; init; }

    /// <summary>If true, each command runs again when the next one comes, as the real FinishLynx does with the line feed after a command.</summary>
    public bool Repeats { get; init; }

    public Task<LynxReply> SendAsync(string command, CancellationToken cancellationToken = default)
    {
        if (Repeats && _last is not null)
        {
            try
            {
                Run(_last);
            }
            catch (LynxRemoteException)
            {
                // The repeat's reply is skipped by the real client.
            }
        }

        _last = command;
        Commands.Add(command);
        return Run(command);
    }

    private Task<LynxReply> Run(string command)
    {
        var options = LynxReply.Pairs(command).ToDictionary(pair => pair.Name, pair => pair.Value);
        var name = options["Command"];
        if (FailOn is not null && command.StartsWith(FailOn, StringComparison.Ordinal))
        {
            throw new LynxRemoteException(command, "Error");
        }

        var window = options.TryGetValue("Window", out var w) ? int.Parse(w, CultureInfo.InvariantCulture) : 1;
        switch (name)
        {
            case "EventOpen":
                _eventOpen = File.Exists(_toLocal(options["File"]));
                return Reply(_eventOpen, command);
            case "ImageGetInfo":
                return Reply(_eventOpen && window <= windows.Count, command, () => Info(window, options["Options"]));
            case "ImageDraw":
                if (!_eventOpen || window > windows.Count)
                {
                    return Reply(false, command);
                }

                if (options.TryGetValue("HashTime", out var time))
                {
                    _hash[window] = windows[window - 1].Column(LifFile.ParseTime(time)!.Value);
                }

                return Reply(true, command);
            case "ImageExport":
                if (!_eventOpen || window > windows.Count || options["File"].IndexOfAny(['\\', '/', ':']) >= 0)
                {
                    return Reply(false, command);
                }

                if (!WritesNoImage)
                {
                    var fw = windows[window - 1];
                    using var bitmap = new SKBitmap(fw.Width + ExtraWidth, fw.Height);
                    bitmap.Erase(new SKColor(0x80, 0x80, 0x80));
                    using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg, 90);
                    var fileName = options["File"];
                    File.WriteAllBytes(Path.Combine(outputFolder, Path.HasExtension(fileName) ? fileName : fileName + ".jpg"), data.ToArray());
                }

                return Reply(true, command);
            default:
                throw new LynxRemoteException(command, "Unknown");
        }
    }

    private string Info(int window, string mask)
    {
        var fw = windows[window - 1];
        var hash = _hash.TryGetValue(window, out var h) ? h : (0, fw.First);
        var all = mask.Length == 0;
        var bits = all ? 0 : int.Parse(mask, CultureInfo.InvariantCulture);
        var parts = new List<string>();
        void Add(int bit, string text)
        {
            if (all || (bits & bit) != 0)
            {
                parts.Add(text);
            }
        }

        Add(1, "Orientation=Right;");
        Add(2, "Zoom=100%;");
        Add(4, $"ImageSize={fw.Width},{fw.Height};");
        Add(32, $"Hash={hash.Item1},320;");
        Add(64, $"Time={LynxCommands.FormatTime(hash.Item2)};");
        Add(128, $"Rate={fw.Rate.ToString(CultureInfo.InvariantCulture)};");
        Add(256, $"FirstTime={LynxCommands.FormatTime(fw.First)};");
        Add(512, $"LastTime={LynxCommands.FormatTime(fw.Last)};");
        return string.Concat(parts);
    }

    private static Task<LynxReply> Reply(bool ok, string command, Func<string>? values = null) =>
        ok ? Task.FromResult(LynxReply.Parse("Reply=Ok;" + (values?.Invoke() ?? ""))) : throw new LynxRemoteException(command, "Error");

    public ValueTask DisposeAsync()
    {
        Disposed = true;
        return ValueTask.CompletedTask;
    }
}
