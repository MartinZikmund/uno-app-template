namespace MZikmund.UnoApp.WizardUi.Controls;

/// <summary>
/// A small picture of a shell, in a window and on a phone. The drawings are the <c>ShellDrawing.{id}</c> templates in
/// Themes/ShellDrawings.xaml; a shell without one gets <c>ShellDrawing.other</c>.
/// </summary>
public sealed partial class ShellDrawing : ContentControl
{
    public static readonly DependencyProperty ShellProperty = DependencyProperty.Register(
        nameof(Shell), typeof(string), typeof(ShellDrawing), new PropertyMetadata("", (sender, _) => ((ShellDrawing)sender).ShowDrawing()));

    public ShellDrawing()
    {
        IsTabStop = false;
        ShowDrawing();
    }

    public string Shell
    {
        get => (string)GetValue(ShellProperty);
        set => SetValue(ShellProperty, value);
    }

    private void ShowDrawing() =>
        ContentTemplate = Find($"ShellDrawing.{Shell}") ?? Find("ShellDrawing.other");

    private static DataTemplate? Find(string key) =>
        Application.Current.Resources.TryGetValue(key, out var template) ? template as DataTemplate : null;
}
