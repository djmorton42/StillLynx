using Avalonia.Controls;
using Avalonia.Interactivity;

namespace FinishImageExporter.App.Views;

/// <summary>File &gt; Settings. Each change takes effect and is saved at once, so the window only closes.</summary>
public partial class SettingsWindow : Window
{
    public SettingsWindow() => InitializeComponent();

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
