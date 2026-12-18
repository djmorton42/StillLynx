using Avalonia.Controls;
using Avalonia.Interactivity;

namespace FinishImageExporter.App.Views;

/// <summary>Help &gt; About: the icon, the version and what the app does.</summary>
public partial class AboutWindow : Window
{
    public AboutWindow() => InitializeComponent();

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
