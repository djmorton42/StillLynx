using System.Net.Sockets;
using StillLynx.Core.Export;
using StillLynx.Core.Lynx;
using StillLynx.Core.Render;
using StillLynx.Core.RemoteControl;
using SkiaSharp;

namespace StillLynx.Tests.Export;

public class FinishImageExportTests : IDisposable
{
    private const string EventName = "M 1000 Semi 38D (38D-1-1)";

    private const string Lif38D =
        "38D,1,1,\"M 1000 Semi\",,,,,,,9:12:00.7395\r\n" +
        "1,28,4,DEROME,Emily,Longueuil,2:47.652,,2:47.652,,,\r\n" +
        "2,31,1,ROY,Anne,Laval,2:47.900,,0.248,,,\r\n" +
        "DNF,33,5,TREMBLAY,Julie,Québec,,,,,,\r\n";

    private static readonly DateTime Now = new(2026, 12, 17, 10, 15, 0);

    private readonly TempFolder _root = new();

    public FinishImageExportTests()
    {
        foreach (var folder in new[] { Results, Events, Output })
        {
            Directory.CreateDirectory(folder);
        }

        File.WriteAllText(LifPath, Lif38D);
        File.WriteAllText(EventPath, "event");
        File.WriteAllText(Path.Combine(Events, EventName + ".i01"), "camera 1");
        File.WriteAllText(Path.Combine(Events, EventName + ".i02"), "camera 2");
    }

    public void Dispose() => _root.Dispose();

    private string Results => Path.Combine(_root.Path, "results");

    private string Events => Path.Combine(_root.Path, "events");

    private string Output => Path.Combine(_root.Path, "out");

    private string Logs => Path.Combine(_root.Path, "logs");

    private string LifPath => Path.Combine(Results, "38D-1-01.lif");

    private string EventPath => Path.Combine(Events, EventName + ".evn");

    /// <summary>Camera 1: 2000 frames at 1000 fps from 2:46.000, so 2:47.652 is column 1652.</summary>
    private static FakeWindow Camera1 => FakeWindow.Linear(2000, 64, 1000, TimeSpan.FromSeconds(166));

    /// <summary>Camera 2: 1600 fps from 2:47.700, so the first skater (2:47.652) is not in its image.</summary>
    private static FakeWindow Camera2 => FakeWindow.Linear(1200, 48, 1600, TimeSpan.FromSeconds(167.7));

    private ExportSettings Settings() =>
        new(Output, Results, new RenderOptions(CropToFinish: true, Margin: 100)) { ReadRetryDelay = TimeSpan.Zero, LogFolder = Logs };

    private EventRace Race38D => new(new LifRace("38D-1-01.lif", "38D", "M 1000 Semi", []), new EventFileMatch(EventFileStatus.Found, EventPath), ["38D-1-01.lif"]);

    private static FinishImageExport Export(ILynxRemote lynx) =>
        new((_, _, _) => Task.FromResult(lynx), () => Now);

    private Task<ExportResult> Run(ILynxRemote lynx, ExportSettings? settings = null) =>
        Export(lynx).RunAsync(Race38D, settings ?? Settings(), cancellationToken: TestContext.Current.CancellationToken);

    /// <summary>Lane 4's last split (2:47.650) is on camera 1; lane 1's (2:40.000) is on no camera.</summary>
    private const string Lif38DSplits =
        "38D,1,1,\"M 1000 Semi\",,,,,,,9:12:00.7395\r\n" +
        "1,28,4,DEROME,Emily,Longueuil,2:47.652,,2:47.652,,\"2:37.100 (10.100),2:47.650 (10.550)\",,\r\n" +
        "2,31,1,ROY,Anne,Laval,2:47.900,,0.248,,\"2:40.000 (11.000)\",,\r\n";

    [Fact]
    public async Task A_line_goes_at_each_last_split_on_the_image_and_a_split_on_no_image_has_no_note()
    {
        File.WriteAllText(LifPath, Lif38DSplits);
        var lynx = new FakeLynx(Results, [Camera1]);

        var result = await Run(lynx);

        var hashTimes = lynx.Commands.Where(command => command.Contains("HashTime=", StringComparison.Ordinal)).ToList();
        Assert.Equal(3, hashTimes.Count);
        Assert.Contains(hashTimes, command => command.Contains("HashTime=2:47.6500;", StringComparison.Ordinal));
        Assert.DoesNotContain(hashTimes, command => command.Contains("HashTime=2:40", StringComparison.Ordinal));
        Assert.Equal((2, 0), (result.Cameras[0].Drawn, result.Cameras[0].NotInImage.Count));
    }

