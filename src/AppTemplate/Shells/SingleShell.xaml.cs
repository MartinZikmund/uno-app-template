using AppTemplate.Core.ViewModels;
using AppTemplate.Services.Localization;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace AppTemplate.Shells;

/// <summary>
/// For small tools: the page fills the window, and Settings is a button in the title bar. With several sections, a row above
/// the page switches between them, or a bottom bar on phones.
/// </summary>
public sealed partial class SingleShell : UserControl, IShell
{
    private readonly SectionsViewModel _sections;
    private readonly Dictionary<SectionItem, SelectorBarItem> _items = [];
    private readonly StackPanel _footer = new() { Orientation = Orientation.Horizontal };
    private readonly Button _more;

    public SingleShell(SectionsViewModel sections, WindowShellViewModel window)
    {
        InitializeComponent();
        _sections = sections;
        PageHost.Initialize(window);
        BottomBar.Initialize(sections);

        // With one section there's nothing to switch.
        foreach (var section in sections.MenuItems.Count > 1 ? sections.MenuItems : [])
        {
            SelectorBarItem item = new()
            {
                Text = section.Title,
                Icon = new FontIcon { Glyph = section.Glyph },
                Tag = section,
            };
            AutomationProperties.SetAutomationId(item, section.AutomationId);
            Switcher.Items.Add(item);
            _items.Add(section, item);
        }

        foreach (var section in sections.FooterItems)
        {
            var button = CreateButton(section.Title, section.Glyph, section.AutomationId);
            button.Tag = section;
            button.Click += (_, _) => sections.Choose(section);
            _footer.Children.Add(button);
        }

        if (WindowShell.HasTitleBar)
        {
            TitleBarEnd = _footer;
        }
        else
        {
            FooterHost.Child = _footer;
        }

        Switcher.SelectionChanged += (_, _) =>
        {
            if (Switcher.SelectedItem?.Tag is SectionItem section)
            {
                sections.Choose(section);
            }
            else
            {
                // Ctrl+click on the open section deselects it.
                UpdateSelection();
            }
        };

        // On Uno, the row doesn't scroll with a plain mouse wheel, so a menu lists the sections when they don't all fit.
        _more = CreateButton(Localizer.Instance["More"], "\uE712", "MoreItem");
        _more.Flyout = CreateMoreMenu(sections);
        Grid.SetColumn(_more, 1);
        SwitcherRow.Children.Add(_more);
        Switcher.SizeChanged += (_, _) => UpdateMore();
        SwitcherScroller.SizeChanged += (_, _) =>
        {
            UpdateMore();
            UpdateSelection();
        };

        sections.PropertyChanged += (_, _) =>
        {
            UpdateSelection();
            UpdateParts();
        };
        UpdateSelection();
        UpdateParts();
    }

    public Frame RootFrame => PageHost.Frame;

    public UIElement? TitleBarEnd { get; }

    private SelectorBarItem? OpenItem => _sections.Selected is { } selected ? _items.GetValueOrDefault(selected) : null;

    private static Button CreateButton(string title, string glyph, string automationId)
    {
        Button button = new()
        {
            Width = 44,
            Height = 44,
            Margin = new(2),
            Content = new FontIcon { Glyph = glyph, FontSize = 16 },
            Style = (Style)Application.Current.Resources["SubtleButtonStyle"],
        };
        AutomationProperties.SetAutomationId(button, automationId);
        AutomationProperties.SetName(button, title);
        ToolTipService.SetToolTip(button, title);
        return button;
    }

    private static MenuFlyout CreateMoreMenu(SectionsViewModel sections)
    {
        MenuFlyout menu = new() { Placement = FlyoutPlacementMode.BottomEdgeAlignedRight };
        foreach (var section in sections.MenuItems)
        {
            MenuFlyoutItem item = new() { Text = section.Title, Icon = new FontIcon { Glyph = section.Glyph } };
            item.Click += (_, _) => sections.Choose(section);
            menu.Items.Add(item);
        }

        return menu;
    }

    // SelectorBar would go to the section it had the focus on last, even when another one has been opened since.
    // Not when the focus is already inside, or the arrow keys and Shift+Tab couldn't move it.
    private void Switcher_GettingFocus(UIElement sender, GettingFocusEventArgs args)
    {
        if (args.OldFocusedElement is not SelectorBarItem
            && args.Direction is not FocusNavigationDirection.None
            && OpenItem is { } item)
        {
            // An item far out of sight isn't loaded, so it can't take the focus. "More" lists all of them.
            args.TrySetNewFocusedElement(item.IsLoaded ? item : _more);
        }
    }

    // SelectorBar would continue from the section it had the focus on last. On Uno, it would also stop after the first key,
    // and run the others later: https://github.com/unoplatform/uno/issues/27208
    private void Switcher_PreviewKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.OriginalSource is not SelectorBarItem focused)
        {
            return;
        }

        var index = Switcher.Items.IndexOf(focused);
        var last = Switcher.Items.Count - 1;
        var toRight = FlowDirection == FlowDirection.LeftToRight ? 1 : -1;
        int? target = args.Key switch
        {
            VirtualKey.Left => index - toRight,
            VirtualKey.Right => index + toRight,
            VirtualKey.Home or VirtualKey.PageUp => 0,
            VirtualKey.End or VirtualKey.PageDown => last,
            _ => null,
        };

        if (target is { } next)
        {
            var item = Switcher.Items[Math.Clamp(next, 0, last)];
            ScrollTo(item);
            item.Focus(FocusState.Keyboard);
            args.Handled = true;
        }
    }

    private void Widths_CurrentStateChanged(object sender, VisualStateChangedEventArgs e) => UpdateParts();

    private void UpdateMore()
        => _more.Visibility = ToVisibility(Switcher.DesiredSize.Width > SwitcherScroller.ActualWidth);

    private void UpdateSelection()
    {
        if (OpenItem is { } item)
        {
            Switcher.SelectedItem = item;
            ScrollTo(item);
        }
    }

    private void ScrollTo(SelectorBarItem item)
    {
        if (!item.IsLoaded)
        {
            // An item far out of sight isn't loaded, so first go to about where it is.
            var position = (double)Switcher.Items.IndexOf(item) / Switcher.Items.Count;
            SwitcherScroller.ChangeView(SwitcherScroller.ExtentWidth * position, null, null, disableAnimation: true);
            SwitcherScroller.UpdateLayout();
        }

        item.StartBringIntoView();
    }

    private void UpdateParts()
    {
        var hasBottomBar = _items.Count > 0 && Widths.CurrentState == Phone;
        BottomBar.Visibility = ToVisibility(hasBottomBar);

        // Settings has Back instead. If the row stayed, moving the focus into it would open a section, because SelectorBar
        // then selects one by itself. That's also why the row goes before the button that has the focus.
        SwitcherRow.Visibility = ToVisibility(OpenItem is not null && !hasBottomBar);

        // The bottom bar has these too.
        _footer.Visibility = ToVisibility(!hasBottomBar);

        // In a narrow window, the app's name needs the room next to the back button.
        foreach (var button in _footer.Children.OfType<Button>())
        {
            button.Visibility = ToVisibility(button.Tag != _sections.Selected);
        }
    }

    private static Visibility ToVisibility(bool isVisible) => isVisible ? Visibility.Visible : Visibility.Collapsed;
}
