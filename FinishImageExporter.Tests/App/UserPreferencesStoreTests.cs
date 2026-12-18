using FinishImageExporter.App.Services;

namespace FinishImageExporter.Tests.App;

public class UserPreferencesStoreTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Saved_preferences_are_loaded_again()
    {
        var store = new UserPreferencesStore(_folder.Path);
        store.Load();
        store.Save(new UserPreferences { ResultsFolder = "R", LynxPort = 7002, CropToFinish = false, Margin = 50, Language = "fr" });

        var loaded = new UserPreferencesStore(_folder.Path).Load();

        Assert.Equal(("R", 7002, false, 50, "fr"), (loaded.ResultsFolder, loaded.LynxPort, loaded.CropToFinish, loaded.Margin, loaded.Language));
    }

    [Fact]
    public void A_damaged_file_gives_the_defaults()
    {
        File.WriteAllText(Path.Combine(_folder.Path, "preferences.json"), "{ not json");

        var loaded = new UserPreferencesStore(_folder.Path).Load();

        Assert.Equal(("127.0.0.1", 7001, true, 300), (loaded.LynxHost, loaded.LynxPort, loaded.CropToFinish, loaded.Margin));
    }
}
