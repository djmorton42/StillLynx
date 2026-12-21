using StillLynx.App.Services;

namespace StillLynx.Tests.App;

public class EarlierNameTests : IDisposable
{
    private readonly TempFolder _root = new();

    public void Dispose() => _root.Dispose();

    private string In(string name) => Path.Combine(_root.Path, name);

    [Fact]
    public void Preferences_and_logs_move_to_the_new_folders()
    {
        Directory.CreateDirectory(In("old"));
        File.WriteAllText(Path.Combine(In("old"), "preferences.json"), "{}");
        Directory.CreateDirectory(In("oldlogs"));
        File.WriteAllText(Path.Combine(In("oldlogs"), "38D-20261217-101500.log"), "log");

        EarlierName.MoveData(In("old"), In("new"), In("oldlogs"), Path.Combine(In("newdata"), "logs"));

        Assert.Equal("{}", File.ReadAllText(Path.Combine(In("new"), "preferences.json")));
        Assert.True(File.Exists(Path.Combine(In("newdata"), "logs", "38D-20261217-101500.log")));
    }

    [Fact]
    public void Existing_new_preferences_are_kept()
    {
        Directory.CreateDirectory(In("old"));
        File.WriteAllText(Path.Combine(In("old"), "preferences.json"), "old");
        Directory.CreateDirectory(In("new"));
        File.WriteAllText(Path.Combine(In("new"), "preferences.json"), "new");

        EarlierName.MoveData(In("old"), In("new"), In("oldlogs"), In("logs"));

        Assert.Equal("new", File.ReadAllText(Path.Combine(In("new"), "preferences.json")));
    }
}
