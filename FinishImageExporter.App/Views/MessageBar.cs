using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using FinishImageExporter.App.ViewModels;

namespace FinishImageExporter.App.Views;

/// <summary>
/// A message with an icon and a colour for its kind (success, warning, error, info), an optional time, more content below the text, and an optional close button.
/// The look is in <c>Styles/MessageBar.axaml</c>. Reason: one style for the export, folder and settings messages.
/// </summary>
public class MessageBar : ContentControl
{
    public static readonly StyledProperty<MessageKind> KindProperty = AvaloniaProperty.Register<MessageBar, MessageKind>(nameof(Kind));

    public static readonly StyledProperty<string?> TextProperty = AvaloniaProperty.Register<MessageBar, string?>(nameof(Text));

    public static readonly StyledProperty<string?> TimeProperty = AvaloniaProperty.Register<MessageBar, string?>(nameof(Time));

    public static readonly StyledProperty<ICommand?> CloseCommandProperty = AvaloniaProperty.Register<MessageBar, ICommand?>(nameof(CloseCommand));

    public MessageKind Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>When the message came, for example <c>10:44:51</c>, or null.</summary>
    public string? Time
    {
        get => GetValue(TimeProperty);
        set => SetValue(TimeProperty, value);
    }

    /// <summary>The command of the close button. Without a command there is no close button.</summary>
    public ICommand? CloseCommand
    {
        get => GetValue(CloseCommandProperty);
        set => SetValue(CloseCommandProperty, value);
    }

    public MessageBar() => SetKindClasses(Kind);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == KindProperty)
        {
            SetKindClasses(change.GetNewValue<MessageKind>());
        }
    }

    private void SetKindClasses(MessageKind kind)
    {
        PseudoClasses.Set(":info", kind == MessageKind.Info);
        PseudoClasses.Set(":success", kind == MessageKind.Success);
        PseudoClasses.Set(":warning", kind == MessageKind.Warning);
        PseudoClasses.Set(":error", kind == MessageKind.Error);
    }
}
