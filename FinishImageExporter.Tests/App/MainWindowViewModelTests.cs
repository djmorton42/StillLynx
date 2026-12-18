using FinishImageExporter.App.Localization;
using FinishImageExporter.App.Services;
using FinishImageExporter.App.ViewModels;
using FinishImageExporter.Core.Export;
using FinishImageExporter.Core.Lynx;
using FinishImageExporter.Tests.Export;

namespace FinishImageExporter.Tests.App;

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
                TemporaryFolder = Folder("tmp"),
            });
        }

        return new MainWindowViewModel(new Localizer(), _dialogs, store, export);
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

        viewModel.Settings.LineColourText = "#12345";
        Assert.NotNull(viewModel.Settings.LineColourError);
        Assert.Equal("#FFE000", viewModel.Settings.Preferences.LineColour);

        viewModel.Settings.ChooseLineColourCommand.Execute("#00E5FF");
        viewModel.Settings.LineOutline = false;

        Assert.Null(viewModel.Settings.LineColourError);
        var saved = new UserPreferencesStore(Path.Combine(_root.Path, "prefs")).Load();
        Assert.Equal(("#00E5FF", false), (saved.LineColour, saved.LineOutline));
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
