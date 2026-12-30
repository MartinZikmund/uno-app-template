using System.ComponentModel;
using System.Diagnostics;
using AppTemplate.Core.Explorer;
using AppTemplate.Core.Infrastructure;
using AppTemplate.Core.ViewModels;
using AppTemplate.Infrastructure;
using AppTemplate.Services.Localization;
using CommunityToolkit.WinUI;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;

namespace AppTemplate.Shells;

/// <summary>
/// Folders in a tree, what's in the open one as a list, and the page of an item next to it. Phones show one level at a
/// time. The folders come from <see cref="IExplorerSource"/>, see docs/explorer.md.
/// </summary>
public sealed partial class ExplorerShell : UserControl, IShell
{
    private readonly SectionsViewModel _sections;
    private readonly List<SectionItem> _otherSections;
    private readonly Dictionary<FolderNode, TreeViewNode> _treeNodes = [];
    private ExplorerPlace? _shownPlace;
    private bool _isShowing;
    private bool _isOpenQueued;

    // The row to return to in the open folder: the one that was open or focused last.
    private string? _rowId;

    // Set while a page opens and focus has to go along, because its place may be gone afterwards.
    private bool _isPageOpening;
    private bool _isPlaceNew;
    private FocusState _focusToMove;
    private bool _wasPageFocused;

    // Folders that changed while a page opened. The tree shows it afterwards.
    private readonly HashSet<FolderNode> _changedFolders = [];

    public ExplorerShell(ExplorerViewModel explorer, SectionsViewModel sections, WindowShellViewModel window)
    {
        ViewModel = explorer;
        Window = window;
        _sections = sections;
        _otherSections = [.. sections.MenuItems.Concat(sections.FooterItems).Where(section => section != explorer.Section)];
        InitializeComponent();
        BottomBar.Initialize(sections);

        Tree.RootNodes.Add(CreateTreeNode(explorer.Root));
        SectionList.ItemsSource = _otherSections;
        foreach (var section in sections.FooterItems)
        {
            FooterButtons.Children.Add(CreateButton(section));
        }

        Loaded += ExplorerShell_Loaded;
        TreePane.PaneOpened += TreePane_PaneOpened;
        TreePane.PaneClosed += TreePane_PaneClosed;
        List.GotFocus += List_FocusChanged;
        List.LostFocus += List_FocusChanged;
#if HAS_UNO
        Tree.Expanding += (_, _) => RepairArrowKeys();
        Tree.Collapsed += (_, _) => RepairArrowKeys();
#endif
        AddShortcuts();
        PageFrame.Navigating += PageFrame_Navigating;
        PageFrame.Navigated += PageFrame_Navigated;
        explorer.PropertyChanged += (_, _) => ShowPlace();
        explorer.PageDropped += Explorer_PageDropped;
        sections.PropertyChanged += (_, _) =>
        {
            ShowParts();
            ShowSelection();
        };
        window.PropertyChanged += (_, _) => ShowPath();
    }

    public ExplorerViewModel ViewModel { get; }

    public WindowShellViewModel Window { get; }

    public Frame RootFrame => PageFrame;

    private Visibility BadgeVisibility => ToVisibility(!WindowShell.HasTitleBar);

    private bool IsWide => Widths.CurrentState == Wide;

    private bool IsPhone => Widths.CurrentState == Phone;

    private Visibility GetBackVisibility(bool canGoBack) => ToVisibility(canGoBack && !WindowShell.HasTitleBar);

    private static Visibility ToVisibility(bool isVisible) => isVisible ? Visibility.Visible : Visibility.Collapsed;

    private void ExplorerShell_Loaded(object sender, RoutedEventArgs e)
    {
        ShowWidth();
#if HAS_UNO
        if (Keyboard.IsApple)
        {
            ListenForCommandKey();
        }
#endif
    }

    private void PageFrame_Navigating(object sender, NavigatingCancelEventArgs e)
    {
        if (_isPageOpening)
        {
            // Several steps back at once, or the page went on to another one while it loaded
            return;
        }

        _wasPageFocused = GetFocusState(PagePane) != FocusState.Unfocused;

        // In a wide window, the tree stays, and so does focus in it.
        List<FrameworkElement> parts = IsWide ? [ListPane, PagePane, PathBar] : [ListPane, PagePane, PathBar, NavigationPane];
        _focusToMove = parts.Max(GetFocusState);
    }

