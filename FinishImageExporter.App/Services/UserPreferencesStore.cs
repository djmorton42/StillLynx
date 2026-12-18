using System.Text.Json;
using System.Text.Json.Serialization;

namespace FinishImageExporter.App.Services;

/// <summary>Reads and writes the user preferences file (<c>preferences.json</c>) in a folder.</summary>
public sealed class UserPreferencesStore(string folder)
{
    /// <summary>The FinishImageExporter folder in the user's application data folder.</summary>
    public static string DefaultFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FinishImageExporter");

    private readonly string _path = Path.Combine(folder, "preferences.json");

    /// <summary>True if the last <see cref="Load"/> could not read the file. Until a load works, <see cref="Save"/> writes nothing.</summary>
    private bool _loadFailed;

    /// <returns>The saved preferences, or the defaults if nothing is saved or the file is damaged or cannot be read.</returns>
    /// <remarks>
    /// A file that cannot be read (for example an antivirus has it locked) gives the defaults, and saves stop until a load works.
    /// Reason: a save writes all preferences, so a save of the defaults would replace the operator's preferences.
    /// </remarks>
    public UserPreferences Load()
    {
        _loadFailed = false;
        if (!File.Exists(_path))
        {
            return new UserPreferences();
        }

        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(_path), PreferencesJsonContext.Default.UserPreferences) ?? new UserPreferences();
        }
        catch (JsonException)
        {
            return new UserPreferences();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _loadFailed = true;
            return new UserPreferences();
        }
    }

    /// <summary>Saves the preferences. If the file cannot be written, this save is lost; the next save tries again.</summary>
    /// <remarks>Reason: an antivirus or a synced folder can lock the file for a moment, and a failed save must not stop the app.</remarks>
    public void Save(UserPreferences preferences)
    {
        if (_loadFailed)
        {
            return;
        }

        try
        {
            SettingsFile.Write(_path, JsonSerializer.Serialize(preferences, PreferencesJsonContext.Default.UserPreferences));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The next save writes all preferences again.
        }
    }
}

/// <summary>JSON code made at build time. Reason: trimmed and native AOT builds have no reflection-based JSON.</summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(UserPreferences))]
internal sealed partial class PreferencesJsonContext : JsonSerializerContext;
