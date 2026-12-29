using AppTemplate.Core.ViewModels;
using AppTemplate.Services.Localization;
using AppTemplate.Services.Navigation;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;
#if HAS_UNO
using Windows.UI.ViewManagement;
#endif

namespace AppTemplate.Shells;

/// <summary>
/// The page fills the whole window, and the sections, its tools and its details float over it. For a map, a drawing or
/// a photo. Set <see cref="OverlayProperty"/> on such a page, the others start below the sections.
/// </summary>
public sealed partial class CanvasShell : UserControl, IShell
{
    public static readonly DependencyProperty OverlayProperty =
        DependencyProperty.RegisterAttached("Overlay", typeof(CanvasShellOverlay), typeof(CanvasShell), new(null));

    private const double ButtonWidth = 48;

    // Inside the button, because the page behind can have the color of the focus rectangle.
    private static readonly Thickness _focusMargin = new(3);

    private readonly SectionsViewModel _sections;
    private readonly AppWindow _window;
    private readonly Dictionary<SectionItem, SectionButton> _buttons = [];
    private readonly Dictionary<SectionItem, MenuFlyoutItem> _moreItems = [];
    private readonly SectionButton _moreButton;
    private CanvasShellOverlay? _overlay;
    private AppWindowPresenter? _windowedPresenter;
#if __DESKTOP__
    private bool _wasMaximized;
#endif
    private Control? _detailsOpener;
    private double _titleBarHeight;

    public CanvasShell(SectionsViewModel sections, WindowShellViewModel window, IWindowShellProvider windowProvider)
    {
        ViewModel = window;
        InitializeComponent();
        _sections = sections;
        _window = windowProvider.Window.AppWindow;

        MenuFlyout moreMenu = new();
        foreach (var section in sections.MenuItems)
        {
            SectionsPanel.Children.Add(AddButton(section, sections.MenuItems));
            MenuFlyoutItem item = new()
            {
                Text = section.Title,
                Icon = new FontIcon { Glyph = section.Glyph },
                // 44, plus the margins inside
                MinHeight = 48,
            };
            AutomationProperties.SetAutomationId(item, section.AutomationId);
            item.Click += (_, _) => sections.Choose(section);
            moreMenu.Items.Add(item);
            _moreItems.Add(section, item);
        }

        _moreButton = new(Localizer.Instance["More"], "\uE712", isIconOnly: true) { Width = ButtonWidth, FocusVisualMargin = _focusMargin, Flyout = moreMenu };
        AutomationProperties.SetAutomationId(_moreButton, "MoreItem");
        SectionsPanel.Children.Add(_moreButton);

        foreach (var section in sections.FooterItems)
        {
            EndPanel.Children.Add(AddButton(section, sections.FooterItems));
        }

        if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux())
        {
            UpdateFullScreen();
            _window.Changed += (_, args) =>
            {
                if (args.DidPresenterChange)
                {
                    UpdateFullScreen();
                }
            };
        }
        else
        {
            // Phones fill the screen anyway. macOS and browsers have their own full screen, and Uno doesn't notice when people
            // leave that. Only hidden, the button's keys would still work: https://github.com/unoplatform/uno/issues/26387
            EndPanel.Children.Remove(FullScreenButton);
        }

        EndCard.Visibility = EndPanel.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (WindowShell.HasTitleBar)
        {
            DevChannelBadge.Visibility = Visibility.Collapsed;
        }

