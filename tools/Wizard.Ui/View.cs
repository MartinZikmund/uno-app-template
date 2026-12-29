using MZikmund.UnoApp.WizardUi.Models;

namespace MZikmund.UnoApp.WizardUi;

/// <summary>Functions for x:Bind.</summary>
public static class View
{
    public static Visibility Show(bool value) => value ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility Hide(bool value) => Show(!value);

    public static bool HasText(string? value) => !string.IsNullOrEmpty(value);

    public static Visibility ShowText(string? value) => Show(HasText(value));

    public static Visibility ShowAny(IReadOnlyList<Picture> pictures) => Show(pictures.Count > 0);

    public static string OrEmpty(string? value) => value ?? "";
}
