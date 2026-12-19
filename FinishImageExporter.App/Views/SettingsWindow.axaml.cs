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
        FillOnOpen((MenuFlyout)FinishLabelInsert.Flyout!, FinishLabelBox);
        FillOnOpen((MenuFlyout)SplitLabelInsert.Flyout!, SplitLabelBox);
    }

    /// <summary>Fills the Insert field menu when it opens (in the current language). A field goes in at the caret of the box.</summary>
    private void FillOnOpen(MenuFlyout menu, TextBox box)
    {
        menu.Opening += (_, _) =>
        {
            if (DataContext is not SettingsViewModel viewModel)
            {
                return;
            }

            menu.Items.Clear();
            foreach (var field in viewModel.LabelFields)
            {
                var item = new MenuItem { Header = $"{field.Token}   {field.Name}" };
                item.Click += (_, _) => Insert(box, field.Token);
                menu.Items.Add(item);
            }
        };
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
