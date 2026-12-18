using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace FinishImageExporter.App.Services;

/// <summary>The app's windows and the operating system's folder dialog.</summary>
public sealed class WindowDialogs(Window mainWindow) : IDialogs
{
    /// <summary>The window a dialog belongs to: the Settings window while it is open, else the main window. Reason: a dialog opened from Settings must show in front of it.</summary>
    private Window Owner => mainWindow.OwnedWindows.LastOrDefault(window => window.IsVisible) ?? mainWindow;

    public async Task ShowSettingsAsync(ViewModels.SettingsViewModel settings) =>
        await new Views.SettingsWindow { DataContext = settings }.ShowDialog(mainWindow);

    public async Task<string?> PickFolderAsync(string title, string start)
    {
        var options = new FolderPickerOpenOptions { Title = title, AllowMultiple = false };
        if (start.Length > 0 && Directory.Exists(start))
        {
            options.SuggestedStartLocation = await Owner.StorageProvider.TryGetFolderFromPathAsync(start);
        }

        var folders = await Owner.StorageProvider.OpenFolderPickerAsync(options);
        return folders.Count == 0 ? null : folders[0].TryGetLocalPath();
    }

    public void OpenFolder(string path)
    {
        try
        {
            // On Windows the shell opens a folder in Explorer; on macOS .NET opens it with "open", in the Finder.
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            // Nothing to open with: the message bar still says where the files are.
        }
    }
}
