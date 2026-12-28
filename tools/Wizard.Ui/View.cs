namespace MZikmund.UnoApp.WizardUi;

/// <summary>Functions for x:Bind.</summary>
public static class View
{
    public static Visibility Show(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility Hide(bool value) => Show(!value);

    public static bool HasText(string? value) => !string.IsNullOrEmpty(value);

    public static Visibility ShowText(string? value) => Show(HasText(value));
}
