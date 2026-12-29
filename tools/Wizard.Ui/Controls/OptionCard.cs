namespace MZikmund.UnoApp.WizardUi.Controls;

/// <summary>A check box that looks like a card, with a picture of what it's about. It's on or off, never in between.</summary>
public sealed partial class OptionCard : CheckBox
{
    public static readonly DependencyProperty PictureProperty =
        DependencyProperty.Register(nameof(Picture), typeof(object), typeof(OptionCard), new PropertyMetadata(null));

    public object? Picture
    {
        get => GetValue(PictureProperty);
        set => SetValue(PictureProperty, value);
    }
}
