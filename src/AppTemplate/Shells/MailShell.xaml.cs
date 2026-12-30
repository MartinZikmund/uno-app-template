using System.ComponentModel;
using System.Diagnostics;
using AppTemplate.Core.Infrastructure;
using AppTemplate.Core.Lists;
using AppTemplate.Core.ViewModels;
using AppTemplate.Infrastructure;
using AppTemplate.Services.Settings;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Windows.System;
using DispatcherQueuePriority = Microsoft.UI.Dispatching.DispatcherQueuePriority;

namespace AppTemplate.Shells;

/// <summary>
/// The sections as icons, the list of the open one, and the page of an item next to it. Phones show either the list or the
/// page. The lists come from <see cref="IListSource"/>, see docs/lists.md.
/// </summary>
public sealed partial class MailShell : UserControl, IShell
{
    private const double MinPageWidth = 300;

    private readonly IAppPreferences _preferences;
    private double _chosenListWidth;
    private bool _isShowingWidth;

    // The one in the ListView. It stays there while a section without a list is open.
    private SectionList? _list;
    private ListRow? _rowToOpen;
    private bool _isShowing;

    // The row to return to in the list: the one that was open or focused last.
    private string? _rowId;

    // Set while a page opens and focus has to go along, because its place may be gone afterwards.
    private bool _isPageOpening;
    private bool _isPlaceNew;
    private FrameworkElement? _focusedPart;
    private FocusState _focusState;

    // Set while the rows change.
    private int _focusedIndex;

    public MailShell(ListsViewModel lists, SectionsViewModel sections, WindowShellViewModel window, IAppPreferences preferences)
    {
        ViewModel = lists;
        Sections = sections;
        Window = window;
        _preferences = preferences;
        _chosenListWidth = preferences.ListWidth;
        InitializeComponent();
        NavView.ShowSections(sections);
        BottomBar.Initialize(sections, section =>
        {
            // Under an item without a way back, the button of its section is the way to the list.
            lists.CloseItem(section);
            sections.Choose(section);
        });

        Loaded += MailShell_Loaded;
        List.GotFocus += List_FocusChanged;
        List.LostFocus += List_FocusChanged;
        Divider.RegisterPropertyChangedCallback(PropertySizer.BindingProperty, (_, _) => Divider_Moved());
        Divider.ManipulationCompleted += (_, _) => SaveListWidth();
        Divider.KeyUp += (_, _) => SaveListWidth();
        AddShortcuts();
        PageFrame.Navigating += PageFrame_Navigating;
        PageFrame.Navigated += PageFrame_Navigated;
        lists.PropertyChanged += (_, _) => ShowPlace();
        lists.PageDropped += Lists_PageDropped;
        window.PropertyChanged += (_, _) => ShowParts();
    }

    public ListsViewModel ViewModel { get; }

    public SectionsViewModel Sections { get; }

    public WindowShellViewModel Window { get; }

    public Frame RootFrame => PageFrame;

    private bool IsWide => Widths.CurrentState == Wide;

    private bool IsPhone => Widths.CurrentState == Phone;

    private static Visibility ToVisibility(bool isVisible) => isVisible ? Visibility.Visible : Visibility.Collapsed;

    private void MailShell_Loaded(object sender, RoutedEventArgs e)
    {
        ShowParts();
#if HAS_UNO
        if (Keyboard.IsApple)
        {
            ListenForCommandKey();
        }
#endif
    }

    private void PageFrame_Navigating(object sender, NavigatingCancelEventArgs e)
    {
        // Not with several steps back at once, or if the page went on to another one while it loaded.
        if (!_isPageOpening)
        {
            RememberFocus();
        }
    }

