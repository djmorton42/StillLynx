namespace StillLynx.App.Services;

/// <summary>
/// The app was called FinishImageExporter before it was renamed StillLynx (2026-12-21). At start, its preferences and logs move to the StillLynx folders once.
/// Reason: an operator who updates keeps their folders, colours, labels and logs.
/// </summary>
public static class EarlierName
{
    public const string Name = "FinishImageExporter";

    /// <summary>Moves the earlier preferences and logs to the new folders, if the new ones do not exist yet. Anything that fails stays where it is.</summary>
    public static void MoveData(string preferencesFolder, string logFolder)
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        MoveData(Path.Combine(appData, Name), preferencesFolder, Path.Combine(localAppData, Name, "logs"), logFolder);
    }

    /// <summary>The same, with the earlier folders given. Tests give their own.</summary>
    public static void MoveData(string oldPreferencesFolder, string preferencesFolder, string oldLogFolder, string logFolder)
    {
        try
        {
            var oldPreferences = Path.Combine(oldPreferencesFolder, "preferences.json");
            var preferences = Path.Combine(preferencesFolder, "preferences.json");
            if (File.Exists(oldPreferences) && !File.Exists(preferences))
            {
                Directory.CreateDirectory(preferencesFolder);
                File.Copy(oldPreferences, preferences);
            }

            if (Directory.Exists(oldLogFolder) && !Directory.Exists(logFolder))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(logFolder)!);
                Directory.Move(oldLogFolder, logFolder);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The app starts with the defaults; the earlier data stays for a later start.
        }
    }
}
