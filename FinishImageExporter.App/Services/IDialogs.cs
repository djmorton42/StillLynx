namespace FinishImageExporter.App.Services;

/// <summary>The windows and system dialogs the view model opens. Tests give a fake.</summary>
public interface IDialogs
{
    /// <returns>The selected folder, or null if the operator cancelled.</returns>
    /// <param name="title">The title of the dialog, in the selected language.</param>
    /// <param name="start">The folder to start in, or empty.</param>
    Task<string?> PickFolderAsync(string title, string start);

    /// <summary>Shows the Settings window until the operator closes it. Each change takes effect at once.</summary>
    Task ShowSettingsAsync(ViewModels.SettingsViewModel settings);

    /// <summary>Opens a folder in Explorer or the Finder, or a file in its usual app.</summary>
    void Open(string path);
}