    private void PageFrame_Navigated(object sender, NavigationEventArgs e)
    {
        // The page has no parameter yet, and a layout pass would load it without one. Focus, scrolling and, in WinUI, a new
        // selection need one, so they wait.
        if (!_isPageOpening)
        {
            _isPageOpening = true;
            DispatcherQueue.TryEnqueue(FinishOpening);
        }

        ViewModel.PageOpened(e.NavigationMode == NavigationMode.Back, e.Content is IEmptyDetails, PageFrame.BackStackDepth);
        Debug.Assert(
            e.Content is not Page { NavigationCacheMode: NavigationCacheMode.Disabled, DesiredSize.Width: > 0 },
            "Something above ran a layout pass, so the page loads before it gets its parameter.");
    }

    private void FinishOpening()
    {
        try
        {
            // Loads the page. If it goes on to another one right then, that's still the same opening, and focus goes along.
            UpdateLayout();
        }
        finally
        {
            // Also if the page throws, or nothing would follow it anymore.
            _isPageOpening = false;
        }

        ShowSelection();
        if (_isPlaceNew)
        {
            _isPlaceNew = false;
            BringRowIntoView();
        }

        // The page may have focused something itself. On Uno, it has usually loaded by now, in WinUI it does so after this.
        var isPageFocused = PageFrame.Content is FrameworkElement page && GetFocusState(page) != FocusState.Unfocused;
        if (_focusedPart is not null && !isPageFocused && (_focusedPart == PagePane || GetFocusState(_focusedPart) == FocusState.Unfocused))
        {
            FocusContent(_focusState, prefersPage: _focusedPart != ListPane);
        }
    }

    private void Lists_PageDropped()
    {
        PageFrame.BackStack.RemoveAt(PageFrame.BackStack.Count - 1);
        Window.NotifyCanGoBackChanged();
    }

    private void ShowPlace()
    {
        if (ViewModel.Place is { } place)
        {
            if (place.List != _list)
            {
                ShowList(place.List);
            }

            _rowId = place.ItemId ?? _rowId;
        }

        ShowParts();
        _isPlaceNew = true;
    }

    private void ShowList(SectionList list)
    {
        if (_list is not null)
        {
            _list.PropertyChanging -= SectionList_PropertyChanging;
            _list.PropertyChanged -= SectionList_PropertyChanged;
        }

        // Uno would keep the place of the list from before: https://github.com/unoplatform/uno/issues/26381
        _list = list;
        _rowId = list.Rows.FirstOrDefault()?.Id;
        List.ItemsSource = list.Rows;
        list.PropertyChanging += SectionList_PropertyChanging;
        list.PropertyChanged += SectionList_PropertyChanged;
    }

    private void SectionList_PropertyChanging(object? sender, PropertyChangingEventArgs e)
    {
        if (e.PropertyName == nameof(SectionList.Rows))
        {
            // Rows that go away or move lose the selection and the focus. Nobody chose another one then.
            _isShowing = true;
            if (!_isPageOpening)
            {
                RememberFocus();
                _focusedIndex = 0;
                if (GetFocusedRow() is { } row)
                {
                    _rowId = row.Id;
                    _focusedIndex = _list!.Rows.IndexOf(row);
                }
            }
        }
    }

