using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using FinishImageExporter.App.ViewModels;

namespace FinishImageExporter.App.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // The results folder is read every 2 s. Reason: it can be on a network drive, and FinishLynx writes the files while scoring.
        var poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        poll.Tick += (_, _) => _ = (DataContext as MainWindowViewModel)?.RefreshAsync();
        Opened += (_, _) =>
        {
            _ = (DataContext as MainWindowViewModel)?.RefreshAsync();
            poll.Start();
        };
        Closed += (_, _) => poll.Stop();

        AddShortcuts();
    }

    /// <summary>The keyboard shortcuts: export and refresh. Cmd on macOS, Ctrl on other systems. The menu items show them.</summary>
    private void AddShortcuts()
    {
        var command = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        var export = new KeyGesture(Key.E, command);
        var refresh = new KeyGesture(Key.F5);
        ExportMenu.InputGesture = export;
        RefreshMenu.InputGesture = refresh;
        ExportButton.SetValue(ToolTip.TipProperty, export.ToString(OperatingSystem.IsMacOS() ? "p" : null, null));

        KeyDown += (_, e) =>
        {
            if (DataContext is not MainWindowViewModel viewModel)
            {
                return;
            }

            if (export.Matches(e))
            {
                Export(viewModel);
            }
            else if (refresh.Matches(e))
            {
                viewModel.RefreshCommand.Execute(null);
            }
            else
            {
                return;
            }

            e.Handled = true;
        };
    }

    private static void Export(MainWindowViewModel viewModel)
    {
        if (viewModel.ExportCommand.CanExecute(null))
        {
            viewModel.ExportCommand.Execute(null);
        }
    }

    /// <summary>A double click on a race exports it.</summary>
    private void OnRaceDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel && e.Source is Control { DataContext: RaceRow })
        {
            Export(viewModel);
        }
    }

    private void OnAboutClick(object? sender, RoutedEventArgs e) => new AboutWindow { DataContext = DataContext }.ShowDialog(this);

    private void OnExitClick(object? sender, RoutedEventArgs e) => Close();
}
