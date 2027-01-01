using System.Globalization;
using System.Net.Sockets;
using StillLynx.Core.Lynx;
using StillLynx.Core.Render;
using StillLynx.Core.RemoteControl;
using SkiaSharp;

namespace StillLynx.Core.Export;

/// <summary>
/// Makes the finish images of one race: has the render FinishLynx open the race's event and export each camera,
/// and draws a line at each skater's finish time. One export at a time.
/// </summary>
/// <param name="connect">Opens a connection to the render FinishLynx, with the timeout and the log of the export. Tests give a fake.</param>
/// <param name="localNow">The local time now.</param>
public sealed class FinishImageExport(
    Func<TimeSpan, RemoteLog, CancellationToken, Task<ILynxRemote>> connect,
    Func<DateTime>? localNow = null)
{
    /// <summary>The most camera windows the export looks for.</summary>
    public const int MaxWindows = 9;

    private readonly Func<DateTime> _localNow = localNow ?? (() => DateTime.Now);

    /// <summary>A connection to a real FinishLynx.</summary>
    public static Func<TimeSpan, RemoteLog, CancellationToken, Task<ILynxRemote>> Tcp(string host, int port) =>
        async (timeout, log, cancellationToken) => await LynxRemoteClient.ConnectAsync(host, port, timeout, TimeSpan.FromSeconds(30), cancellationToken, log).ConfigureAwait(false);

    /// <param name="source">
    /// The race: its <c>.lif</c> files, which the export reads again in the results folder (<see cref="ExportSettings.LynxOutputFolder"/>),
    /// and its <c>.evn</c> in the events folder. FinishLynx opens the event where it is, by its full path: it runs on this computer.
    /// </param>
    /// <exception cref="ExportException">A step failed.</exception>
    public async Task<ExportResult> RunAsync(EventRace source, ExportSettings settings, IProgress<ExportProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        var raceNumber = source.Race.RaceNumber;
        var eventFile = source.EventFile.Path ?? throw new ArgumentException("The race has no event file.", nameof(source));
        var exportTime = _localNow();
        var exportId = ExportLogs.NewId(settings.LogFolder, raceNumber, exportTime);
        var log = new RemoteLog();
        log.Note($"Export of race {raceNumber}: {string.Join(", ", source.LifFiles.Select(file => Path.Combine(settings.LynxOutputFolder, file)))}, {eventFile}");
        try
        {
            return await RunCoreAsync(exportId, source, eventFile, raceNumber, exportTime, settings, log, progress, cancellationToken).ConfigureAwait(false);
        }
        catch (ExportException e)
        {
            log.Note($"Export stopped ({e.Failure}): {e.Detail}");
            throw;
        }
        finally
        {
            DeleteExports(settings.LynxOutputFolder, exportId, log);
            if (settings.LogFolder is { } logFolder)
            {
                try
                {
                    Directory.CreateDirectory(logFolder);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                {
                    // TryWriteTo fails too, and a log must not stop the export.
                }

                log.TryWriteTo(ExportLogs.PathFor(logFolder, exportId));
                ExportLogs.Prune(logFolder);
            }
        }
    }

    private async Task<ExportResult> RunCoreAsync(string exportId, EventRace source, string eventFile, string raceNumber, DateTime exportTime,
        ExportSettings settings, RemoteLog log, IProgress<ExportProgress>? progress, CancellationToken cancellationToken)
    {
        // 1. The marks come from the .lif, read once. Reason: all lines then come from the same moment.
        progress?.Report(new ExportProgress(ExportStage.ReadingResults, raceNumber));
        var lifs = new List<LifRace>();
        foreach (var file in source.LifFiles)
        {
            lifs.Add(await ReadRaceAsync(Path.Combine(settings.LynxOutputFolder, file), settings.ReadRetryDelay, cancellationToken).ConfigureAwait(false));
        }

        var race = MergedRace.Combine(raceNumber, lifs, source.RaceOfSkater);
        if (!File.Exists(eventFile))
        {
            throw new ExportException(ExportFailure.ReadResults, $"{eventFile} does not exist.");
        }

        // A finish line for each result with a time; a split line at each last split, if asked. A split not on an image is left out without a note.
        // In a merged race, the skaters of each race after the first have its number in their label and a line in its colour.
        int RaceIndex(LifResult result) => Math.Max(0, race.Parts.ToList().IndexOf(result.Race));
        string WithRace(LifResult result, string label) => label.Length > 0 && RaceIndex(result) > 0 ? $"{result.Race}  {label}" : label;
        var marks = race.Finishers
            .Select(result => (Time: result.TimeValue!.Value, Label: WithRace(result, LabelTemplate.Format(settings.FinishLabel, result)), Kind: MarkKind.Finish, Race: RaceIndex(result)))
            .Concat(settings.ShowSplits
                ? race.Finishers.Where(result => result.LastSplit is not null).Select(result =>
                    (Time: result.LastSplit!.TimeValue!.Value, Label: WithRace(result, LabelTemplate.Format(settings.SplitLabel, result, result.LastSplit)), Kind: MarkKind.Split, Race: RaceIndex(result)))
                : [])
            .ToList();
        var noTime = race.Results
            .Where(result => result.TimeValue is null)
            .Select(result => string.Format(CultureInfo.InvariantCulture, settings.Texts.NoTime, result.Place.Length > 0 ? result.Place : settings.Texts.NoPlace, WithRace(result, Skater(result))))
            .Concat(source.Missing.Select(part => string.Format(CultureInfo.InvariantCulture, settings.Texts.NoResults, part)))
            .ToList();

        // 2. Connect.
        progress?.Report(new ExportProgress(ExportStage.Connecting, raceNumber));
        ILynxRemote remote;
        try
        {
            remote = await connect(settings.ConnectTimeout, log, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is SocketException or TimeoutException or IOException)
        {
            throw new ExportException(ExportFailure.Connect, e.Message, inner: e);
        }

        await using var _ = remote;

        // 3. Open the event where it is.
        progress?.Report(new ExportProgress(ExportStage.OpeningEvent, raceNumber));
        // The full path: a file name alone replies Error.
        await Step(ExportFailure.OpenEvent, 0, () => remote.EventOpenAsync(eventFile, cancellationToken)).ConfigureAwait(false);

        // 4. The windows: ImageGetInfo for 1, 2, … until one does not reply Ok.
        progress?.Report(new ExportProgress(ExportStage.FindingCameras, raceNumber));
        var windowCount = 0;
        while (windowCount < MaxWindows)
        {
            try
            {
                await remote.GetImageInfoAsync(windowCount + 1, ImageInfoOptions.ImageSize, cancellationToken).ConfigureAwait(false);
                windowCount++;
            }
            catch (LynxRemoteException)
            {
                break;
            }
            catch (Exception e) when (e is TimeoutException or IOException)
            {
                throw new ExportException(ExportFailure.Camera, e.Message, windowCount + 1, e);
            }
        }

        if (windowCount == 0)
        {
            throw new ExportException(ExportFailure.NoImage, "ImageGetInfo did not reply Ok for window 1.");
        }

        // 5. Each window.
        var files = new List<string>();
        var cameras = new List<CameraNotes>();
        for (var window = 1; window <= windowCount; window++)
        {
            progress?.Report(new ExportProgress(ExportStage.Camera, raceNumber, window, windowCount));
            var w = window;
            await Step(ExportFailure.Camera, w, () => remote.SetZoomAsync(w, 100, cancellationToken)).ConfigureAwait(false);
            var info = await Step(ExportFailure.Camera, w, () => remote.GetImageInfoAsync(w, ImageInfoOptions.All, cancellationToken)).ConfigureAwait(false);
            if (info.Width is not > 0 || info.Height is not > 0)
            {
                throw new ExportException(ExportFailure.Camera, $"ImageGetInfo for window {w} has no ImageSize.", w);
            }

            var drawn = new List<FinishMark>();
            var notInImage = new List<string>();
            var approximate = new List<string>();
            foreach (var mark in marks)
            {
                if (info.FirstTime is { } first && mark.Time < first || info.LastTime is { } last && mark.Time > last)
                {
                    if (mark.Kind == MarkKind.Finish)
                    {
                        notInImage.Add(mark.Label);
                    }

                    continue;
                }

                await Step(ExportFailure.Camera, w, () => remote.HashTimeAsync(w, mark.Time, cancellationToken)).ConfigureAwait(false);
                var hash = await Step(ExportFailure.Camera, w, () => remote.GetImageInfoAsync(w, ImageInfoOptions.Hash | ImageInfoOptions.Time, cancellationToken)).ConfigureAwait(false);
                if (hash.HashX is not { } x || x < 0 || x >= info.Width)
                {
                    if (mark.Kind == MarkKind.Finish)
                    {
                        notInImage.Add(mark.Label);
                    }

                    continue;
                }

                // More than two frames from the time: the time is in a capture gap and the line is near, not at, the skater.
                var frame = 1 / (info.Rate ?? 1000);
                var isApproximate = hash.Time is not { } frameTime || Math.Abs((frameTime - mark.Time).TotalSeconds) > 2 * frame;
                if (isApproximate)
                {
                    approximate.Add(mark.Label);
                }

                drawn.Add(new FinishMark(x, mark.Label, isApproximate, mark.Kind, mark.Race));
            }

            // ImageExport accepts only a file name: FinishLynx writes it to its output folder, where it writes the .lif files.
            // The name is unique to this export; the image is deleted from there when the export ends.
            var exportName = ExportName(exportId, w);
            await Step(ExportFailure.ExportImage, w, () => remote.ExportAsync(w, exportName, cancellationToken)).ConfigureAwait(false);
            using var image = await ReadExportAsync(Path.Combine(settings.LynxOutputFolder, exportName + ".jpg"), w, info.Width.Value, info.Height.Value, cancellationToken).ConfigureAwait(false);

            string[] header =
            [
                $"{(race.Parts.Count > 0 ? string.Join(" + ", race.Parts) : race.RaceNumber)}  {race.EventName}".Trim(),
                $"{string.Format(CultureInfo.InvariantCulture, settings.Texts.Camera, w)}     {string.Format(CultureInfo.InvariantCulture, settings.Texts.Exported, exportTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))}",
            ];
            List<string> footer =
            [
                .. noTime,
                .. notInImage.Select(label => string.Format(CultureInfo.InvariantCulture, settings.Texts.NotInImage, label)),
                .. approximate.Select(label => string.Format(CultureInfo.InvariantCulture, settings.Texts.Approximate, label)),
            ];
            var (jpeg, _) = FinishImageRenderer.Render(image, drawn, header, footer,
                settings.Render with { FinishLegend = settings.Texts.FinishLegend, SplitLegend = settings.Texts.SplitLegend, Races = race.Parts });
            var output = Path.Combine(settings.OutputFolder, $"{LynxPaths.SafeName(raceNumber)}-cam{w}.jpg");
            WriteOutput(output, jpeg, w);
            files.Add(output);
            cameras.Add(new CameraNotes(w, output, drawn.Count(mark => mark.Kind == MarkKind.Finish), notInImage, approximate));
        }

        return new ExportResult(files, cameras);
    }

    /// <summary>The name, without extension, that <c>ImageExport</c> gets for a window: <c>stilllynx-&lt;export id&gt;-cam&lt;w&gt;</c>, unique to the export.</summary>
    private static string ExportName(string exportId, int window) => $"stilllynx-{exportId}-cam{window.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>
    /// Deletes this export's images from the FinishLynx output folder. Reason: that is the results folder, and it must not fill with images.
    /// </summary>
    private static void DeleteExports(string lynxOutputFolder, string exportId, RemoteLog log)
    {
        try
        {
            if (!Directory.Exists(lynxOutputFolder))
            {
                return;
            }

            foreach (var file in Directory.EnumerateFiles(lynxOutputFolder, $"stilllynx-{exportId}-cam*.jpg"))
            {
                try
                {
                    File.Delete(file);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    log.Note($"Could not delete {file}: {e.Message}");
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log.Note("Could not list the FinishLynx output folder: " + e.Message);
        }
    }

    /// <summary>The lane (<c>L4</c>), or the ID if there is no lane (<c>#28</c>).</summary>
    private static string Skater(LifResult result) =>
        result.Lane is { } lane ? $"L{lane.ToString(CultureInfo.InvariantCulture)}" : $"#{result.Id}";

    /// <summary>Runs a remote-control step and gives its failure the step's name.</summary>
    private static async Task<T> Step<T>(ExportFailure failure, int window, Func<Task<T>> step)
    {
        try
        {
            return await step().ConfigureAwait(false);
        }
        catch (LynxRemoteException e)
        {
            throw new ExportException(failure, e.Message, window, e);
        }
        catch (Exception e) when (e is TimeoutException or IOException)
        {
            throw new ExportException(failure, e.Message, window, e);
        }
    }

    /// <summary>
    /// Reads the race from the <c>.lif</c>. The file is opened read-only and shared, as FinishLynx can have it open.
    /// A read that fails is tried twice more, after the retry delay.
    /// </summary>
    private static async Task<LifRace> ReadRaceAsync(string lifFile, TimeSpan retryDelay, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                byte[] bytes;
                await using (var input = new FileStream(lifFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, useAsync: true))
                {
                    using var memory = new MemoryStream();
                    await input.CopyToAsync(memory, cancellationToken).ConfigureAwait(false);
                    bytes = memory.ToArray();
                }

                var race = LifFile.Parse(Path.GetFileName(lifFile), LifFile.Decode(bytes).Text);
                return race.RaceNumber.Length > 0 ? race : throw new ExportException(ExportFailure.ReadResults, $"{lifFile} has no race number.");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (attempt == 3 || e is FileNotFoundException or DirectoryNotFoundException)
                {
                    throw new ExportException(ExportFailure.ReadResults, $"Could not read {lifFile}: {e.Message}", inner: e);
                }

                await Task.Delay(retryDelay, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Reads the image FinishLynx exported. It must be width × height: at zoom 100 % its columns are the columns of <c>Hash</c>.
    /// A file that is not there yet, still open in FinishLynx, or cannot be decoded is read again a few times.
    /// Reason: the reply can come before the file is complete on a network folder.
    /// </summary>
    private static async Task<SKBitmap> ReadExportAsync(string path, int window, int width, int height, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            SKBitmap? image = null;
            try
            {
                if (File.Exists(path))
                {
                    // FileShare.None: fails while FinishLynx still has the file open.
                    byte[] bytes;
                    using (var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
                    {
                        using var memory = new MemoryStream();
                        input.CopyTo(memory);
                        bytes = memory.ToArray();
                    }

                    image = SKBitmap.Decode(bytes);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Read again below.
            }

            if (image is not null)
            {
                if (image.Width == width && image.Height == height)
                {
                    return image;
                }

                var size = $"{image.Width} × {image.Height}";
                image.Dispose();
                throw new ExportException(ExportFailure.ExportImage, $"The image of window {window} is {size}, not {width} × {height}.", window);
            }

            if (attempt == 10)
            {
                throw new ExportException(ExportFailure.ExportImage,
                    $"FinishLynx replied Ok but {path} cannot be found or read. FinishLynx writes exported images to its output folder (where it writes .lif files); the results folder must be that folder.",
                    window);
            }

            await Task.Delay(200, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Writes the finished image: to <c>.tmp</c>, then over the old one. Reason: an export after a correction replaces the old image.</summary>
    private static void WriteOutput(string path, byte[] jpeg, int window)
    {
        var temporary = path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(temporary, jpeg);
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            try
            {
                File.Delete(temporary);
            }
            catch (Exception deleteError) when (deleteError is IOException or UnauthorizedAccessException)
            {
                // The .tmp stays. The next export writes it again.
            }

            throw new ExportException(ExportFailure.WriteImage, $"Could not write {path}: {e.Message}", window, e);
        }
    }
}