    private void SectionList_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SectionList.Rows))
        {
            return;
        }

        var rows = _list!.Rows;
        if (!ReferenceEquals(List.ItemsSource, rows))
        {
            List.ItemsSource = rows;
        }

        _isShowing = false;
        ShowSelection();
        if (_focusedPart == ListPane && !_isPageOpening)
        {
            if (rows.Count > 0 && !rows.Any(row => row.Id == _rowId))
            {
                _rowId = rows[Math.Clamp(_focusedIndex, 0, rows.Count - 1)].Id;
            }

#if HAS_UNO
            // Uno's arrow keys go on from where the row was when it got the focus, so it has to get it again.
            if (GetFocusedRow() is { } focused && rows.IndexOf(focused) != _focusedIndex)
            {
                List.IsTabStop = true;
                List.Focus(_focusState);
            }
#endif
            FocusRow(_focusState);
        }
    }

    private void Widths_CurrentStateChanged(object sender, VisualStateChangedEventArgs e)
    {
        RememberFocus();
        ShowParts();
        BringRowIntoView();

        // Focus would go to the top of the window if its part is hidden now.
        if (_focusedPart is { Visibility: Visibility.Collapsed } || (_focusedPart == NavView && IsPhone))
        {
            FocusContent(_focusState, prefersPage: true);
        }
    }

    private void ShowParts()
    {
        var place = ViewModel.Place;
        var showsList = place is not null && !(IsPhone && place.IsPageOpen);
        var showsPage = !(IsPhone && showsList);

        ShowPane();
        ListPane.Visibility = ToVisibility(showsList);
        PagePane.Visibility = ToVisibility(showsPage);
        Divider.Visibility = ToVisibility(showsList && showsPage);
        PagePane.BorderThickness = new(showsList ? 1 : 0, 0, 0, 0);
        PageColumn.Width = showsPage ? new(1, GridUnitType.Star) : new(0);

        // On phones, somebody would only see the last of the pages that open on the way.
        List.SingleSelectionFollowsFocus = showsPage;

        // An item opens over the bottom bar too, unless there would be no way out.
        BottomBar.Visibility = ToVisibility(IsPhone && (place is not { IsPageOpen: true } || !Window.CanGoBack));
        BackRow.Visibility = ToVisibility(!WindowShell.HasTitleBar && (Window.CanGoBack || AppEnvironment.IsDevChannel));
        ShowListWidth();
    }

    // Only when it changes: even the same mode runs a layout pass, and a page would load before it gets its parameter.
    private void ShowPane()
    {
        if (IsPhone && NavView.IsPaneVisible)
        {
            // Hidden first, the pane would leave a gap. Without another mode, Uno wouldn't bring it back:
            // https://github.com/unoplatform/uno/issues/28052
            NavView.PaneDisplayMode = NavigationViewPaneDisplayMode.Left;
            NavView.IsPaneVisible = false;
        }
        else if (!IsPhone && !NavView.IsPaneVisible)
        {
            NavView.IsPaneVisible = true;
            NavView.PaneDisplayMode = NavigationViewPaneDisplayMode.LeftCompact;
        }
    }

    private void ContentPane_SizeChanged(object sender, SizeChangedEventArgs e) => ShowListWidth();

    // A narrow window keeps room for the page. When it's wide again, the list is as wide as somebody made it.
    private void ShowListWidth()
    {
        _isShowingWidth = true;
        var width = _chosenListWidth > 0 ? _chosenListWidth : IsWide ? 320 : 280;
        Divider.Maximum = Math.Max(Divider.Minimum, ContentPane.ActualWidth - Divider.Width - MinPageWidth);
        Divider.Binding = Math.Clamp(width, Divider.Minimum, Divider.Maximum);
        _isShowingWidth = false;

        ListColumn.Width =
            ListPane.Visibility == Visibility.Collapsed ? new(0) :
            PagePane.Visibility == Visibility.Collapsed ? new(1, GridUnitType.Star) :
            new(Divider.Binding);
    }

    private void Divider_Moved()
    {
        if (!_isShowingWidth)
        {
            _chosenListWidth = Divider.Binding;
            ShowListWidth();
        }
    }

    private void SaveListWidth()
    {
        if (_chosenListWidth > 0)
        {
            _preferences.ListWidth = _chosenListWidth;
        }
    }

    private void ShowSelection()
    {
        if (_isPageOpening || _isShowing)
        {
            return;
        }

        _isShowing = true;
        List.SelectedItem = ViewModel.Place is { ItemId: { } id } ? _list!.Rows.FirstOrDefault(row => row.Id == id) : null;
        _isShowing = false;
    }

    private void BringRowIntoView()
    {
        UpdateLayout();
        if (_list?.Rows.FirstOrDefault(row => row.Id == _rowId) is { } row)
        {
            List.ScrollIntoView(row);
        }
    }

    private void List_ItemClick(object sender, ItemClickEventArgs e) => Open((ListRow)e.ClickedItem);

    private void List_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isShowing)
        {
            return;
        }

        if (List.SelectedItem is ListRow row)
        {
            Open(row);
        }
        else
        {
            // Ctrl+Space deselects the open item, but it stays open.
            DispatcherQueue.TryEnqueue(ShowSelection);
        }
    }

    // The last row counts, because an arrow key that's held goes through many, and a click also selects.
    // Not right away: Uno selects the clicked row after its event.
    private void Open(ListRow row)
    {
        var isQueued = _rowToOpen is not null;
        _rowToOpen = row;
        if (!isQueued)
        {
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, OpenRow);
        }
    }

    private void OpenRow()
    {
        var row = _rowToOpen!;
        _rowToOpen = null;
        try
        {
            // The focus stays in the list while a dialog has nothing to focus.
            if (!IsDialogOpen())
            {
                ViewModel.Open(row);
            }
        }
        finally
        {
            // Nothing opens if the page refused to be left. Then the row of the open item has to be the selected one again.
            ShowSelection();
        }

        if (!_isPageOpening && List.SelectedItem is ListRow open && GetFocusedRow() is { } focused && focused != open)
        {
            _rowId = open.Id;
            FocusRow(GetFocusState(List));
        }
    }

    private void FocusContent(FocusState focusState, bool prefersPage)
    {
        PageFrame.IsTabStop = false;
        if (ListPane.Visibility == Visibility.Visible && !(prefersPage && ViewModel.Place is { IsPageOpen: true }))
        {
            FocusRow(focusState);
            return;
        }

        UpdateLayout();
        if (!PageFrame.Focus(focusState))
        {
            // The page has nothing to focus.
            PageFrame.IsTabStop = true;
            PageFrame.Focus(focusState);
        }
    }

    // Without opening it. The list itself has the focus as long as it's empty.
    private void FocusRow(FocusState focusState)
    {
        if (_list is null)
        {
            return;
        }

        var rows = _list.Rows;
        List.IsTabStop = rows.Count == 0;
        List.UpdateLayout();
        if (rows.Count > 0)
        {
            _isShowing = true;
            GetRow(rows.FirstOrDefault(row => row.Id == _rowId) ?? rows.FirstOrDefault(IsInView) ?? rows[0])?.Focus(focusState);
            _isShowing = false;
            ShowSelection();
        }
        else if (!_list.HasFailed || !TryAgainButton.Focus(focusState))
        {
            List.Focus(focusState);
        }
    }

    private bool IsInView(ListRow row) =>
        List.ContainerFromItem(row) is ListViewItem container && container.TransformToVisual(List).TransformPoint(default).Y >= 0;

    private Control? GetRow(ListRow row)
    {
        if (List.ContainerFromItem(row) is null)
        {
            List.ScrollIntoView(row);
            List.UpdateLayout();
        }

        return List.ContainerFromItem(row) as Control;
    }

    // Tab enters the list at the open row, or the last one that had the focus. Uno would take the first one.
    private void List_GettingFocus(UIElement sender, GettingFocusEventArgs args)
    {
        if (args.OldFocusedElement is not ListViewItem
            && args.Direction is FocusNavigationDirection.Next or FocusNavigationDirection.Previous
            && _list?.Rows.FirstOrDefault(row => row.Id == _rowId) is { } row
            && List.ContainerFromItem(row) is { } container)
        {
            args.TrySetNewFocusedElement(container);
        }
    }

    // WinUI's list hears late that it got or lost focus itself. By then a row has it, but the list moves it to the first one.
    private void List_FocusChanged(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, List) && _list is { HasRows: true } && GetFocusState(List) is var focusState and not FocusState.Unfocused)
        {
            FocusRow(focusState);
        }
    }

    // A lower window may cover the open row. If it was out of view before, it stays there.
    private void List_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (List.SelectedItem is { } row && List.ContainerFromItem(row) is not null)
        {
            List.ScrollIntoView(row);
        }
    }

    private void List_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        AutomationProperties.SetAutomationId(args.ItemContainer, (args.Item as ListRow)?.Id ?? "");
