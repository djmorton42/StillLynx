using Avalonia.Data.Converters;

namespace FinishImageExporter.App.Views;

/// <summary>Converters for the views.</summary>
public static class Converters
{
    /// <summary>A menu text without its access key mark: <c>_Refresh</c> is <c>Refresh</c>. Reason: a button shows the menu's text.</summary>
    public static FuncValueConverter<string?, string> NoAccessKey { get; } = new(text => (text ?? "").Replace("_", "", StringComparison.Ordinal));
}