    private void PageFrame_Navigated(object sender, NavigationEventArgs e)
    {
        // The page has no parameter yet, and a layout pass would load it without one. Focus, scrolling and, in WinUI, a new
        // selection need one, so they wait, and so does everything in the tree.
        if (!_isPageOpening)
        {
            _isPageOpening = true;
            DispatcherQueue.TryEnqueue(FinishOpening);
        }

        ViewModel.PageOpened(
            e.NavigationMode == NavigationMode.Back,
            e.SourcePageType == typeof(Views.FolderView),
            PageFrame.BackStackDepth);

        ClosePane();
        Debug.Assert(
            e.Content is not Page { NavigationCacheMode: NavigationCacheMode.Disabled, DesiredSize.Width: > 0 },
            "Something above ran a layout pass, so the page loads before it gets its parameter.");
    }

    private void FinishOpening()
    {
        try
        {
            // Loads the page. If it goes on to another one right then, that's still the same opening: focus goes along, and
            // the tree waits.
            UpdateLayout();
        }
        finally
        {
            // Also if the page throws, or nothing would follow it anymore.
            _isPageOpening = false;
        }

        foreach (var folder in _changedFolders)
        {
            UpdateTreeNode(folder, _treeNodes[folder]);
        }

        _changedFolders.Clear();
        ShowSelection();
        if (_isPlaceNew)
        {
            _isPlaceNew = false;

            // Only here, so a folder that somebody closed in the tree stays closed until they go somewhere else.
            for (var parent = _shownPlace?.Folder.Parent; parent is { IsRemoved: false }; parent = parent.Parent)
            {
                _treeNodes[parent].IsExpanded = true;
            }

            BringPlaceIntoView();
        }

        // The page may have focused something itself. On Uno it already has, in WinUI it does so after this.
        var isPageFocused = PageFrame.Content is FrameworkElement page && GetFocusState(page) != FocusState.Unfocused;
        if (_focusToMove != FocusState.Unfocused && !isPageFocused)
        {
            FocusContent(_focusToMove, _wasPageFocused && ViewModel.Place is { IsPageOpen: true });
        }
    }

    private void Explorer_PageDropped(int stepsBack)
    {
        PageFrame.BackStack.RemoveAt(PageFrame.BackStack.Count - stepsBack);
        Window.NotifyCanGoBackChanged();
    }

