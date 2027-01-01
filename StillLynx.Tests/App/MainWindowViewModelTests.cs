using StillLynx.App.Localization;
using StillLynx.App.Services;
using StillLynx.App.ViewModels;
using StillLynx.Core.Export;
using StillLynx.Core.Lynx;
using StillLynx.Tests.Export;

namespace StillLynx.Tests.App;

public class MainWindowViewModelTests : IDisposable
{
    private readonly TempFolder _root = new();
    private readonly FakeDialogs _dialogs = new();

    public void Dispose() => _root.Dispose();

    private string Folder(string name) => Directory.CreateDirectory(Path.Combine(_root.Path, name)).FullName;

    private MainWindowViewModel NewViewModel(Func<UserPreferences, FinishImageExport>? export = null, bool setFolders = true)
    {
        var store = new UserPreferencesStore(Folder("prefs"));
        if (setFolders)
        {
            store.Save(new UserPreferences
            {
                ResultsFolder = Folder("lynx"),
                EventsFolder = Folder("lynx"),
                OutputFolder = Folder("out"),
            });
        }

        return new MainWindowViewModel(new Localizer(), _dialogs, store, export) { LogFolder = Path.Combine(_root.Path, "logs") };
    }

    /// <summary>A race file written a minute ago, so the scanner reads it at once.</summary>
    private void WriteRace(string fileName, string text)
    {
        var path = Path.Combine(Folder("lynx"), fileName);
        File.WriteAllText(path, text);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(-1));
    }

    [Fact]
    public void Folders_that_are_not_set_show_a_warning_and_export_is_off()
    {
        var viewModel = NewViewModel(setFolders: false);

        Assert.Equal("The results folder is not set.", viewModel.FolderWarning);
        Assert.False(viewModel.ExportCommand.CanExecute(null));
    }

    [Fact]
    public async Task Lists_the_races_with_their_event_files_and_exports_the_selected_one()
    {
        WriteRace("38D-1-01.lif", "38D,1,1,\"M 1000 Semi\",,,,,,,\r\n1,28,4,DEROME,Emily,Longueuil,2:47.652,,2:47.652\r\n");
        WriteRace("38C-1-01.lif", "38C,1,1,\"M 1000 Semi\",,,,,,,\r\n");
        File.WriteAllText(Path.Combine(Folder("lynx"), "M 1000 Semi 38D (38D-1-1).evn"), "event");
        File.WriteAllText(Path.Combine(Folder("lynx"), "M 1000 Semi 38D (38D-1-1).i01"), "image");
        var lynx = new FakeLynx(Folder("lynx"), [FakeWindow.Linear(2000, 32, 1000, TimeSpan.FromSeconds(166))]);
        var viewModel = NewViewModel(_ => new FinishImageExport((_, _, _) => Task.FromResult<Core.RemoteControl.ILynxRemote>(lynx)));

        await viewModel.RefreshAsync();

        Assert.Equal(["38C", "38D"], viewModel.Races.Select(row => row.RaceNumber));
        Assert.Equal([EventFileStatus.NotFound, EventFileStatus.Found], viewModel.Races.Select(row => row.EventFile.Status));
        Assert.Equal([0, 1], viewModel.Races.Select(row => row.Finishers));

        viewModel.SelectedRace = viewModel.Races[0];
        Assert.False(viewModel.ExportCommand.CanExecute(null));

        viewModel.SelectedRace = viewModel.Races[1];
        Assert.True(viewModel.ExportCommand.CanExecute(null));
        await viewModel.ExportCommand.ExecuteAsync(null);

        Assert.Equal(MessageKind.Success, viewModel.MessageKind);
        Assert.True(viewModel.MessageHasFolder);
        Assert.True(File.Exists(Path.Combine(Folder("out"), "38D-cam1.jpg")));
        Assert.NotNull(viewModel.Races[1].LastExport);
        Assert.Same(viewModel.Races[1], viewModel.SelectedRace);

        // The new image is shown.
        Assert.Equal(1, viewModel.DetailTab);
        Assert.Equal(Path.Combine(Folder("out"), "38D-cam1.jpg"), viewModel.SelectedImage?.Path);
        viewModel.OpenImageCommand.Execute(null);
        Assert.Equal([viewModel.SelectedImage!.Path], _dialogs.Opened);
    }

    [Fact]
    public async Task Each_race_lists_its_images_in_camera_order_and_the_camera_stays_when_the_race_changes()
    {
        WriteRace("38D-1-01.lif", "38D,1,1,Semi\r\n");
        WriteRace("38C-1-01.lif", "38C,1,1,Semi\r\n");
        WriteRace("40A-1-01.lif", "40A,1,1,Semi\r\n");
        foreach (var name in new[] { "38D-cam2.jpg", "38D-cam1.jpg", "38D-cam10.jpg", "38C-cam1.jpg", "38C-cam2.jpg", "38D-notes.jpg", "38D-camX.jpg" })
        {
            File.WriteAllText(Path.Combine(Folder("out"), name), "jpeg");
        }

        var viewModel = NewViewModel();
        await viewModel.RefreshAsync();

        Assert.Equal([1, 2, 10], viewModel.Races.Single(row => row.RaceNumber == "38D").Images.Select(image => image.Camera));
        Assert.Empty(viewModel.Races.Single(row => row.RaceNumber == "40A").Images);

        viewModel.SelectedRace = viewModel.Races.Single(row => row.RaceNumber == "38D");
        Assert.Equal(1, viewModel.SelectedImage?.Camera);
        viewModel.SelectedImage = viewModel.SelectedRace.Images[1];

        viewModel.SelectedRace = viewModel.Races.Single(row => row.RaceNumber == "38C");
        Assert.Equal((2, "38C-cam2.jpg"), (viewModel.SelectedImage?.Camera, Path.GetFileName(viewModel.SelectedImage?.Path)));

        viewModel.SelectedRace = viewModel.Races.Single(row => row.RaceNumber == "40A");
        Assert.Null(viewModel.SelectedImage);
        Assert.False(viewModel.OpenImageCommand.CanExecute(null));
    }

    [Fact]
    public async Task A_new_image_of_the_selected_race_replaces_the_shown_one()
    {
        WriteRace("38D-1-01.lif", "38D,1,1,Semi\r\n");
        var image = Path.Combine(Folder("out"), "38D-cam1.jpg");
        File.WriteAllText(image, "jpeg");
        File.SetLastWriteTime(image, DateTime.Now.AddMinutes(-5));
        var viewModel = NewViewModel();
        await viewModel.RefreshAsync();
        viewModel.SelectedRace = viewModel.Races.Single();
        var shown = viewModel.SelectedImage;

        await viewModel.RefreshAsync();
        Assert.Same(shown, viewModel.SelectedImage);

        File.SetLastWriteTime(image, DateTime.Now);
        await viewModel.RefreshAsync();
        Assert.NotSame(shown, viewModel.SelectedImage);
        Assert.Equal(image, viewModel.SelectedImage?.Path);
    }

    [Fact]
    public async Task A_failed_export_shows_its_log_and_each_race_lists_its_own_logs()
    {
        WriteRace("38D-1-01.lif", "38D,1,1,Semi\r\n1,28,4,A,B,C,2:46.500,,\r\n");
        WriteRace("38C-1-01.lif", "38C,1,1,Semi\r\n");
        File.WriteAllText(Path.Combine(Folder("lynx"), "Semi (38D-1-1).evn"), "event");
        var lynx = new FakeLynx(Folder("lynx"), [FakeWindow.Linear(2000, 32, 1000, TimeSpan.FromSeconds(166))]) { FailOn = "Command=EventOpen;" };
        var viewModel = NewViewModel(_ => new FinishImageExport((_, _, _) => Task.FromResult<Core.RemoteControl.ILynxRemote>(lynx)));
        await viewModel.RefreshAsync();
        viewModel.SelectedRace = viewModel.Races.Single(row => row.RaceNumber == "38D");

        await viewModel.ExportCommand.ExecuteAsync(null);

        Assert.Equal(2, viewModel.DetailTab);
        Assert.Single(viewModel.SelectedRace.Logs);
        Assert.Same(viewModel.SelectedRace.Logs[0], viewModel.SelectedLog);
        Assert.Contains("Export stopped (OpenEvent)", viewModel.LogText);
        Assert.Contains("The Log tab shows", viewModel.Message);

        viewModel.SelectedRace = viewModel.Races.Single(row => row.RaceNumber == "38C");
        Assert.Null(viewModel.SelectedLog);
        Assert.Equal("", viewModel.LogText);
    }

    [Fact]
    public async Task A_failed_export_says_which_step_failed_in_the_selected_language()
    {
        WriteRace("38D-1-01.lif", "38D,1,1,Semi\r\n1,28,4,A,B,C,2:47.652,,\r\n");
        File.WriteAllText(Path.Combine(Folder("lynx"), "Semi (38D-1-1).evn"), "event");
        var viewModel = NewViewModel(_ => new FinishImageExport((_, _, _) => throw new TimeoutException("No connection.")));
        viewModel.SetLanguageCommand.Execute("fr");
        await viewModel.RefreshAsync();
        viewModel.SelectedRace = viewModel.Races.Single();

        await viewModel.ExportCommand.ExecuteAsync(null);

        Assert.Equal(MessageKind.Error, viewModel.MessageKind);
        Assert.StartsWith("Impossible de se connecter à FinishLynx à 127.0.0.1:7001.", viewModel.Message);
    }

    [Fact]
    public async Task A_race_file_that_is_deleted_leaves_the_list()
    {
        WriteRace("1A-1-01.lif", "1A,1,1,A\r\n");
        var viewModel = NewViewModel();
        await viewModel.RefreshAsync();
        viewModel.SelectedRace = viewModel.Races.Single();

        File.Delete(Path.Combine(Folder("lynx"), "1A-1-01.lif"));
        await viewModel.RefreshAsync();

        Assert.Empty(viewModel.Races);
        Assert.Null(viewModel.SelectedRace);
    }

    [Fact]
    public void A_line_colour_is_saved_only_when_it_is_a_colour()
    {
        var viewModel = NewViewModel();

        viewModel.Settings.FinishColour.Text = "#12345";
        Assert.NotNull(viewModel.Settings.FinishColour.Error);
        Assert.Equal("#FFE000", viewModel.Settings.Preferences.LineColour);

        viewModel.Settings.FinishColour.ChooseCommand.Execute("#00E5FF");
        viewModel.Settings.SplitColour.Text = "ff2020";
        viewModel.Settings.LineOutline = false;
        viewModel.Settings.SplitDashed = true;

        Assert.Null(viewModel.Settings.FinishColour.Error);
        var saved = new UserPreferencesStore(Path.Combine(_root.Path, "prefs")).Load();
        Assert.Equal(("#00E5FF", "#FF2020", false, true, false, true), (saved.LineColour, saved.SplitColour, saved.LineOutline, saved.SplitOutline, saved.FinishDashed, saved.SplitDashed));
    }

    [Fact]
    public void The_legend_texts_default_to_the_language_and_can_be_changed_emptied_and_reset()
    {
        var viewModel = NewViewModel();

        Assert.Equal(("Finish", "Last split"), (viewModel.Settings.FinishLegend, viewModel.Settings.SplitLegend));
        viewModel.Settings.FinishLegend = "Photo finish";
        viewModel.Settings.SplitLegend = "";
        var saved = new UserPreferencesStore(Path.Combine(_root.Path, "prefs")).Load();
        Assert.Equal(("Photo finish", ""), (saved.FinishLegend, saved.SplitLegend));

        viewModel.Settings.ResetLabelsCommand.Execute(null);

        Assert.Equal(("Finish", "Last split"), (viewModel.Settings.FinishLegend, viewModel.Settings.SplitLegend));
        Assert.Null(new UserPreferencesStore(Path.Combine(_root.Path, "prefs")).Load().FinishLegend);
    }

    [Fact]
    public void The_label_templates_are_saved_and_previewed_with_a_sample_result()
    {
        var viewModel = NewViewModel();

        viewModel.Settings.FinishLabel = "{place}. {last}  {time}";
        viewModel.Settings.SplitLabel = "{skater} split {split} ({lap})";

        Assert.Equal("Example: 1. WANG  1:45.121", viewModel.Settings.FinishLabelPreview);
        Assert.Equal("Example: L4 split 1:45.119 (10.310)", viewModel.Settings.SplitLabelPreview);
        var saved = new UserPreferencesStore(Path.Combine(_root.Path, "prefs")).Load();
        Assert.Equal(("{place}. {last}  {time}", "{skater} split {split} ({lap})"), (saved.FinishLabel, saved.SplitLabel));

        viewModel.Settings.ResetLabelsCommand.Execute(null);
        Assert.Equal(("{skater}  {time}", "{skater}  {split}"), (viewModel.Settings.FinishLabel, viewModel.Settings.SplitLabel));
    }

    private (MainWindowViewModel ViewModel, FakeLynx Lynx) AutoExportSetup()
    {
        WriteRace("38D-1-01.lif", "38D,1,1,Semi\r\n1,28,4,A,B,C,2:46.500,,\r\n");
        WriteRace("38C-1-01.lif", "38C,1,1,Semi\r\n1,28,4,A,B,C,2:46.500,,\r\n");
        WriteRace("38B-1-01.lif", "38B,1,1,Semi\r\n");
        File.WriteAllText(Path.Combine(Folder("lynx"), "Semi (38D-1-1).evn"), "event");
        File.WriteAllText(Path.Combine(Folder("lynx"), "Semi (38B-1-1).evn"), "event");
        var lynx = new FakeLynx(Folder("lynx"), [FakeWindow.Linear(2000, 32, 1000, TimeSpan.FromSeconds(166))]);
        return (NewViewModel(_ => new FinishImageExport((_, _, _) => Task.FromResult<Core.RemoteControl.ILynxRemote>(lynx))), lynx);
    }

    private int EventOpens(FakeLynx lynx) => lynx.Commands.Count(command => command.StartsWith("Command=EventOpen;", StringComparison.Ordinal));

    [Fact]
    public async Task Auto_export_is_off_at_start_and_exports_nothing_then()
    {
        var (viewModel, lynx) = AutoExportSetup();

        await viewModel.RefreshAsync();

        Assert.False(viewModel.AutoExport);
        Assert.Equal(0, EventOpens(lynx));
    }

    [Fact]
    public async Task Auto_export_exports_each_race_with_an_event_file_and_a_finisher_once_until_its_lif_changes()
    {
        var (viewModel, lynx) = AutoExportSetup();
        await viewModel.RefreshAsync();

        viewModel.AutoExport = true;
        await viewModel.RefreshAsync();

        // 38D only: 38C has no event file, 38B no finisher.
        Assert.Equal(1, EventOpens(lynx));
        Assert.True(File.Exists(Path.Combine(Folder("out"), "38D-cam1.jpg")));
        Assert.StartsWith("Race 38D exported automatically", viewModel.Message);
        Assert.Null(viewModel.SelectedRace);

        await viewModel.RefreshAsync();
        Assert.Equal(1, EventOpens(lynx));

        // A new version of the .lif, newer than the image: exported again once it has settled (unchanged for 2 s).
        // The image: after the first .lif (1 min ago), before the new one (30 s ago).
        File.SetLastWriteTimeUtc(Path.Combine(Folder("out"), "38D-cam1.jpg"), DateTime.UtcNow.AddSeconds(-45));
        var lif = Path.Combine(Folder("lynx"), "38D-1-01.lif");
        File.WriteAllText(lif, "38D,1,1,Semi\r\n1,28,4,A,B,C,2:46.600,,\r\n");
        File.SetLastWriteTimeUtc(lif, DateTime.UtcNow.AddSeconds(-30));
        await viewModel.RefreshAsync();
        Assert.Equal(1, EventOpens(lynx));
        await Task.Delay(TimeSpan.FromSeconds(2.2), TestContext.Current.CancellationToken);
        await viewModel.RefreshAsync();
        Assert.Equal(2, EventOpens(lynx));
    }

    [Fact]
    public async Task A_failed_auto_export_is_tried_again_only_when_the_lif_changes()
    {
        var (viewModel, lynx) = AutoExportSetup();
        lynx.FailOn = "Command=EventOpen;";
        viewModel.AutoExport = true;
        await viewModel.RefreshAsync();
        await viewModel.RefreshAsync();

        Assert.Equal(1, EventOpens(lynx));
        Assert.Equal(MessageKind.Error, viewModel.MessageKind);
        Assert.StartsWith("Automatic export of race 38D failed", viewModel.Message);

        // The same .lif written again is no change; a new result is.
        lynx.FailOn = null;
        var lif = Path.Combine(Folder("lynx"), "38D-1-01.lif");
        File.SetLastWriteTimeUtc(lif, DateTime.UtcNow.AddSeconds(-40));
        await viewModel.RefreshAsync();
        await Task.Delay(TimeSpan.FromSeconds(2.2), TestContext.Current.CancellationToken);
        await viewModel.RefreshAsync();
        Assert.Equal(1, EventOpens(lynx));

        File.WriteAllText(lif, "38D,1,1,Semi\r\n1,28,4,A,B,C,2:46.600,,\r\n");
        File.SetLastWriteTimeUtc(lif, DateTime.UtcNow.AddSeconds(-30));
        await viewModel.RefreshAsync();
        await Task.Delay(TimeSpan.FromSeconds(2.2), TestContext.Current.CancellationToken);
        await viewModel.RefreshAsync();
        Assert.Equal(2, EventOpens(lynx));
        Assert.True(File.Exists(Path.Combine(Folder("out"), "38D-cam1.jpg")));
    }

    [Fact]
    public async Task An_unmerged_race_is_one_row_and_auto_export_makes_one_image_when_both_files_are_there()
    {
        WriteRace("10C-1-01.lif", "10C,1,1,Final\r\n1,16,2,A,B,C,2:46.500,,\r\n2,12,1,A,B,C,2:46.700,,\r\n");
        File.WriteAllText(Path.Combine(Folder("lynx"), "Final (10CD-1-1).evn"), "event");
        var lynx = new FakeLynx(Folder("lynx"), [FakeWindow.Linear(2000, 32, 1000, TimeSpan.FromSeconds(166))]);
        var viewModel = NewViewModel(_ => new FinishImageExport((_, _, _) => Task.FromResult<Core.RemoteControl.ILynxRemote>(lynx)));
        viewModel.AutoExport = true;
        await viewModel.RefreshAsync();

        var row = viewModel.Races.Single();
        Assert.Equal(("10CD", "No .lif for 10D", true), (row.RaceNumber, row.EventFileText, row.HasFileProblem));
        Assert.Equal(0, EventOpens(lynx));

        WriteRace("10D-1-01.lif", "10D,1,1,Final\r\n1,44,1,A,B,C,2:46.600,,\r\n");
        await viewModel.RefreshAsync();

        Assert.Same(row, viewModel.Races.Single());
        Assert.Equal((3, "Found"), (row.Finishers, row.EventFileText));
        Assert.Equal(1, EventOpens(lynx));
        Assert.Equal(["10CD-cam1.jpg"], Directory.EnumerateFiles(Folder("out")).Select(Path.GetFileName));
        Assert.Equal(MessageKind.Success, viewModel.MessageKind);
        viewModel.SelectedRace = row;
        Assert.True(viewModel.ShowResultRaces);
        Assert.Equal(["10C", "10C", "10D"], row.Results.Select(result => result.Race));

        await viewModel.RefreshAsync();
        Assert.Equal(1, EventOpens(lynx));
    }

    [Fact]
    public async Task A_merged_race_that_is_not_in_Lynx_evt_is_exported_with_a_warning()
    {
        WriteRace("10CD-1-01.lif", "10CD,1,1,Final\r\n1,16,2,A,B,C,2:46.500,,\r\n2,44,3,A,B,C,2:46.700,,\r\n");
        File.WriteAllText(Path.Combine(Folder("lynx"), "Final (10CD-1-1).evn"), "event");
        var lynx = new FakeLynx(Folder("lynx"), [FakeWindow.Linear(2000, 32, 1000, TimeSpan.FromSeconds(166))]);
        var viewModel = NewViewModel(_ => new FinishImageExport((_, _, _) => Task.FromResult<Core.RemoteControl.ILynxRemote>(lynx)));
        await viewModel.RefreshAsync();
        viewModel.SelectedRace = viewModel.Races.Single();
        await viewModel.ExportCommand.ExecuteAsync(null);

        Assert.Equal(MessageKind.Warning, viewModel.MessageKind);
        Assert.Contains("10CD is a merged race", viewModel.Message);

        File.WriteAllText(Path.Combine(Folder("lynx"), "Lynx.evt"), "10CD,,,Final\r\n,16,2\r\n,44,3\r\n");
        await viewModel.RefreshAsync();
        await viewModel.ExportCommand.ExecuteAsync(null);

        Assert.Equal(MessageKind.Success, viewModel.MessageKind);
        Assert.Equal(["10C", "10D"], viewModel.SelectedRace!.Results.Select(result => result.Race));
    }

    [Fact]
    public void A_port_that_is_not_a_number_is_not_saved()
    {
        var viewModel = NewViewModel();

        viewModel.Settings.PortText = "abc";

        Assert.Equal("The port is a number from 1 to 65535.", viewModel.Settings.PortError);
        Assert.Equal(7001, viewModel.Settings.Preferences.LynxPort);

        viewModel.Settings.PortText = "7002";

        Assert.Null(viewModel.Settings.PortError);
        Assert.Equal(7002, new UserPreferencesStore(Path.Combine(_root.Path, "prefs")).Load().LynxPort);
    }
}
