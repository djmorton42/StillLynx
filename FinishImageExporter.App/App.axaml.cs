using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using FinishImageExporter.App.Localization;
using FinishImageExporter.App.Services;
using FinishImageExporter.App.ViewModels;
using FinishImageExporter.App.Views;

namespace FinishImageExporter.App;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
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