    [Fact]
    public async Task No_split_line_when_splits_are_off()
    {
        File.WriteAllText(LifPath, Lif38DSplits);
        var lynx = new FakeLynx(Results, [Camera1]);

        await Run(lynx, Settings() with { ShowSplits = false });

        Assert.Equal(2, lynx.Commands.Count(command => command.Contains("HashTime=", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task The_finish_label_comes_from_its_template()
    {
        var result = await Run(new FakeLynx(Results, [Camera2]), Settings() with { FinishLabel = "{place}. {last}  {time}" });

        Assert.Equal(["1. DEROME  2:47.652"], result.Cameras[0].NotInImage);
    }

    [Fact]
    public async Task Writes_one_image_per_camera_to_the_output_folder()
    {
        var result = await Run(new FakeLynx(Results, [Camera1, Camera2]));

        Assert.Equal([Path.Combine(Output, "38D-cam1.jpg"), Path.Combine(Output, "38D-cam2.jpg")], result.Files);
        Assert.All(result.Files, file => Assert.NotNull(SKBitmap.Decode(file)));
        Assert.Empty(Directory.EnumerateFiles(Output, "*.tmp"));
    }

    private async Task<(FakeLynx Lynx, ExportResult Result)> RunMerged(params string[] lifFiles)
    {
        var eventFile = Path.Combine(Events, "Final (10CD-1-1).evn");
        File.WriteAllText(eventFile, "event");
        var races = lifFiles.Select(file => LifFile.Parse(file, File.ReadAllText(Path.Combine(Results, file)))).ToList();
        var source = Assert.Single(EventRaces.Match(races, [eventFile], () => "10CD,,,Final\r\n,12,1\r\n,16,2\r\n,44,3\r\n"));
        var lynx = new FakeLynx(Results, [Camera2]);
        return (lynx, await Export(lynx).RunAsync(source, Settings(), cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Camera 2 starts at 2:47.700: the skaters before it are listed by their labels.</summary>
    [Fact]
    public async Task The_files_of_an_unmerged_race_give_one_image_and_the_labels_of_the_second_race_have_its_number()
    {
        // Both races have a lane 1: an unmerge gives each skater the lane of their own race.
        File.WriteAllText(Path.Combine(Results, "10C-1-01.lif"), "10C,1,1,Final\r\n1,16,2,A,A,,2:47.100\r\n2,12,1,B,B,,2:47.800\r\n");
        File.WriteAllText(Path.Combine(Results, "10D-1-01.lif"), "10D,1,1,Final\r\n1,44,1,C,C,,2:47.200\r\n");

        var (lynx, result) = await RunMerged("10C-1-01.lif", "10D-1-01.lif");

        Assert.Equal([Path.Combine(Output, "10CD-cam1.jpg")], result.Files);
        Assert.Single(lynx.Commands, command => command.StartsWith("Command=EventOpen;", StringComparison.Ordinal) && command.Contains("(10CD-1-1).evn", StringComparison.Ordinal));
        Assert.Equal(["L2  2:47.100", "10D  L1  2:47.200"], result.Cameras[0].NotInImage);
        Assert.Equal(1, result.Cameras[0].Drawn);
    }

    [Fact]
    public async Task A_race_that_is_still_merged_has_the_number_of_the_second_race_on_its_label_too()
    {
        File.WriteAllText(Path.Combine(Results, "10CD-1-01.lif"), "10CD,1,1,Final\r\n1,16,2,A,A,,2:47.100\r\n2,44,3,C,C,,2:47.200\r\n3,12,1,B,B,,2:47.800\r\n");

        var (_, result) = await RunMerged("10CD-1-01.lif");

        Assert.Equal([Path.Combine(Output, "10CD-cam1.jpg")], result.Files);
        Assert.Equal(["L2  2:47.100", "10D  L3  2:47.200"], result.Cameras[0].NotInImage);
    }

    [Fact]
    public async Task Opens_the_event_where_it_is_and_leaves_the_race_files_alone()
    {
        var before = Directory.EnumerateFiles(_root.Path, "*", SearchOption.AllDirectories).Where(file => !file.StartsWith(Output, StringComparison.Ordinal) && !file.StartsWith(Logs, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal).ToList();

        await Run(new FakeLynx(Results, [Camera1]));

        var after = Directory.EnumerateFiles(_root.Path, "*", SearchOption.AllDirectories).Where(file => !file.StartsWith(Output, StringComparison.Ordinal) && !file.StartsWith(Logs, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal).ToList();
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task Sends_the_commands_in_order()
    {
        var lynx = new FakeLynx(Results, [Camera1]);

        await Run(lynx);

        Assert.Equal(
            [
                // The path as it is, without quotes: FinishLynx reads quotes as part of the name.
                $"Command=EventOpen;File={EventPath};",
                "Command=ImageGetInfo;Window=1;Options=4;",
                "Command=ImageGetInfo;Window=2;Options=4;",
                "Command=ImageDraw;Window=1;Zoom=100%;",
                "Command=ImageGetInfo;Window=1;Options=;",
                "Command=ImageDraw;Window=1;HashTime=2:47.6520;",
                "Command=ImageGetInfo;Window=1;Options=96;",
                "Command=ImageDraw;Window=1;HashTime=2:47.9000;",
                "Command=ImageGetInfo;Window=1;Options=96;",
                // A name only: FinishLynx writes it to its output folder and replies Error for a path.
                "Command=ImageExport;Window=1;Area=0a,0a,-1a,-1a;File=stilllynx-38D-20261217-101500-cam1;",
            ],
            lynx.Commands);
        Assert.True(lynx.Disposed);
    }

    [Fact]
    public async Task A_time_outside_a_camera_image_gets_no_line_on_that_camera()
    {
        var result = await Run(new FakeLynx(Results, [Camera1, Camera2]));

        Assert.Equal((2, 0), (result.Cameras[0].Drawn, result.Cameras[0].NotInImage.Count));
        Assert.Equal(1, result.Cameras[1].Drawn);
        Assert.Equal(["L4  2:47.652"], result.Cameras[1].NotInImage);
    }

    [Fact]
    public async Task A_time_in_a_capture_gap_is_approximate()
    {
        // The nearest frame is 30 ms after the time: more than two frames at 1000 fps.
        var gap = Camera1 with { Column = time => ((int)Math.Round((time - TimeSpan.FromSeconds(166)).TotalMilliseconds) + 30, time + TimeSpan.FromMilliseconds(30)) };

        var result = await Run(new FakeLynx(Results, [gap]));

        Assert.Equal(["L4  2:47.652", "L1  2:47.900"], result.Cameras[0].Approximate);
    }

    [Fact]
    public async Task A_frame_within_two_frames_of_the_time_is_exact()
    {
        var near = Camera1 with { Column = time => (1000, time + TimeSpan.FromMilliseconds(1.5)) };

        var result = await Run(new FakeLynx(Results, [near]));

        Assert.Empty(result.Cameras[0].Approximate);
    }

    [Fact]
    public async Task An_event_that_finishlynx_does_not_open_stops_the_export_and_is_logged()
    {
        var e = await Assert.ThrowsAsync<ExportException>(() => Run(new FakeLynx(Results, [Camera1]) { FailOn = "Command=EventOpen;" }));

        Assert.Equal(ExportFailure.OpenEvent, e.Failure);
        Assert.Contains("Export stopped (OpenEvent)", File.ReadAllText(Path.Combine(Logs, "38D-20261217-101500.log")));
    }

    [Fact]
    public async Task No_log_is_written_when_the_setting_is_off()
    {
        await Assert.ThrowsAsync<ExportException>(() => Run(new FakeLynx(Results, [Camera1]) { FailOn = "Command=EventOpen;" }, Settings() with { LogFolder = null }));

        Assert.False(Directory.Exists(Logs));
    }

    [Fact]
    public async Task An_event_without_a_window_has_no_image()
    {
        var e = await Assert.ThrowsAsync<ExportException>(() => Run(new FakeLynx(Results, [])));

        Assert.Equal(ExportFailure.NoImage, e.Failure);
    }

    [Fact]
    public async Task An_export_that_writes_no_file_names_the_camera()
    {
        var e = await Assert.ThrowsAsync<ExportException>(() => Run(new FakeLynx(Results, [Camera1]) { WritesNoImage = true }));

        Assert.Equal((ExportFailure.ExportImage, 1), (e.Failure, e.Window));
    }

    [Fact]
    public async Task The_exported_images_are_deleted_from_the_finishlynx_output_folder()
    {
        File.WriteAllText(Path.Combine(Results, "other.jpg"), "not ours");

        await Run(new FakeLynx(Results, [Camera1, Camera2]));

        Assert.Equal(["38D-1-01.lif", "other.jpg"], Directory.EnumerateFiles(Results).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_failed_export_deletes_its_images_from_the_finishlynx_output_folder_too()
    {
        await Assert.ThrowsAsync<ExportException>(() => Run(new FakeLynx(Results, [Camera1]) { ExtraWidth = 5 }));

        Assert.Empty(Directory.EnumerateFiles(Results, "*.jpg"));
    }

    [Fact]
    public async Task An_exported_image_of_another_size_stops_the_export()
    {
        var e = await Assert.ThrowsAsync<ExportException>(() => Run(new FakeLynx(Results, [Camera1]) { ExtraWidth = 5 }));

        Assert.Equal(ExportFailure.ExportImage, e.Failure);
        Assert.Contains("2005", e.Detail);
    }

    [Fact]
    public async Task A_camera_command_that_fails_names_the_camera()
    {
        var e = await Assert.ThrowsAsync<ExportException>(() => Run(new FakeLynx(Results, [Camera1, Camera2]) { FailOn = "Command=ImageDraw;Window=2;Zoom" }));

        Assert.Equal((ExportFailure.Camera, 2), (e.Failure, e.Window));
    }

    [Fact]
    public async Task No_connection_is_a_connect_failure()
    {
        var export = new FinishImageExport((_, _, _) => throw new SocketException((int)SocketError.ConnectionRefused), () => Now);

        var e = await Assert.ThrowsAsync<ExportException>(() =>
            export.RunAsync(Race38D, Settings(), cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(ExportFailure.Connect, e.Failure);
    }

    [Fact]
    public async Task A_missing_event_file_stops_the_export_before_finishlynx()
    {
        File.Delete(EventPath);
        var lynx = new FakeLynx(Results, [Camera1]);

        var e = await Assert.ThrowsAsync<ExportException>(() => Run(lynx));

        Assert.Equal(ExportFailure.ReadResults, e.Failure);
        Assert.Empty(lynx.Commands);
    }

    [Fact]
    public async Task A_missing_lif_file_is_a_read_failure()
    {
        File.Delete(LifPath);

        var e = await Assert.ThrowsAsync<ExportException>(() => Run(new FakeLynx(Results, [Camera1])));

        Assert.Equal(ExportFailure.ReadResults, e.Failure);
    }

    [Fact]
    public async Task The_lif_is_read_while_finishlynx_has_it_open_for_writing()
    {
        await using var writer = new FileStream(LifPath, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);

        var result = await Run(new FakeLynx(Results, [Camera1]));

        Assert.Equal(2, result.Cameras[0].Drawn);
    }

    [Fact]
    public async Task A_second_export_replaces_the_images()
    {
        await Run(new FakeLynx(Results, [Camera1]));
        File.WriteAllText(Path.Combine(Output, "38D-cam1.jpg"), "old");

        await new FinishImageExport((_, _, _) => Task.FromResult<ILynxRemote>(new FakeLynx(Results, [Camera1])), () => Now.AddMinutes(1))
            .RunAsync(Race38D, Settings(), cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotNull(SKBitmap.Decode(Path.Combine(Output, "38D-cam1.jpg")));
    }

    [Fact]
    public async Task Two_exports_in_the_same_second_get_their_own_logs()
    {
        await Run(new FakeLynx(Results, [Camera1]));
        var lynx = new FakeLynx(Results, [Camera1]);
        await Run(lynx);

        Assert.True(File.Exists(Path.Combine(Logs, "38D-20261217-101500.log")));
        Assert.True(File.Exists(Path.Combine(Logs, "38D-20261217-101500-2.log")));
        Assert.EndsWith("File=stilllynx-38D-20261217-101500-2-cam1;", lynx.Commands[^1]);
    }

    [Fact]
    public async Task Reports_each_step()
    {
        var steps = new List<ExportProgress>();

        await Export(new FakeLynx(Results, [Camera1, Camera2])).RunAsync(Race38D, Settings(), new SyncProgress(steps.Add), TestContext.Current.CancellationToken);

        Assert.Equal(
            [
                new ExportProgress(ExportStage.ReadingResults, "38D"),
                new ExportProgress(ExportStage.Connecting, "38D"),
                new ExportProgress(ExportStage.OpeningEvent, "38D"),
                new ExportProgress(ExportStage.FindingCameras, "38D"),
                new ExportProgress(ExportStage.Camera, "38D", 1, 2),
                new ExportProgress(ExportStage.Camera, "38D", 2, 2),
            ],
            steps);
    }

    /// <summary>Progress that reports at once on the same thread. Reason: <see cref="Progress{T}"/> posts later.</summary>
    private sealed class SyncProgress(Action<ExportProgress> report) : IProgress<ExportProgress>
    {
        public void Report(ExportProgress value) => report(value);
    }
}