#if HAS_UNO
        // Or its texts keep their color when the theme changes. A row remembers the first one, and this makes it forget.
        args.ItemContainer.RequestedTheme = ActualTheme;
        args.ItemContainer.RequestedTheme = ElementTheme.Default;
#endif
    }

    private void TryAgainButton_Click(object sender, RoutedEventArgs e)
    {
        // The button is about to go.
        FocusRow(FocusState.Programmatic);
        _ = ViewModel.ReloadAsync();
    }

    private void AddShortcuts()
    {
        if (Keyboard.IsApple)
        {
            // Option with an arrow moves the caret there, so it's Command+[ as in Finder. Top_PreviewKeyDown does it, because a
            // KeyboardAccelerator ignores that key.
            return;
        }

        KeyboardAccelerator back = new() { Key = VirtualKey.Left, Modifiers = VirtualKeyModifiers.Menu };
        back.Invoked += (_, args) => args.Handled = TryGoBack();
        KeyboardAccelerators.Add(back);
    }

#if HAS_UNO
    // On the topmost element, because Uno sends keys there when nothing has the focus:
    // https://github.com/unoplatform/uno/issues/25004
    private void ListenForCommandKey()
    {
        UIElement top = this;
        while (VisualTreeHelper.GetParent(top) is UIElement parent)
        {
            top = parent;
        }

        top.PreviewKeyDown -= Top_PreviewKeyDown;
        top.PreviewKeyDown += Top_PreviewKeyDown;
    }

    private void Top_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        const VirtualKey openBracket = (VirtualKey)219;
        if (!e.Handled && e.Key == openBracket && Keyboard.GetModifiers(e) == VirtualKeyModifiers.Windows)
        {
            e.Handled = TryGoBack();
        }
    }