    private void FocusContent(FocusState focusState, bool prefersPage = false)
    {
        PageFrame.IsTabStop = false;
        if (ListPane.Visibility == Visibility.Visible && !prefersPage)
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

    private void Widths_CurrentStateChanged(object sender, VisualStateChangedEventArgs e) => ShowWidth();

    private void ShowWidth()
    {
        var treeFocus = IsWide ? FocusState.Unfocused : GetFocusState(NavigationPane);
        var listFocus = GetFocusState(ListPane);

        // Not a setter in the visual states, or the button couldn't open the pane anymore.
        TreePane.IsPaneOpen = IsWide;
        ShowParts();
        BringPlaceIntoView();

        // Focus would go to the top of the window if its part is hidden now.
        if (treeFocus != FocusState.Unfocused && !TreeButton.Focus(treeFocus))
        {
            FocusContent(treeFocus);
        }
        else if (listFocus != FocusState.Unfocused && ListPane.Visibility == Visibility.Collapsed)
        {
            FocusContent(listFocus);
        }
    }

    private void ShowPlace()
    {
        var place = ViewModel.Place;
        var isListKept = _shownPlace is null && ReferenceEquals(List.ItemsSource, place?.Folder.Entries);
        if (place is not null)
        {
            _rowId = place.Item?.Id ?? (isListKept ? _rowId : GetEntryLeft(_shownPlace, place)?.Id);
        }

        foreach (var folder in _shownPlace?.Folder.Path ?? [])
        {
            folder.PropertyChanged -= Folder_PropertyChanged;
        }

        _shownPlace = place;
        foreach (var folder in _shownPlace?.Folder.Path ?? [])
        {
            folder.PropertyChanged += Folder_PropertyChanged;
        }

        ShowParts();
        ShowEntries();
        _isPlaceNew = true;
    }

    // The entry of the new folder that leads to where somebody was before.
    private static ExplorerEntry? GetEntryLeft(ExplorerPlace? from, ExplorerPlace? to) =>
        from is null || to is null ? null :
        from.Folder == to.Folder ? from.Item :
        from.Folder.Path.Count > to.Folder.Path.Count && from.Folder.Path[to.Folder.Path.Count - 1] == to.Folder ? from.Folder.Path[to.Folder.Path.Count].Folder :
        null;

    private void ShowParts()
    {
        var place = ViewModel.Place;
        var showsList = place is not null && !(IsPhone && place.IsPageOpen);
        var showsPage = !(IsPhone && showsList);
        ListPane.Visibility = ToVisibility(showsList);
        PagePane.Visibility = ToVisibility(showsPage);
        PagePane.BorderThickness = new(showsList ? 1 : 0, 0, 0, 0);
        ListColumn.Width = !showsList ? new(0) : showsPage ? new(IsWide ? 320 : 280) : new(1, GridUnitType.Star);
        PageColumn.Width = showsPage ? new(1, GridUnitType.Star) : new(0);
        ShowPath();
    }

    private void ShowPath()
    {
        var place = ViewModel.Place;
        List<string> path = [.. place?.Folder.Path.Select(folder => folder.Folder.Title) ?? []];
        if (place is null || (IsPhone && place.IsPageOpen))
        {
            // On a phone, a page is a level of its own.
            path.Add(Window.Title);
        }

        if (PathBar.ItemsSource is not List<string> shown || !shown.SequenceEqual(path))
        {
            PathBar.ItemsSource = path;
        }

        // The pages of the other sections need no path on a phone, but maybe the buttons next to it.
        PathBar.Visibility = ToVisibility(place is not null || !IsPhone);
        var hasButtons = !WindowShell.HasTitleBar && (Window.CanGoBack || AppEnvironment.IsDevChannel);
        PathRow.Visibility = ToVisibility(PathBar.Visibility == Visibility.Visible || hasButtons);
    }

    private void Folder_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        ShowPath();
        if (sender == _shownPlace?.Folder)
        {
            ShowEntries();
        }
    }

    private void ShowEntries()
    {
        if (_shownPlace is null)
        {
            // The list is hidden, and still scrolled to the same place when somebody comes back.
            return;
        }

        var entries = _shownPlace.Folder.Entries;
        if (!ReferenceEquals(List.ItemsSource, entries))
        {
            if (GetFocusState(List) is var focusState and not FocusState.Unfocused)
            {
                // The focused row goes away, and focus would go to the top of the window.
                if (GetFocusedElement() is ListViewItem { Tag: string id } && entries.Exists(entry => entry.Id == id))
                {
                    _rowId = id;
                }

                List.IsTabStop = true;
                List.Focus(focusState);
            }

            List.ItemsSource = entries;
        }

        ShowSelection();
        if (List.FocusState == FocusState.Unfocused)
        {
            List.IsTabStop = false;
        }
        else if (!_isPageOpening)
        {
            FocusRow(List.FocusState);
        }
    }

    // Focus stays in the list while the folder loads or when it's empty.
    private void FocusRow(FocusState focusState)
    {
        var entries = _shownPlace?.Folder.Entries ?? [];
        List.IsTabStop = entries.Count == 0;
        List.UpdateLayout();
        if (entries.Count > 0)
        {
            var entry = entries.Find(entry => entry.Id == _rowId) ?? entries.Find(IsRowInView) ?? entries[0];
            GetRow(entry)?.Focus(focusState);
        }
        else if (_shownPlace?.Folder.HasFailed != true || !TryAgainButton.Focus(focusState))
        {
            List.Focus(focusState);
        }
    }

    private bool IsRowInView(ExplorerEntry entry) =>
        List.ContainerFromItem(entry) is ListViewItem row && row.TransformToVisual(List).TransformPoint(default).Y >= 0;

