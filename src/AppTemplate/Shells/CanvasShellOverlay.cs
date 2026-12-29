namespace AppTemplate.Shells;

/// <summary>
/// What a page shows over itself in <see cref="CanvasShell"/>. A page with an overlay fills the whole window, even when
/// it has neither tools nor details.
/// </summary>
public sealed partial class CanvasShellOverlay : DependencyObject
{
    public static readonly DependencyProperty ToolsProperty = Register(nameof(Tools), typeof(UIElement));

    public static readonly DependencyProperty DetailsProperty = Register(nameof(Details), typeof(UIElement));

    public static readonly DependencyProperty DetailsTitleProperty = Register(nameof(DetailsTitle), typeof(string), "");

    public static readonly DependencyProperty IsDetailsOpenProperty = Register(nameof(IsDetailsOpen), typeof(bool), false);

    internal event Action? Changed;

    /// <summary>A row of buttons at the bottom, such as a <see cref="CommandBar"/>.</summary>
    public UIElement? Tools
    {
        get => (UIElement?)GetValue(ToolsProperty);
        set => SetValue(ToolsProperty, value);
    }

    /// <summary>More about what's selected. Scrolls when there isn't enough room.</summary>
    public UIElement? Details
    {
        get => (UIElement?)GetValue(DetailsProperty);
        set => SetValue(DetailsProperty, value);
    }

    public string DetailsTitle
    {
        get => (string)GetValue(DetailsTitleProperty);
        set => SetValue(DetailsTitleProperty, value);
    }

    /// <summary>Turns <see langword="false"/> when the user closes the details.</summary>
    public bool IsDetailsOpen
    {
        get => (bool)GetValue(IsDetailsOpenProperty);
        set => SetValue(IsDetailsOpenProperty, value);
    }

    private static DependencyProperty Register(string name, Type type, object? defaultValue = null) =>
        DependencyProperty.Register(
            name, type, typeof(CanvasShellOverlay), new(defaultValue, (sender, _) => ((CanvasShellOverlay)sender).Changed?.Invoke()));
}
