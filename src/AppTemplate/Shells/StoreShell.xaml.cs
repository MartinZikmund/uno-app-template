using AppTemplate.Core.ViewModels;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace AppTemplate.Shells;

/// <summary>
/// The sections in a narrow bar on the left, each as an icon above its title, or a bottom bar on phones.
/// </summary>
public sealed partial class StoreShell : UserControl, IShell
{
    private readonly SectionsViewModel _sections;
    private readonly Dictionary<SectionItem, SectionButton> _buttons = [];

    public StoreShell(SectionsViewModel sections, WindowShellViewModel window)
    {
        InitializeComponent();
        _sections = sections;
        PageHost.Initialize(window);
        BottomBar.Initialize(sections);

        List<SectionItem> items = [.. sections.MenuItems, .. sections.FooterItems];
        foreach (var section in items)
        {
            SectionButton button = new(section.Title, section.Glyph, isInSideBar: true)
            {
                MinHeight = 56,
                CornerRadius = (CornerRadius)Application.Current.Resources["ControlCornerRadius"],
            };
            button.Click += (_, _) => sections.Choose(section);
            AutomationProperties.SetAutomationId(button, section.AutomationId);
            AutomationProperties.SetPositionInSet(button, items.IndexOf(section) + 1);
            AutomationProperties.SetSizeOfSet(button, items.Count);
            (section.IsFooter ? FooterPanel : MenuPanel).Children.Add(button);
            _buttons.Add(section, button);
        }

        sections.PropertyChanged += (_, _) => UpdateSelection();
        UpdateSelection();

        // Keeps the open section in sight when the bar gets lower, or comes back from phone width with another one open.
        // It takes both: WinUI raises no SizeChanged when the bar comes back at the size it had.
        SideBar.SizeChanged += (_, _) => ShowSelected();
        SideBar.RegisterPropertyChangedCallback(VisibilityProperty, (_, _) => ShowSelected());
    }

    public Frame RootFrame => PageHost.Frame;

    private void UpdateSelection()
    {
        foreach (var (section, button) in _buttons)
        {
            button.IsSelected = section == _sections.Selected;
            if (button.IsSelected)
            {
                button.StartBringIntoView();
            }
        }
    }

    // An animation could end past the last section on Uno, when the size changes again meanwhile.
    private void ShowSelected()
    {
        if (_sections.Selected is { } selected)
        {
            _buttons[selected].StartBringIntoView(new() { AnimationDesired = false });
        }
    }

    // Tab enters the bar at the open section. Not when it's already inside, or Shift+Tab couldn't leave it on Uno.
    private void SideBar_GettingFocus(UIElement sender, GettingFocusEventArgs args)
    {
        if (args.OldFocusedElement is not SectionButton
            && args.Direction is FocusNavigationDirection.Next or FocusNavigationDirection.Previous
            && _sections.Selected is { } selected)
        {
            args.TrySetNewFocusedElement(_buttons[selected]);
        }
    }

    // Otherwise the bar would scroll instead of moving to the next section.
    private void Sections_KeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key is VirtualKey.Up or VirtualKey.Down)
        {
            args.Handled = FocusManager.TryMoveFocus(
                args.Key == VirtualKey.Up ? FocusNavigationDirection.Up : FocusNavigationDirection.Down,
                new() { SearchRoot = SideBar });
        }
    }
}