    // WinUI's list hears late that it got or lost focus itself. By then a row has it, but the list moves it to the first one.
    private void List_FocusChanged(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, List) && _shownPlace?.Folder.Entries is { Count: > 0 } entries && ReferenceEquals(List.ItemsSource, entries)
            && GetFocusState(List) is var focusState and not FocusState.Unfocused)
        {
            FocusRow(focusState);
        }
    }

    private Control? GetRow(ExplorerEntry entry)
    {
        if (List.ContainerFromItem(entry) is null)
        {
            List.ScrollIntoView(entry);
            List.UpdateLayout();
        }

        return List.ContainerFromItem(entry) as Control;
    }

    private void ShowSelection()
    {
        if (_isPageOpening)
        {
            return;
        }

        SelectOpenFolder();
        _isShowing = true;
        SectionList.SelectedItem = _otherSections.Find(section => section == _sections.Selected);
        if (_shownPlace is not null)
        {
            List.SelectedItem = _shownPlace.Folder.Entries.Find(entry => entry.Id == _shownPlace.Item?.Id);
        }

        _isShowing = false;
    }

    private void SelectOpenFolder()
    {
        // Only if it isn't selected yet, because focus would go there from another folder.
        var node = _shownPlace is { Folder.IsRemoved: false } ? _treeNodes.GetValueOrDefault(_shownPlace.Folder) : null;
        if (Tree.SelectedNode != node)
        {
            _isShowing = true;
            Tree.SelectedNode = node;
            _isShowing = false;
        }
    }

    private void BringPlaceIntoView()
    {
        UpdateLayout();
        if (_shownPlace?.Folder.Entries.Find(entry => entry.Id == _rowId) is { } entry)
        {
            List.ScrollIntoView(entry);
        }

        if (Tree.SelectedNode is { } node)
        {
            Tree.FindDescendant<TreeViewList>()?.ScrollIntoView(node);
        }
    }

    private TreeViewNode CreateTreeNode(FolderNode folder)
    {
        TreeViewNode node = new() { Content = folder };
        _treeNodes.Add(folder, node);
        folder.PropertyChanged += (_, _) => UpdateTreeNode(folder, node);
        UpdateTreeNode(folder, node);
        return node;
    }

    private void UpdateTreeNode(FolderNode folder, TreeViewNode node)
    {
        if (_isPageOpening)
        {
            _changedFolders.Add(folder);
            return;
        }

        var children = folder.Folders.Select(child => _treeNodes.GetValueOrDefault(child) ?? CreateTreeNode(child)).ToList();
        if (!node.Children.SequenceEqual(children))
        {
            var focusState = GetFocusState(Tree);
            var focused = GetFocusedElement() is TreeViewItem row ? Tree.NodeFromContainer(row) : null;

            // One by one, because a node collapses when its children are cleared.
            foreach (var removed in node.Children.Except(children).ToList())
            {
                node.Children.Remove(removed);
            }

            for (var i = 0; i < children.Count; i++)
            {
                if (i == node.Children.Count || node.Children[i] != children[i])
                {
                    if (node.Children.Contains(children[i]))
                    {
                        // The tree deselects a folder that moves, but Uno's only does it later.
                        Tree.SelectedNode = null;
                        node.Children.Remove(children[i]);
                    }

                    node.Children.Insert(i, children[i]);
                }
            }

            node.IsExpanded |= folder.Parent is null;
            SelectOpenFolder();
            if (focused is not null)
            {
                // The row of a folder that moved is a new one, and focus went elsewhere. When rows come or go above the open
                // folder, the tree moves focus to that one.
                Tree.UpdateLayout();
                if (Tree.ContainerFromNode(focused) is null)
                {
                    // Or it's out of view, because many rows came above it.
                    Tree.FindDescendant<TreeViewList>()?.ScrollIntoView(focused);
                    Tree.UpdateLayout();
                }

                (Tree.ContainerFromNode(focused) as Control ?? Tree).Focus(focusState);
#if HAS_UNO
                RepairArrowKeys();
#endif
            }
        }

        node.HasUnrealizedChildren = folder.CanExpand && children.Count == 0;
        if (folder.State is FolderState.Loaded or FolderState.Failed && children.Count == 0)
        {
            // Nothing to show. After an error, expanding it tries again.
            node.IsExpanded = false;
        }
    }

