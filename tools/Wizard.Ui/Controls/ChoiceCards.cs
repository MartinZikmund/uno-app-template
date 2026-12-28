using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace MZikmund.UnoApp.WizardUi.Controls;

/// <summary>
/// Radio buttons in rows and columns that work as one group: Tab goes to the chosen one and then past all of them, and
/// the arrow keys move between them in the direction they point. On their own, radio buttons only know next and previous.
/// </summary>
public sealed partial class ChoiceCards : ItemsRepeater
{
    public ChoiceCards()
    {
        TabFocusNavigation = KeyboardNavigationMode.Once;
        PreviewKeyDown += OnPreviewKeyDown;
        GettingFocus += OnGettingFocus;
    }

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        FocusNavigationDirection? direction = e.Key switch
        {
            VirtualKey.Left => FocusNavigationDirection.Left,
            VirtualKey.Right => FocusNavigationDirection.Right,
            VirtualKey.Up => FocusNavigationDirection.Up,
            VirtualKey.Down => FocusNavigationDirection.Down,
            _ => null,
        };
        if (direction is { } value)
        {
            e.Handled = true;
            FocusManager.TryMoveFocus(value, new FindNextElementOptions { SearchRoot = this });
        }
    }

    private void OnGettingFocus(UIElement sender, GettingFocusEventArgs args)
    {
        if (args.InputDevice == FocusInputDeviceKind.Keyboard
            && !Cards().Contains(args.OldFocusedElement)
            && Cards().FirstOrDefault(card => card.IsChecked == true) is { } chosen)
        {
            args.TrySetNewFocusedElement(chosen);
        }
    }

    private IEnumerable<RadioButton> Cards() =>
        Enumerable.Range(0, ItemsSourceView?.Count ?? 0).Select(TryGetElement).OfType<RadioButton>();
}
