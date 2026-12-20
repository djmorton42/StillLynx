using Avalonia.Controls;
using Avalonia.Interactivity;
using FinishImageExporter.App.ViewModels;

namespace FinishImageExporter.App.Views;

/// <summary>File &gt; Settings. Each change takes effect and is saved at once, so the window only closes.</summary>
public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => FillMenus();
        Closed += (_, _) =>
        {
            if (DataContext is SettingsViewModel viewModel)
            {
                viewModel.L.PropertyChanged -= OnLanguageChanged;
            }
        };
    }

    /// <summary>
    /// Fills the Insert field menus, and fills them again when the language changes. A field goes in at the caret of its box.
    /// Reason for filling before they open: a menu filled in its Opening event shows as an empty sliver.
    /// </summary>
    private void FillMenus()
    {
        if (DataContext is not SettingsViewModel viewModel)
        {
            return;
        }

        Fill((MenuFlyout)FinishLabelInsert.Flyout!, FinishLabelBox, viewModel);
        Fill((MenuFlyout)SplitLabelInsert.Flyout!, SplitLabelBox, viewModel);
        viewModel.L.PropertyChanged -= OnLanguageChanged;
        viewModel.L.PropertyChanged += OnLanguageChanged;
    }

    private void OnLanguageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => FillMenus();

    private static void Fill(MenuFlyout menu, TextBox box, SettingsViewModel viewModel)
    {
        menu.Items.Clear();
        foreach (var field in viewModel.LabelFields)
        {
            var item = new MenuItem { Header = $"{field.Token}   {field.Name}" };
            item.Click += (_, _) => Insert(box, field.Token);
            menu.Items.Add(item);
        }
    }

    private static void Insert(TextBox box, string token)
    {
        var text = box.Text ?? "";
        var start = Math.Min(box.SelectionStart, box.SelectionEnd);
        var end = Math.Max(box.SelectionStart, box.SelectionEnd);
        start = Math.Clamp(start, 0, text.Length);
        end = Math.Clamp(end, start, text.Length);
        box.Text = text[..start] + token + text[end..];
        box.CaretIndex = start + token.Length;
        box.Focus();
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