#endif

    /// <returns>Whether the shortcut is used up. If not, a browser goes back itself.</returns>
    private bool TryGoBack()
    {
        // On Uno, shortcuts work behind a dialog too.
        if (IsDialogOpen())
        {
            return true;
        }

        if (!Window.CanGoBack)
        {
            return false;
        }

        Window.GoBack();
        return true;
    }

    private bool IsDialogOpen() => VisualTreeHelper.GetOpenPopupsForXamlRoot(XamlRoot).Any(popup => popup.Child is ContentDialog);

    private void RememberFocus()
    {
        FrameworkElement[] parts = [ListPane, Divider, PagePane, BackRow, NavView, BottomBar];
        _focusedPart = parts.FirstOrDefault(part => GetFocusState(part) != FocusState.Unfocused);
        _focusState = _focusedPart is null ? FocusState.Unfocused : GetFocusState(_focusedPart);
    }

    private ListRow? GetFocusedRow() => GetFocusedElement() is ListViewItem container ? List.ItemFromContainer(container) as ListRow : null;

    private DependencyObject? GetFocusedElement() => XamlRoot is null ? null : FocusManager.GetFocusedElement(XamlRoot) as DependencyObject;

    /// <summary>How the focus got into a part of the shell. Unfocused if it isn't there.</summary>
    private FocusState GetFocusState(FrameworkElement part)
    {
        var focused = GetFocusedElement();
        for (var element = focused; element is not null; element = VisualTreeHelper.GetParent(element))
        {
            if (element == part)
            {
                return focused is UIElement { FocusState: not FocusState.Unfocused and var state } ? state : FocusState.Programmatic;
            }
        }

        return FocusState.Unfocused;
    }
}
