using System.Globalization;
using System.Net.Sockets;
using FinishImageExporter.Core.Lynx;
using FinishImageExporter.Core.Render;
using FinishImageExporter.Core.RemoteControl;
using SkiaSharp;

namespace FinishImageExporter.Core.Export;

/// <summary>
/// Makes the finish images of one race: copies the event, has the render FinishLynx open the copy and export each camera,
/// and draws a line at each skater's finish time. One export at a time.
/// </summary>
/// <param name="connect">Opens a connection to the render FinishLynx, with the timeout and the log of the export. Tests give a fake.</param>
/// <param name="localNow">The local time now.</param>
/// <param name="deleteFolder">Deletes a folder and all in it, for the cleanup. Tests give their own.</param>
public sealed class FinishImageExport(
    Func<TimeSpan, RemoteLog, CancellationToken, Task<ILynxRemote>> connect,
    Func<DateTime>? localNow = null,
    Action<string>? deleteFolder = null)
{
    /// <summary>The most camera windows the export looks for.</summary>
    public const int MaxWindows = 9;

    private readonly Func<DateTime> _localNow = localNow ?? (() => DateTime.Now);

    /// <summary>A connection to a real FinishLynx.</summary>
    public static Func<TimeSpan, RemoteLog, CancellationToken, Task<ILynxRemote>> Tcp(string host, int port) =>
        async (timeout, log, cancellationToken) => await LynxRemoteClient.ConnectAsync(host, port, timeout, TimeSpan.FromSeconds(30), cancellationToken, log).ConfigureAwait(false);

    /// <summary>The log of the remote-control connection in each export folder.</summary>

    /// <param name="lifFile">The <c>.lif</c> of the race in the results folder.</param>
    /// <param name="eventFile">The <c>.evn</c> of the race in the events folder.</param>
    /// <exception cref="ExportException">A step failed. The temporary export folder stays.</exception>
    public async Task<ExportResult> RunAsync(string lifFile, string eventFile, string raceNumber, ExportSettings settings,
        IProgress<ExportProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        var exportTime = _localNow();

        // 1. A new temporary export folder.
        string folder;
        try
        {
            folder = TemporaryFolders.Create(settings.TemporaryFolder, raceNumber, exportTime);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new ExportException(ExportFailure.TemporaryFolder, $"Could not make a folder in {settings.TemporaryFolder}: {e.Message}", inner: e);
        }

        var log = new RemoteLog();
        log.Note($"Export of race {raceNumber}: {lifFile}, {eventFile}");
        try
        {
            return await RunInFolderAsync(folder, lifFile, eventFile, raceNumber, exportTime, settings, log, progress, cancellationToken).ConfigureAwait(false);
        }
        catch (ExportException e)
        {
            log.Note($"Export stopped ({e.Failure}): {e.Detail}");
            throw new ExportException(e.Failure, e.Detail, e.Window, e.InnerException) { ExportFolder = folder };
        }
        finally
        {
            DeleteStrayExports(settings.LynxOutputFolder, folder, log);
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

                log.TryWriteTo(ExportLogs.PathFor(logFolder, folder));
                ExportLogs.Prune(logFolder);
            }
        }
    }

    private async Task<ExportResult> RunInFolderAsync(string folder, string lifFile, string eventFile, string raceNumber, DateTime exportTime,
        ExportSettings settings, RemoteLog log, IProgress<ExportProgress>? progress, CancellationToken cancellationToken)
    {
        // 2. Copy the .lif, the .evn and the images. The event and its images are named after the race: 38D.evn, 38D.i01, ….
        // Reason: a path without spaces or parentheses is the safest for EventOpen. FinishLynx finds the images by the base name of the event.
        var copyName = TemporaryFolders.SafeName(raceNumber);
        progress?.Report(new ExportProgress(ExportStage.Copying, raceNumber));
        string[] sources;
        try
        {
            sources = [lifFile, eventFile, .. EventFiles.ImageFiles(eventFile)];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ExportException(ExportFailure.Copy, $"Could not list the images of {eventFile}: {e.Message}", inner: e);
        }

        foreach (var source in sources)
        {
            var name = source == lifFile ? Path.GetFileName(source) : copyName + Path.GetExtension(source).ToLowerInvariant();
            await CopyAsync(source, Path.Combine(folder, name), settings.CopyRetryDelay, cancellationToken).ConfigureAwait(false);
        }

        // 3. The marks come from the copied .lif. Reason: the times and the image then come from the same moment.
        var race = ReadRace(Path.Combine(folder, Path.GetFileName(lifFile)));
        // A finish line for each result with a time; a split line at each last split, if asked. A split not on an image is left out without a note.
        var marks = race.Finishers
            .Select(result => (Time: result.TimeValue!.Value, Label: LabelTemplate.Format(settings.FinishLabel, result), Kind: MarkKind.Finish))
            .Concat(settings.ShowSplits
                ? race.Finishers.Where(result => result.LastSplit is not null).Select(result =>
                    (Time: result.LastSplit!.TimeValue!.Value, Label: LabelTemplate.Format(settings.SplitLabel, result, result.LastSplit), Kind: MarkKind.Split))
                : [])
            .ToList();
        var noTime = race.Results
            .Where(result => result.TimeValue is null)
            .Select(result => string.Format(CultureInfo.InvariantCulture, settings.Texts.NoTime, result.Place.Length > 0 ? result.Place : settings.Texts.NoPlace, Skater(result)))
            .ToList();

        // 4. Connect.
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

        // 5. Open the copy.
        progress?.Report(new ExportProgress(ExportStage.OpeningEvent, raceNumber));
        var copiedEvent = Path.Combine(folder, copyName + ".evn");
        await Step(ExportFailure.OpenEvent, 0, () => remote.EventOpenAsync(ForLynx(copiedEvent, settings), cancellationToken)).ConfigureAwait(false);

        // 6. The windows: ImageGetInfo for 1, 2, … until one does not reply Ok.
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

        // 7. Each window.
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

                drawn.Add(new FinishMark(x, mark.Label, isApproximate, mark.Kind));
            }

            // ImageExport accepts only a file name: FinishLynx writes it to its output folder, where it writes the .lif files.
            // The name is unique to this export; the image is moved into the export folder at once.
            var exportName = ExportName(folder, w);
            var exported = Path.Combine(folder, $"cam{w}.jpg");
            await Step(ExportFailure.ExportImage, w, () => remote.ExportAsync(w, exportName, cancellationToken)).ConfigureAwait(false);
            await MoveExportAsync(Path.Combine(settings.LynxOutputFolder, exportName + ".jpg"), exported, w, cancellationToken).ConfigureAwait(false);
            using var image = await ReadExportAsync(exported, w, info.Width.Value, info.Height.Value, cancellationToken).ConfigureAwait(false);

            string[] header =
            [
                $"{race.RaceNumber}  {race.EventName}".Trim(),
                $"{string.Format(CultureInfo.InvariantCulture, settings.Texts.Camera, w)}     {string.Format(CultureInfo.InvariantCulture, settings.Texts.Exported, exportTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))}",
            ];
            List<string> footer =
            [
                .. noTime,
                .. notInImage.Select(label => string.Format(CultureInfo.InvariantCulture, settings.Texts.NotInImage, label)),
                .. approximate.Select(label => string.Format(CultureInfo.InvariantCulture, settings.Texts.Approximate, label)),
            ];
            var (jpeg, _) = FinishImageRenderer.Render(image, drawn, header, footer, settings.Render);
            var output = Path.Combine(settings.OutputFolder, $"{TemporaryFolders.SafeName(raceNumber)}-cam{w}.jpg");
            WriteOutput(output, jpeg, w);
            files.Add(output);
            cameras.Add(new CameraNotes(w, output, drawn.Count(mark => mark.Kind == MarkKind.Finish), notInImage, approximate));
        }

        // 8. Delete the earlier export folders. Not this one: FinishLynx has it open.
        progress?.Report(new ExportProgress(ExportStage.CleaningUp, raceNumber));
        TemporaryFolders.CleanUp(settings.TemporaryFolder, folder, deleteFolder);

        return new ExportResult(files, folder, cameras);
    }

    /// <summary>The name, without extension, that <c>ImageExport</c> gets for a window: <c>fie-&lt;export folder&gt;-cam&lt;w&gt;</c>, unique to the export.</summary>
    private static string ExportName(string folder, int window) => $"fie-{Path.GetFileName(folder)}-cam{window.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>
    /// Moves the image FinishLynx wrote to its output folder into the export folder. Waits up to 2 s for it.
    /// Reason: the output folder can be a network folder, and the .lif folder must not fill with images.
    /// </summary>
    private static async Task MoveExportAsync(string written, string destination, int window, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                if (File.Exists(written))
                {
                    File.Move(written, destination, overwrite: true);
                    return;
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // FinishLynx can still have it open. Try again below.
            }

            if (attempt == 10)
            {
                throw new ExportException(ExportFailure.ExportImage,
                    $"FinishLynx replied Ok but {written} cannot be found or moved. FinishLynx writes exported images to its output folder (where it writes .lif files); the results folder must be that folder.",
                    window);
            }

            await Task.Delay(200, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Deletes this export's images that are still in the FinishLynx output folder.
    /// Reason: FinishLynx runs each command again when it reads the line feed after it, so it writes each image a second time when the next command comes.
    /// </summary>
    private static void DeleteStrayExports(string lynxOutputFolder, string folder, RemoteLog log)
    {
        try
        {
            if (!Directory.Exists(lynxOutputFolder))
            {
                return;
            }

            foreach (var stray in Directory.EnumerateFiles(lynxOutputFolder, $"fie-{Path.GetFileName(folder)}-cam*.jpg"))
            {
                try
                {
                    File.Delete(stray);
                    log.Note("Deleted the repeated export " + stray);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    log.Note($"Could not delete the repeated export {stray}: {e.Message}");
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

    private static string ForLynx(string localPath, ExportSettings settings) =>
        TemporaryFolders.ForLynx(localPath, settings.TemporaryFolder, settings.TemporaryFolderForLynx);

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
    /// Copies a file that FinishLynx can have open: the source is opened read-only and shared for reading, writing and deleting.
    /// A copy that fails is tried twice more, after the retry delay.
    /// </summary>
    private static async Task CopyAsync(string source, string destination, TimeSpan retryDelay, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, useAsync: true);
                await using var output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true);
                await input.CopyToAsync(output, cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (attempt == 3)
                {
                    throw new ExportException(ExportFailure.Copy, $"Could not copy {source}: {e.Message}", inner: e);
                }

                await Task.Delay(retryDelay, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static LifRace ReadRace(string lifFile)
    {
        try
        {
            var race = LifFile.Parse(Path.GetFileName(lifFile), LifFile.Decode(File.ReadAllBytes(lifFile)).Text);
            return race.RaceNumber.Length > 0 ? race : throw new ExportException(ExportFailure.ReadResults, $"{lifFile} has no race number.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ExportException(ExportFailure.ReadResults, $"Could not read {lifFile}: {e.Message}", inner: e);
        }
    }

    /// <summary>
    /// Reads the image FinishLynx exported. It must be width × height: at zoom 100 % its columns are the columns of <c>Hash</c>.
    /// A file that is not there yet or cannot be decoded is read again a few times. Reason: the reply can come before the file is complete on a network folder.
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
                    image = SKBitmap.Decode(path);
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
                throw new ExportException(ExportFailure.ExportImage, $"FinishLynx did not write {path}.", window);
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
