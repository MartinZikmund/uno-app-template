using System.Diagnostics.CodeAnalysis;
using AppTemplate.Core.Infrastructure;
using AppTemplate.Core.ViewModels;
using AppTemplate.Infrastructure;
using AppTemplate.Services.Localization;
using AppTemplate.Views;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI.Core;
using DispatcherQueuePriority = Microsoft.UI.Dispatching.DispatcherQueuePriority;

namespace AppTemplate.Shells;

/// <summary>
/// A tab for each open page, in the title bar where there is one. Phones show one tab at a time and list the others.
/// </summary>
public sealed partial class TabsShell : UserControl, IShell, ITabsView
{
    private readonly IWindowShellProvider _shellProvider;
    private readonly Dictionary<DocumentTab, Frame> _frames = [];

    // Those with ⌘. All others are accelerators.
    private readonly Dictionary<VirtualKey, Action> _commandShortcuts = [];

#if HAS_UNO
    // Gets the focus back before the next shortcut runs, see Top_PreviewKeyDown.
    private Control? _textBox;
#endif

    public TabsShell(TabsViewModel tabs, WindowShellViewModel window, IWindowShellProvider shellProvider)
    {
        _shellProvider = shellProvider;
        Tabs = tabs;
        Window = window;
        InitializeComponent();
        Root.Children.Remove(TabRow);

        PhoneRow.RegisterPropertyChangedCallback(VisibilityProperty, (_, _) => UpdateRow());
        UpdateRow();
        AddSections();
        AddShortcuts();

        Tabs.View = this;
        Tabs.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TabsViewModel.Active))
            {
                ShowActiveTab();
            }
        };
        ShowActiveTab();
    }

    public TabsViewModel Tabs { get; }

    public WindowShellViewModel Window { get; }

    public Frame RootFrame { get; private set; }

    public event EventHandler? RootFrameChanged;

    public UIElement TitleBarContent => TabRow;

    // The tab has the page's name.
    public bool ShowsTitle => false;

    // A new one each time, because a tab doesn't notice another glyph in the same one.
    public static IconSource CreateIcon(string glyph) => new FontIconSource { Glyph = glyph };

    public bool TryCloseWindow()
    {
#if WINDOWS || __DESKTOP__
        // Queued, because the click or the key that asks for it still needs the window.
        // A lambda, because WinUI throws when it gets a method of one of its own objects.
        return DispatcherQueue.TryEnqueue(() => _shellProvider.Window.Close());
#else
        return false;
#endif
    }

    public ViewModelBase? GetPage(DocumentTab tab) =>
        (_frames.GetValueOrDefault(tab)?.Content as IViewBase)?.ViewModel as ViewModelBase;

    public void RemovePages(DocumentTab tab)
    {
        if (_frames.Remove(tab, out var frame))
        {
            Pages.Children.Remove(frame);
        }

        // TabView may have selected a tab far away by now: it skips those it hasn't laid out, such as all new ones on phones.
        TabView.SelectedItem = Tabs.Active;
    }

    [MemberNotNull(nameof(RootFrame))]
    private void ShowActiveTab()
    {
        var previous = RootFrame;
        if (!_frames.TryGetValue(Tabs.Active, out var active))
        {
            var tab = Tabs.Active;
            active = new();
            active.Navigated += (_, e) => tab.OnNavigated(active.BackStackDepth, e.NavigationMode);
            _frames.Add(tab, active);
            Pages.Children.Add(active);
        }

        // Hiding the page with the focus would send it to the title bar.
        var focused = previous is null ? null : GetFocusedControl(previous);

        foreach (var frame in _frames.Values)
        {
            frame.Visibility = frame == active ? Visibility.Visible : Visibility.Collapsed;
        }

        var needsFocus = focused is not null;
        if (needsFocus)
        {
            previous!.Tag = focused;
            needsFocus = active.Tag is not Control last || !last.Focus(FocusState.Programmatic);
        }

        RootFrame = active;
        TabView.SelectedItem = Tabs.Active;
        TabList.SelectedItem = Tabs.Active;
        BringActiveTabIntoView(needsFocus);
        RootFrameChanged?.Invoke(this, EventArgs.Empty);
    }

    private Control? GetFocusedControl(Frame frame)
    {
        var focused = XamlRoot is null ? null : FocusManager.GetFocusedElement(XamlRoot) as Control;
        for (DependencyObject? parent = focused; parent is not null; parent = VisualTreeHelper.GetParent(parent))
        {
            if (parent == frame)
            {
                return focused;
            }
        }

        return null;
    }

    // TabView only does this for a tab it has laid out already, and not when the row gets narrower. So wait for the layout.
    private void BringActiveTabIntoView(bool needsFocus = false)
        => DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            // A tab outside the row has no container yet, and only the list inside TabView can scroll to it.
            if (FindList(TabView) is { } list)
            {
                list.ScrollIntoView(Tabs.Active);
                list.UpdateLayout();
            }

            var tab = TabView.ContainerFromItem(Tabs.Active) as Control;
            tab?.StartBringIntoView();

            // A page with nothing to focus leaves it to its tab.
            if (needsFocus && !RootFrame.Focus(FocusState.Programmatic))
            {
                tab?.Focus(FocusState.Programmatic);
            }
        });

    private static ListView? FindList(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if ((child as ListView ?? FindList(child)) is { } list)
            {
                return list;
            }
        }

        return null;
    }

    // While a tab is moved, TabView selects another one for a moment. So look once it's done.
    private void TabView_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => DispatcherQueue.TryEnqueue(() =>
        {
            if (TabView.SelectedItem is DocumentTab tab)
            {
                Tabs.Activate(tab);
            }
        });

    private void TabView_TabCloseRequested(TabView sender, TabViewTabCloseRequestedEventArgs args)
        => Tabs.Close((DocumentTab)args.Item);

    private void TabView_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // The new tab button moves with it.
        _shellProvider.Shell.UpdateTitleBarInput();
        BringActiveTabIntoView();
    }

    private void TabListFlyout_Opening(object? sender, object e) => TabList.SelectedItem = Tabs.Active;

    private void TabList_ItemClick(object sender, ItemClickEventArgs e)
    {
        TabListFlyout.Hide();
        Tabs.Activate((DocumentTab)e.ClickedItem);
    }

    private void AddSections()
    {
        MenuFlyout menu = new();
        foreach (var section in Tabs.Sections)
        {
            MenuFlyoutItem item = new()
            {
                Text = section.Title,
                Icon = new FontIcon { Glyph = section.Glyph },
                // 44, plus the margins inside
                MinHeight = 48,
            };
            AutomationProperties.SetAutomationId(item, section.AutomationId);
            item.Click += (_, _) => Tabs.OpenSection(section);
            menu.Items.Add(item);
        }

        SectionsButton.Flyout = menu;
        SectionsButton.Visibility = Tabs.NeedsMenu ? Visibility.Visible : Visibility.Collapsed;

        foreach (var section in Tabs.FooterSections)
        {
            var button = CreateButton(section, "TabRowButtonStyle", new FontIcon { FontSize = 16, Glyph = section.Glyph });
            ToolTipService.SetToolTip(button, section.Title);
            FooterSections.Children.Add(button);
        }

        foreach (var section in Tabs.NeedsMenu ? Tabs.Sections : Tabs.FooterSections)
        {
            TabListSections.Children.Add(CreateListButton(section));
        }
    }

    private Button CreateListButton(SectionItem section)
    {
        StackPanel content = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
        content.Children.Add(new FontIcon { FontSize = 16, Glyph = section.Glyph });
        content.Children.Add(new TextBlock { Text = section.Title });

        var button = CreateButton(section, "TabListButtonStyle", content);
        button.Click += (_, _) => TabListFlyout.Hide();
        return button;
    }

    private Button CreateButton(SectionItem section, string style, UIElement content)
    {
        Button button = new() { Content = content, Style = (Style)Resources[style] };
        AutomationProperties.SetAutomationId(button, section.AutomationId);
        AutomationProperties.SetName(button, section.Title);
        button.Click += (_, _) => Tabs.OpenSection(section);
        return button;
    }

    // On the whole window, because the row with the tabs is in the title bar. Browsers keep some of these for themselves.
    private void AddShortcuts()
    {
        var window = (UIElement)_shellProvider.Shell;
        window.KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden;

#if HAS_UNO
        if (Keyboard.IsApple)
        {
            LeaveCommandWToTabs();
            Loaded += (_, _) => ListenForCommandKey();
        }
#endif

        AddShortcut(VirtualKey.T, Tabs.NewTab);
        AddShortcut(VirtualKey.W, () => Tabs.Close(Tabs.Active));

        for (var i = 0; i < 8; i++)
        {
            var index = i;
            AddShortcut(VirtualKey.Number1 + index, () => Tabs.ActivateAt(index));
        }

        // The last one, however many there are, as in browsers
        AddShortcut(VirtualKey.Number9, () => Tabs.ActivateAt(Tabs.Tabs.Count - 1));

        // Not an accelerator, because Uno moves the focus with Ctrl+Tab before it looks for one.
        window.KeyDown += (_, e) =>
        {
            if (e.Key == VirtualKey.Tab && IsDown(VirtualKey.Control) && !IsDialogOpen())
            {
                e.Handled = true;
                Tabs.ActivateNext(IsDown(VirtualKey.Shift) ? -1 : 1);
            }
        };

        static bool IsDown(VirtualKey key) => InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

        void AddShortcut(VirtualKey key, Action action)
        {
            // Uno ignores accelerators with ⌘ in a text box: https://github.com/unoplatform/uno/issues/28124
            if (Keyboard.IsApple)
            {
                _commandShortcuts.Add(key, action);
                return;
            }

            KeyboardAccelerator shortcut = new() { Modifiers = VirtualKeyModifiers.Control, Key = key };
            shortcut.Invoked += (_, args) =>
            {
                args.Handled = true;
                Run(action);
            };
            window.KeyboardAccelerators.Add(shortcut);
        }
    }

    // Only the desktop has menus.
    static partial void LeaveCommandWToTabs();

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

    // Not KeyDown, because a text box goes by the key's place: on a French keyboard, it would undo with ⌘W.
    private void Top_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var key = Keyboard.GetKey(e);
        if (e.Handled || Keyboard.GetModifiers(e) != VirtualKeyModifiers.Windows
            || !_commandShortcuts.TryGetValue(key, out var action))
        {
            return;
        }

        e.Handled = true;

        // Uno's text boxes act on it all the same, by its place, and with a French ⌘W, the last typing would be lost: in this
        // tab, in the next one or in a dialog. So the focus is elsewhere until the key press is over.
        // This can go once https://github.com/unoplatform/uno/issues/27026 is fixed.
        var focused = FocusManager.GetFocusedElement(XamlRoot!);
        if (key != e.Key && focused is TextBox or PasswordBox or RichEditBox)
        {
            _textBox = (Control)focused;
            IsTabStop = true;
            Focus(FocusState.Programmatic);
        }

        // All of them wait, so that they run in the order somebody pressed them.
        var isDialogOpen = IsDialogOpen();
        DispatcherQueue.TryEnqueue(() =>
        {
            _textBox?.Focus(FocusState.Programmatic);
            _textBox = null;
            IsTabStop = false;

            if (!isDialogOpen)
            {
                Run(action);
            }
        });
    }