        PageFrame.Navigated += (_, _) => ShowPage();
        sections.PropertyChanged += (_, _) => UpdateSelection();
        window.PropertyChanged += (_, _) => UpdateBackButton();
        SafeArea.RegisterPropertyChangedCallback(Grid.PaddingProperty, (_, _) => UpdateInsets());
#if HAS_UNO
        Loaded += (_, _) =>
        {
            InputPane.GetForCurrentView().Showing += OnKeyboardChanged;
            InputPane.GetForCurrentView().Hiding += OnKeyboardChanged;
            UpdateInsets();
        };
        Unloaded += (_, _) =>
        {
            InputPane.GetForCurrentView().Showing -= OnKeyboardChanged;
            InputPane.GetForCurrentView().Hiding -= OnKeyboardChanged;
        };
#endif
    }

    public WindowShellViewModel ViewModel { get; }

    public Frame RootFrame => PageFrame;

    public bool FillsWindow => true;

    public static CanvasShellOverlay? GetOverlay(DependencyObject page) => (CanvasShellOverlay?)page.GetValue(OverlayProperty);

    public static void SetOverlay(DependencyObject page, CanvasShellOverlay? value) => page.SetValue(OverlayProperty, value);

    public void OnTitleBarHeightChanged(double height)
    {
        _titleBarHeight = height;
        UpdateInsets();
        UpdateBackButton();
    }

    private SectionButton AddButton(SectionItem section, List<SectionItem> set)
    {
        SectionButton button = new(section.Title, section.Glyph, isIconOnly: true) { Width = ButtonWidth, FocusVisualMargin = _focusMargin };
        button.Click += (_, _) => _sections.Choose(section);
        AutomationProperties.SetAutomationId(button, section.AutomationId);
        AutomationProperties.SetPositionInSet(button, set.IndexOf(section) + 1);
        AutomationProperties.SetSizeOfSet(button, set.Count);
        _buttons.Add(section, button);
        return button;
    }

    private void ShowPage()
    {
        if (_overlay is not null)
        {
            _overlay.Changed -= UpdateOverlay;
        }

        _overlay = PageFrame.Content is DependencyObject page ? GetOverlay(page) : null;
        if (_overlay is not null)
        {
            _overlay.Changed += UpdateOverlay;
        }

        _detailsOpener = null;
        VisualStateManager.GoToState(this, _overlay is null ? "OrdinaryPage" : "CanvasPage", useTransitions: false);
        UpdateOverlay();
    }

    private void UpdateOverlay()
    {
        // Setting the same ones again would take the focus from them.
        if (ToolsCard.Child != _overlay?.Tools)
        {
            ToolsCard.Child = _overlay?.Tools;
        }

        ToolsCard.Visibility = _overlay?.Tools is null ? Visibility.Collapsed : Visibility.Visible;

        DetailsHost.Content = _overlay?.Details;
        DetailsTitle.Text = _overlay?.DetailsTitle ?? "";
        ShowDetails(_overlay is { Details: not null, IsDetailsOpen: true });
    }

    private void ShowDetails(bool show)
    {
        if (show == (DetailsCard.Visibility == Visibility.Visible))
        {
            return;
        }

        if (show)
        {
            _detailsOpener = GetFocused() as Control;
        }
        else if (HasFocus(DetailsCard))
        {
            MoveFocus(_detailsOpener, ToolsCard, PageFrame, SectionsPanel);
        }

        DetailsCard.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    private void CloseDetailsButton_Click(object sender, RoutedEventArgs e) => _overlay?.IsDetailsOpen = false;

    // Icons that don't fit go under "More".
    private void FitSections()
    {
        var room = SectionsRoom.ActualWidth - 2 - (BackButton.Visibility == Visibility.Visible ? ButtonWidth : 0);
        var places = Math.Max(1, (int)(room / ButtonWidth));
        var items = _sections.MenuItems;
        var shown = items.Count <= places ? items.Count : places - 1;

        if (shown < items.Count)
        {
            _moreButton.Visibility = Visibility.Visible;
        }

        for (var i = 0; i < items.Count; i++)
        {
            var button = _buttons[items[i]];
            if (i >= shown && HasFocus(button))
            {
                MoveFocus(_moreButton);
            }

            button.Visibility = i < shown ? Visibility.Visible : Visibility.Collapsed;
            _moreItems[items[i]].Visibility = i < shown ? Visibility.Collapsed : Visibility.Visible;
        }

        if (shown == items.Count)
        {
            if (HasFocus(_moreButton))
            {
                MoveFocus(SectionsPanel);
            }

            _moreButton.Visibility = Visibility.Collapsed;
        }

        UpdateSelection();
    }

    private void SectionsRoom_SizeChanged(object sender, SizeChangedEventArgs e) => FitSections();

    private void UpdateSelection()
    {
        foreach (var (section, button) in _buttons)
        {
            button.IsSelected = section == _sections.Selected;
        }

        _moreButton.IsSelected = _sections.Selected is { } selected
            && _moreItems.TryGetValue(selected, out var item) && item.Visibility == Visibility.Visible;
    }

    // Tab enters the sections at the open one, or at "More" if it's in there. Not when it's already inside, or Shift+Tab
    // couldn't leave them on Uno.
    private void SectionsPanel_GettingFocus(UIElement sender, GettingFocusEventArgs args)
    {
        if ((args.OldFocusedElement as FrameworkElement)?.Parent != SectionsPanel
            && args.Direction is FocusNavigationDirection.Next or FocusNavigationDirection.Previous
            && SectionsPanel.Children.OfType<SectionButton>().FirstOrDefault(button => button is { IsSelected: true, Visibility: Visibility.Visible }) is { } selected)
        {
            args.TrySetNewFocusedElement(selected);
        }
    }

    private void UpdateBackButton()
    {
        var show = _titleBarHeight == 0 && ViewModel.CanGoBack;
        if (!show && HasFocus(BackButton))
        {
            MoveFocus(SectionsPanel);
        }

        BackButton.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        FitSections();
    }

    private void UpdateInsets()
    {
        var safeArea = SafeArea.Padding;
        var bottom = safeArea.Bottom;
#if HAS_UNO
        // The on-screen keyboard
        bottom = Math.Max(bottom, InputPane.GetForCurrentView().OccludedRect.Height);
#endif
        TopInset.Height = new(Math.Max(safeArea.Top, _titleBarHeight));
        BottomInset.Height = new(bottom);
        LeftInset.Width = new(safeArea.Left);
        RightInset.Width = new(safeArea.Right);
    }

#if HAS_UNO
    private void OnKeyboardChanged(InputPane sender, InputPaneVisibilityEventArgs args) => UpdateInsets();
#endif

    private void FullScreenButton_Click(object sender, RoutedEventArgs e)
    {
        if (_window.Presenter.Kind == AppWindowPresenterKind.FullScreen)
        {
            // The same one as before, because it has the window's minimum size.
            _window.SetPresenter(_windowedPresenter ?? OverlappedPresenter.Create());
#if __DESKTOP__
            if (_wasMaximized)
            {
                (_windowedPresenter as OverlappedPresenter)?.Maximize();
            }
#endif
        }
        else
        {
            _windowedPresenter = _window.Presenter;
#if __DESKTOP__
            // On Windows, Uno's full screen leaves out the taskbar's place when the window is maximized, and doesn't
            // maximize it again afterwards.
            var maximized = _windowedPresenter as OverlappedPresenter;
            _wasMaximized = OperatingSystem.IsWindows() && maximized?.State == OverlappedPresenterState.Maximized;
            if (_wasMaximized)
            {
                maximized?.Restore();
            }
#endif
            _window.SetPresenter(AppWindowPresenterKind.FullScreen);
        }
    }

    private void UpdateFullScreen()
    {
        var isFullScreen = _window.Presenter.Kind == AppWindowPresenterKind.FullScreen;
        var name = Localizer.Instance[isFullScreen ? "ExitFullScreen" : "FullScreen"];
        FullScreenIcon.Glyph = isFullScreen ? "\uE73F" : "\uE740";
        LeaveFullScreenKey.IsEnabled = isFullScreen;
        AutomationProperties.SetName(FullScreenButton, name);
        ToolTipService.SetToolTip(FullScreenButton, $"{name} (F11)");
    }

    private object? GetFocused() => XamlRoot is null ? null : FocusManager.GetFocusedElement(XamlRoot);

    private bool HasFocus(UIElement part)
    {
        var element = GetFocused() as DependencyObject;
        while (element is not null && element != part)
        {
            element = VisualTreeHelper.GetParent(element);
        }

        return element is not null;
    }

    // To the first of them that takes it. When a part with the focus hides, it would go to the top of the window.
    private static void MoveFocus(params ReadOnlySpan<UIElement?> parts)
    {
        foreach (var part in parts)
        {
            if (part is Control { IsTabStop: true } control && control.Focus(FocusState.Programmatic)
                || part is not null && FocusManager.FindFirstFocusableElement(part) is Control first && first.Focus(FocusState.Programmatic))
            {
                return;
            }
        }
    }
}
