namespace MZikmund.UnoApp.WizardUi.Controls;

/// <summary>
/// A small picture of an option. The pictures are the <c>{name}.{id}</c> templates in Themes/{name}s.xaml, where the name is
/// the one of the control. An option without one gets <c>{name}.other</c>.
/// </summary>
public abstract partial class Drawing : ContentControl
{
    public static readonly DependencyProperty IdProperty = DependencyProperty.Register(
        nameof(Id), typeof(string), typeof(Drawing), new PropertyMetadata("", (sender, _) => ((Drawing)sender).ShowDrawing()));

    private readonly string _name;

    protected Drawing(string name)
    {
        _name = name;
        IsTabStop = false;
        ShowDrawing();
    }

    public string Id
    {
        get => (string)GetValue(IdProperty);
        set => SetValue(IdProperty, value);
    }

    private void ShowDrawing() =>
        ContentTemplate = Find($"{_name}.{Id}") ?? Find($"{_name}.other");

    private static DataTemplate? Find(string key) =>
        Application.Current.Resources.TryGetValue(key, out var template) ? template as DataTemplate : null;
}

/// <summary>An app shell, in a window and on a phone.</summary>
public sealed partial class ShellDrawing() : Drawing(nameof(ShellDrawing));

/// <summary>The devices of a platform.</summary>
public sealed partial class PlatformDrawing() : Drawing(nameof(PlatformDrawing));