#endif

    // Shortcuts do nothing while a dialog is open, but still count as handled. Otherwise, a browser would take Ctrl+W or ⌘W
    // and close an installed app.
    private void Run(Action action)
    {
        if (!IsDialogOpen())
        {
            action();
        }
    }

    // On Uno, shortcuts work behind a dialog too. Everywhere, the focus stays in the window when the dialog has nothing to
    // focus, and so do the keys.
    private bool IsDialogOpen() =>
        VisualTreeHelper.GetOpenPopupsForXamlRoot(XamlRoot).Any(popup => popup.Child is ContentDialog);

    // Not in the visual states: once the row is in the title bar, a setter changes it only the first time.
    private void UpdateRow()
    {
        var isPhone = PhoneRow.Visibility == Visibility.Visible;
        TabRow.Visibility = isPhone ? Visibility.Collapsed : Visibility.Visible;

        // This color is also behind the system's own bars, and on phones one of them is right below the page.
        SetBinding(BackgroundProperty, new Binding { Source = isPhone ? Pages : TabRow, Path = new("Background") });

#if HAS_UNO
        // Tabs opened while the row was hidden have no width in Uno. Another mode makes it set them all again.
        if (!isPhone)
        {
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
            {
                TabView.TabWidthMode = TabViewWidthMode.SizeToContent;
                TabView.TabWidthMode = TabViewWidthMode.Equal;

                // The other mode also limits the row to its width right now, and that would stay.
                FindList(TabView)?.ClearValue(MaxWidthProperty);
            });
        }
#endif
    }

    private Visibility GetBackVisibility(bool canGoBack)
        => !WindowShell.HasTitleBar && canGoBack ? Visibility.Visible : Visibility.Collapsed;

    private Visibility GetRowBadgeVisibility()
        => !WindowShell.HasTitleBar && AppEnvironment.IsDevChannel ? Visibility.Visible : Visibility.Collapsed;

    private string GetTabListName(int count) => string.Format(Localizer.Instance["OpenTabsFormat"], count);
}
