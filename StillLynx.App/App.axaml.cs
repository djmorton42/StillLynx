using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using StillLynx.App.Localization;
using StillLynx.App.Services;
using StillLynx.App.ViewModels;
using StillLynx.App.Views;

namespace StillLynx.App;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            EarlierName.MoveData(UserPreferencesStore.DefaultFolder, Core.Export.ExportLogs.Default);
            var window = new MainWindow();
            var viewModel = new MainWindowViewModel(new Localizer(), new WindowDialogs(window), new UserPreferencesStore(UserPreferencesStore.DefaultFolder));
            window.DataContext = viewModel;
            desktop.MainWindow = window;
            // The copies of earlier runs are several MB each.
            _ = viewModel.CleanUpTemporaryFoldersAsync();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
