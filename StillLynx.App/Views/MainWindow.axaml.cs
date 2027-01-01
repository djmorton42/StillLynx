using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using StillLynx.App.ViewModels;

namespace StillLynx.App.Views;

public partial class MainWindow : Window
{
    /// <summary>The Race column of the results: only a merged race has it.</summary>
    private const int ResultRaceColumn = 1;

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
        DataContextChanged += (_, _) =>
        {
            if (DataContext is MainWindowViewModel viewModel)
            {
                viewModel.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName is nameof(MainWindowViewModel.SelectedImage))
                    {
                        ShowImage(viewModel.SelectedImage);
                    }
                    else if (e.PropertyName is nameof(MainWindowViewModel.ShowResultRaces))
                    {
                        ResultsGrid.Columns[ResultRaceColumn].IsVisible = viewModel.ShowResultRaces;
                    }
                    else if (e.PropertyName is nameof(MainWindowViewModel.Zoom))
                    {
                        ApplyZoom(viewModel.Zoom);
                    }
                };
                ShowImage(viewModel.SelectedImage);
                ApplyZoom(viewModel.Zoom);
            }
        };
        ImageView.DoubleTapped += (_, _) => (DataContext as MainWindowViewModel)?.OpenImageCommand.Execute(null);
    }

    /// <summary>
    /// Loads the image into memory and shows it. Reason for memory: a file kept open would stop the next export from replacing it.
    /// The previous image is freed.
    /// </summary>
    private void ShowImage(ExportedImage? image)
    {
        var previous = ImageView.Source as Avalonia.Media.Imaging.Bitmap;
        Avalonia.Media.Imaging.Bitmap? bitmap = null;
        var unreadable = false;
        if (image is not null)
        {
            try
            {
                using var data = new MemoryStream(File.ReadAllBytes(image.Path));
                bitmap = new Avalonia.Media.Imaging.Bitmap(data);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or NotSupportedException)
            {
                unreadable = true;
            }
        }

        ImageView.Source = bitmap;
        ImageError.IsVisible = unreadable;
        ImageScroller.Offset = default;
        previous?.Dispose();
    }

    /// <summary>Sizes the image: the whole of it, the panel's height with a scroll bar across, or actual size with scroll bars.</summary>
    private void ApplyZoom(ImageZoom zoom)
    {
        ImageScroller.HorizontalScrollBarVisibility = zoom == ImageZoom.Fit ? Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled : Avalonia.Controls.Primitives.ScrollBarVisibility.Auto;
        ImageScroller.VerticalScrollBarVisibility = zoom == ImageZoom.Actual ? Avalonia.Controls.Primitives.ScrollBarVisibility.Auto : Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled;
        ImageView.Stretch = zoom == ImageZoom.Actual ? Avalonia.Media.Stretch.None : Avalonia.Media.Stretch.Uniform;
    }

    /// <summary>The keyboard shortcuts: export and refresh. Cmd on macOS, Ctrl on other systems. The Export Image button's tooltip and File > Refresh show them.</summary>
    private void AddShortcuts()
    {
        var command = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
        var export = new KeyGesture(Key.E, command);
        var refresh = new KeyGesture(Key.F5);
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
