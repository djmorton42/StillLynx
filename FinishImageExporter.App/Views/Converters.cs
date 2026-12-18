using Avalonia.Data.Converters;

namespace FinishImageExporter.App.Views;

/// <summary>Converters for the views.</summary>
public static class Converters
{
    /// <summary>A menu text without its access key mark: <c>_Refresh</c> is <c>Refresh</c>. Reason: a button shows the menu's text.</summary>
    /// <summary>True when the value equals the parameter; back, the parameter when true. For radio buttons on an enum.</summary>
    public static IValueConverter EqualsParameter { get; } = new EqualsParameterConverter();

    private sealed class EqualsParameterConverter : IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => Equals(value, parameter);

        public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) =>
            value is true ? parameter : Avalonia.Data.BindingOperations.DoNothing;
    }

    /// <summary>The first value is a format, such as <c>Camera {0}</c>, and the others its values.</summary>
    public static FuncMultiValueConverter<object?, string> Format { get; } = new(values =>
    {
        var list = values.ToList();
        return list.Count > 0 && list[0] is string format ? string.Format(System.Globalization.CultureInfo.CurrentCulture, format, [.. list.Skip(1)]) : "";
    });

    public static FuncValueConverter<string?, string> NoAccessKey { get; } = new(text => (text ?? "").Replace("_", "", StringComparison.Ordinal));
}
