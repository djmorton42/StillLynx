using FinishImageExporter.App.Services;
using FinishImageExporter.App.ViewModels;

namespace FinishImageExporter.Tests.App;

internal sealed class FakeDialogs : IDialogs
{
    public string? Folder { get; set; }

    public List<string> Opened { get; } = [];

    public Task<string?> PickFolderAsync(string title, string start) => Task.FromResult(Folder);

    public Task ShowSettingsAsync(SettingsViewModel settings) => Task.CompletedTask;

    public void OpenFolder(string path) => Opened.Add(path);
}
