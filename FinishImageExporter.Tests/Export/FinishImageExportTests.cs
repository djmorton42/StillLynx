using System.Net.Sockets;
using FinishImageExporter.Core.Export;
using FinishImageExporter.Core.Render;
using FinishImageExporter.Core.RemoteControl;
using SkiaSharp;

namespace FinishImageExporter.Tests.Export;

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

    private string Temporary => Path.Combine(_root.Path, "tmp");

    private string Logs => Path.Combine(_root.Path, "logs");

    private string LifPath => Path.Combine(Results, "38D-1-01.lif");

    private string EventPath => Path.Combine(Events, EventName + ".evn");

    private string ExportFolder => Path.Combine(Temporary, "38D-20261217-101500");

    /// <summary>Camera 1: 2000 frames at 1000 fps from 2:46.000, so 2:47.652 is column 1652.</summary>
    private static FakeWindow Camera1 => FakeWindow.Linear(2000, 64, 1000, TimeSpan.FromSeconds(166));

    /// <summary>Camera 2: 1600 fps from 2:47.700, so the first skater (2:47.652) is not in its image.</summary>
    private static FakeWindow Camera2 => FakeWindow.Linear(1200, 48, 1600, TimeSpan.FromSeconds(167.7));

    private ExportSettings Settings(string forLynx = "") =>
        new(Output, Results, Temporary, forLynx, new RenderOptions(CropToFinish: true, Margin: 100)) { CopyRetryDelay = TimeSpan.Zero, LogFolder = Logs };

    private static FinishImageExport Export(ILynxRemote lynx, Action<string>? delete = null) =>
        new((_, _, _) => Task.FromResult(lynx), () => Now, delete);

    private Task<ExportResult> Run(ILynxRemote lynx, ExportSettings? settings = null, Action<string>? delete = null) =>
        Export(lynx, delete).RunAsync(LifPath, EventPath, "38D", settings ?? Settings(), cancellationToken: TestContext.Current.CancellationToken);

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

    [Fact]
    public async Task Copies_the_lif_the_event_and_its_images_to_a_new_temporary_folder()
    {
        var result = await Run(new FakeLynx(Results, [Camera1]));

        Assert.Equal(ExportFolder, result.ExportFolder);
        // The event and its images are named after the race. Reason: no spaces or parentheses in the path FinishLynx opens.
        string[] copied = ["38D-1-01.lif", "38D.evn", "38D.i01", "38D.i02"];
        Assert.All(copied, name => Assert.True(File.Exists(Path.Combine(ExportFolder, name)), name));
    }

    [Fact]
    public async Task Sends_the_commands_in_order()
    {
        var lynx = new FakeLynx(Results, [Camera1]);

        await Run(lynx);

        var copiedEvent = Path.Combine(ExportFolder, "38D.evn");
        Assert.Equal(
            [
                $"Command=EventOpen;File={copiedEvent};",
                "Command=ImageGetInfo;Window=1;Options=4;",
                "Command=ImageGetInfo;Window=2;Options=4;",
                "Command=ImageDraw;Window=1;Zoom=100%;",
                "Command=ImageGetInfo;Window=1;Options=;",
                "Command=ImageDraw;Window=1;HashTime=2:47.6520;",
                "Command=ImageGetInfo;Window=1;Options=96;",
                "Command=ImageDraw;Window=1;HashTime=2:47.9000;",
                "Command=ImageGetInfo;Window=1;Options=96;",
                // A name only: FinishLynx writes it to its output folder and replies Error for a path.
                "Command=ImageExport;Window=1;Area=0a,0a,-1a,-1a;File=fie-38D-20261217-101500-cam1;",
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
    public async Task Paths_go_to_finishlynx_as_it_sees_the_temporary_folder()
    {
        var lynxRoot = @"C:\Lynx\FinishImageTmp";
        var lynx = new FakeLynx(Results, [Camera1], toLocal: path => Path.Combine(Temporary, Path.Combine(path[(lynxRoot.Length + 1)..].Split('\\'))));

        await Run(lynx, Settings(forLynx: lynxRoot));

        Assert.Equal($"Command=EventOpen;File={lynxRoot}\\38D-20261217-101500\\38D.evn;", lynx.Commands[0]);
        Assert.EndsWith("File=fie-38D-20261217-101500-cam1;", lynx.Commands[^1]);
    }

    [Fact]
    public async Task An_event_that_finishlynx_does_not_open_stops_the_export_and_keeps_the_copy()
    {
        var e = await Assert.ThrowsAsync<ExportException>(() => Run(new FakeLynx(Results, [Camera1]) { FailOn = "Command=EventOpen;" }));

        Assert.Equal(ExportFailure.OpenEvent, e.Failure);
        Assert.Equal(ExportFolder, e.ExportFolder);
        Assert.True(Directory.Exists(ExportFolder));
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
    public async Task The_exported_image_is_moved_out_of_the_finishlynx_output_folder()
    {
        var result = await Run(new FakeLynx(Results, [Camera1, Camera2]));

        Assert.True(File.Exists(Path.Combine(result.ExportFolder, "cam1.jpg")));
        Assert.True(File.Exists(Path.Combine(result.ExportFolder, "cam2.jpg")));
        Assert.Empty(Directory.EnumerateFiles(Results, "*.jpg"));
    }

    [Fact]
    public async Task Images_that_a_repeated_command_writes_again_are_deleted_from_the_finishlynx_output_folder()
    {
        File.WriteAllText(Path.Combine(Results, "other.jpg"), "not ours");

        await Run(new FakeLynx(Results, [Camera1, Camera2]) { Repeats = true });

        Assert.Equal(["38D-1-01.lif", "other.jpg"], Directory.EnumerateFiles(Results).Select(Path.GetFileName).Order(StringComparer.Ordinal));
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
            export.RunAsync(LifPath, EventPath, "38D", Settings(), cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(ExportFailure.Connect, e.Failure);
    }

    [Fact]
    public async Task A_missing_event_file_is_a_copy_failure()
    {
        File.Delete(EventPath);

        var e = await Assert.ThrowsAsync<ExportException>(() => Run(new FakeLynx(Results, [Camera1])));

        Assert.Equal(ExportFailure.Copy, e.Failure);
    }

    [Fact]
    public async Task A_copy_retries_while_finishlynx_has_the_file_locked()
    {
        if (!OperatingSystem.IsWindows())
        {
            return; // Only Windows locks a file that another program has open.
        }

        await using (new FileStream(EventPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var e = await Assert.ThrowsAsync<ExportException>(() => Run(new FakeLynx(Results, [Camera1])));
            Assert.Equal(ExportFailure.Copy, e.Failure);
        }
    }

    [Fact]
    public async Task A_second_export_replaces_the_images_and_deletes_the_earlier_copy()
    {
        await Run(new FakeLynx(Results, [Camera1]));
        var earlier = Path.Combine(Temporary, "38D-20261217-101500");
        File.WriteAllText(Path.Combine(Output, "38D-cam1.jpg"), "old");

        var result = await new FinishImageExport((_, _, _) => Task.FromResult<ILynxRemote>(new FakeLynx(Results, [Camera1])), () => Now.AddMinutes(1))
            .RunAsync(LifPath, EventPath, "38D", Settings(), cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotNull(SKBitmap.Decode(Path.Combine(Output, "38D-cam1.jpg")));
        Assert.False(Directory.Exists(earlier));
        Assert.True(Directory.Exists(result.ExportFolder));
    }

    [Fact]
    public async Task Two_exports_in_the_same_second_get_their_own_folders()
    {
        var first = await Run(new FakeLynx(Results, [Camera1]), delete: _ => throw new IOException("locked"));
        var second = await Run(new FakeLynx(Results, [Camera1]), delete: _ => throw new IOException("locked"));

        Assert.Equal(ExportFolder + "-2", second.ExportFolder);
        Assert.True(Directory.Exists(first.ExportFolder));
    }

    [Fact]
    public async Task Reports_each_step()
    {
        var steps = new List<ExportProgress>();

        await Export(new FakeLynx(Results, [Camera1, Camera2])).RunAsync(LifPath, EventPath, "38D", Settings(), new SyncProgress(steps.Add), TestContext.Current.CancellationToken);

        Assert.Equal(
            [
                new ExportProgress(ExportStage.Copying, "38D"),
                new ExportProgress(ExportStage.Connecting, "38D"),
                new ExportProgress(ExportStage.OpeningEvent, "38D"),
                new ExportProgress(ExportStage.FindingCameras, "38D"),
                new ExportProgress(ExportStage.Camera, "38D", 1, 2),
                new ExportProgress(ExportStage.Camera, "38D", 2, 2),
                new ExportProgress(ExportStage.CleaningUp, "38D"),
            ],
            steps);
    }

    /// <summary>Progress that reports at once on the same thread. Reason: <see cref="Progress{T}"/> posts later.</summary>
    private sealed class SyncProgress(Action<ExportProgress> report) : IProgress<ExportProgress>
    {
        public void Report(ExportProgress value) => report(value);
    }
}