#if HAS_UNO
    // Uno's arrow keys go on from where the row was when it got the focus, so it gets it again after rows came or went above.
    // This can go once https://github.com/unoplatform/uno/pull/26867 is in the app's Uno version.
    private void RepairArrowKeys()
    {
        if (GetFocusedElement() is TreeViewItem { FocusState: var focusState } row)
        {
            // The same state again would do nothing.
            row.Focus(focusState == FocusState.Pointer ? FocusState.Keyboard : FocusState.Pointer);
            row.Focus(focusState);
        }
    }
#endif

    private void Tree_Expanding(TreeView sender, TreeViewExpandingEventArgs args) => _ = ((FolderNode)args.Node.Content).LoadAsync();

    private void Tree_ItemInvoked(TreeView sender, TreeViewItemInvokedEventArgs args)
    {
        if (args.InvokedItem is TreeViewNode { Content: FolderNode folder })
        {
            Open(() => ViewModel.Open(folder));
        }
    }

    // Screen readers select a folder instead of clicking it.
    private void Tree_SelectionChanged(TreeView sender, TreeViewSelectionChangedEventArgs args)
    {
        if (!_isShowing && Tree.SelectedNode is { Content: FolderNode folder } && folder != _shownPlace?.Folder)
        {
            Open(() => ViewModel.Open(folder));
        }
    }

    private void List_ItemClick(object sender, ItemClickEventArgs e) => Open(() => ViewModel.Open((ExplorerEntry)e.ClickedItem));

    private void List_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isShowing && List.SelectedItem is ExplorerEntry entry)
        {
            Open(() => ViewModel.Open(entry));
        }
    }

    private void SectionList_ItemClick(object sender, ItemClickEventArgs e) => Open(() => _sections.Choose((SectionItem)e.ClickedItem));

    private void SectionList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isShowing && SectionList.SelectedItem is SectionItem section)
        {
            Open(() => _sections.Choose(section));
        }
    }

    private void Open(Action open)
    {
        // A click also selects, but a page with unsaved changes should ask only once.
        if (_isOpenQueued)
        {
            return;
        }

        // Not right away: Uno selects the clicked row after its event, and fails when the list has other rows by then.
        _isOpenQueued = true;
        DispatcherQueue.TryEnqueue(() =>
        {
            _isOpenQueued = false;
            open();

            // Nothing opens if it's open already. Then the selection may be wrong now, for example after Ctrl+click.
            ShowSelection();
            ClosePane();
        });
    }

    private void ClosePane()
    {
        if (!IsWide)
        {
            TreePane.IsPaneOpen = false;
        }
    }

    // With many sections in a low window, they scroll. The tree keeps room for two folders and a half.
    private void NavigationPane_SizeChanged(object sender, SizeChangedEventArgs e) => SectionList.MaxHeight = Math.Max(0, e.NewSize.Height - 110);

    private void TreeButton_Click(object sender, RoutedEventArgs e) => TreePane.IsPaneOpen = !TreePane.IsPaneOpen;

    private void TreePane_PaneOpened(SplitView sender, object args)
    {
        BringPlaceIntoView();
        if (!IsWide)
        {
            var opened = Tree.SelectedNode is { } node ? Tree.ContainerFromNode(node) : SectionList.ContainerFromItem(SectionList.SelectedItem);
            (opened as Control ?? Tree).Focus(FocusState.Programmatic);
        }
    }

    // Closed without choosing anything
    private void TreePane_PaneClosed(SplitView sender, object args)
    {
        if (GetFocusedElement() is null || GetFocusState(NavigationPane) != FocusState.Unfocused)
        {
            TreeButton.Focus(FocusState.Programmatic);
        }
    }

    private void PathBar_ItemClicked(BreadcrumbBar sender, BreadcrumbBarItemClickedEventArgs args)
    {
        if (_shownPlace?.Folder.Path is { } path && args.Index < path.Count)
        {
            var folder = path[args.Index];
            Open(() => ViewModel.Open(folder));
        }
    }

    private void TryAgainButton_Click(object sender, RoutedEventArgs e)
    {
        // The button is about to go.
        List.IsTabStop = true;
        List.Focus(FocusState.Programmatic);
        _ = ViewModel.ReloadAsync();
    }

    private void AddShortcuts()
    {
        if (Keyboard.IsApple)
        {
            // Option with an arrow moves the caret there, so it's Command+[ as in Finder, and nothing for going up.
            // Top_PreviewKeyDown does it, because a KeyboardAccelerator ignores that key.
            return;
        }

        AddShortcut(VirtualKey.Left, VirtualKeyModifiers.Menu, Back_Invoked);
        AddShortcut(VirtualKey.Up, VirtualKeyModifiers.Menu, Up_Invoked);
        PreviewKeyDown += Shell_PreviewKeyDown;
    }

    private void AddShortcut(VirtualKey key, VirtualKeyModifiers modifiers, TypedEventHandler<KeyboardAccelerator, KeyboardAcceleratorInvokedEventArgs> invoked)
    {
        KeyboardAccelerator shortcut = new() { Key = key, Modifiers = modifiers };
        shortcut.Invoked += invoked;
        KeyboardAccelerators.Add(shortcut);
    }

    private void Back_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) => args.Handled = TryGoBack();

    private void Up_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) => args.Handled = TryOpenParent();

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

    // The list and the tree would only move focus up, and the shortcut gets nothing. A page keeps the key, which opens a ComboBox.
    private void Shell_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!e.Handled && e.Key == VirtualKey.Up && GetFocusState(PagePane) == FocusState.Unfocused && IsDown(VirtualKey.Menu))
        {
            e.Handled = TryOpenParent();
        }
    }

    private static bool IsDown(VirtualKey key) => InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    // While a dialog is open, the shortcut does nothing, but still counts as handled. Otherwise, a browser would go back
    // itself and leave the app.
    private bool TryGoBack()
    {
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

    private bool TryOpenParent()
    {
        if (_shownPlace is null || IsDialogOpen())
        {
            return false;
        }

        ViewModel.OpenParent();
        return true;
    }

    // On Uno, shortcuts work behind a dialog too.
    private bool IsDialogOpen() => VisualTreeHelper.GetOpenPopupsForXamlRoot(XamlRoot).Any(popup => popup.Child is ContentDialog);

    // A lower window may cover the open row. If it was out of view before, it stays there.
    private void List_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (List.SelectedItem is { } entry && List.ContainerFromItem(entry) is not null)
        {
            List.ScrollIntoView(entry);
        }
    }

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

    private void List_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        var (id, name) = args.Item switch
        {
            SectionItem section => (section.AutomationId, section.Title),
            ExplorerEntry entry => (entry.Id, entry.Title),
            _ => ("", ""),
        };
        args.ItemContainer.Tag = id;
        AutomationProperties.SetAutomationId(args.ItemContainer, id);
        AutomationProperties.SetName(args.ItemContainer, name);
        AutomationProperties.SetHelpText(args.ItemContainer, args.Item is ExplorerFolder ? Localizer.Instance["Folder"] : "");
#if HAS_UNO
        ForgetTextColor(args.ItemContainer);
#endif
    }

#if HAS_UNO
    // A row, or a button from code, remembers the text color it was made with. After a change between light and dark, nobody
    // could read it: https://github.com/unoplatform/uno/issues/24868
    private void ForgetTextColor(FrameworkElement element)
    {
        element.RequestedTheme = ActualTheme;
        element.RequestedTheme = ElementTheme.Default;
    }
#endif

    private Button CreateButton(SectionItem section)
    {
        Button button = new()
        {
            Width = 44,
            Height = 44,
            Content = new FontIcon { Glyph = section.Glyph, FontSize = 16 },
            Style = (Style)Application.Current.Resources["SubtleButtonStyle"],
        };
        AutomationProperties.SetAutomationId(button, section.AutomationId);
        AutomationProperties.SetName(button, section.Title);
        ToolTipService.SetToolTip(button, section.Title);
        button.Click += (_, _) => _sections.Choose(section);
#if HAS_UNO
        button.Loaded += (_, _) => ForgetTextColor(button);
#endif
        return button;
    }
}
