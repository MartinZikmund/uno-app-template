using AppTemplate.Core.Commands;
using AppTemplate.Core.ViewModels;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;
#if HAS_UNO
using Windows.UI.ViewManagement;
#endif

namespace AppTemplate.Shells;

/// <summary>
/// Menus with a row of commands below them. On phones, all menus are behind one button, and the commands are at the
/// bottom. Everything in them comes from <see cref="AppCommands"/>.
/// </summary>
public sealed partial class MenuShell : UserControl, IShell, IClosableWindow
{
    // 44, plus the margins inside
    private const double TouchItemHeight = 48;

    private readonly IWindowShellProvider _windowProvider;
    private readonly SectionsViewModel _sections;

    public MenuShell(
        AppCommands commands,
        MenuViewModel menu,
        SectionsViewModel sections,
        WindowShellViewModel window,
        IWindowShellProvider windowProvider)
    {
        _windowProvider = windowProvider;
        _sections = sections;
        ViewModel = menu;
        Window = window;
        InitializeComponent();
        commands.Window = this;

        AddShortcuts();
        ShowCommands();
        ViewModel.PropertyChanged += (_, _) => ShowCommands();
        _sections.PropertyChanged += (_, _) => MarkOpenSection();
#if HAS_UNO
        MakeWayForKeyboard();
#endif
    }

    public MenuViewModel ViewModel { get; }

    public WindowShellViewModel Window { get; }

    public Frame RootFrame => PageFrame;

    private Visibility BadgeVisibility => WindowShell.HasTitleBar ? Visibility.Collapsed : Visibility.Visible;

    void IClosableWindow.Close() => _windowProvider.Window.Close();

    private Visibility GetBackVisibility(bool canGoBack) =>
        canGoBack && !WindowShell.HasTitleBar ? Visibility.Visible : Visibility.Collapsed;

    private void ShowCommands()
    {
        var menus = ViewModel.Menus;
        MenuBar.Items.UpdateTo(menus, (item, menu) => Equals(item.Tag, menu.Id), CreateMenu);
        PhoneMenu.Items.Clear();
        foreach (var (item, menu, accessKey) in MenuBar.Items.Zip(menus, AccessKeys.Pick(menus.Select(menu => menu.Title))))
        {
            SetAccessKey(item, accessKey);

            // One by one, because MenuBarItem ignores Clear: https://github.com/microsoft/microsoft-ui-xaml/issues/8106
            while (item.Items.Count > 0)
            {
                item.Items.RemoveAt(item.Items.Count - 1);
            }

            AddItems(item.Items, menu);

            MenuFlyoutSubItem phoneItem = new() { Text = menu.Title, MinHeight = TouchItemHeight };
            AutomationProperties.SetAutomationId(phoneItem, $"{menu.Id}Menu");
            AddItems(phoneItem.Items, menu, TouchItemHeight);
            PhoneMenu.Items.Add(phoneItem);
        }

        ShowButtons(CommandBar.PrimaryCommands, ViewModel.Bar, CreateButton);
        ShowButtons(CommandBarEnd.Children, ViewModel.BarEnd, CreateEndButton);
        ShowButtons(PhoneBarButtons.Children, ViewModel.PhoneBar, CreatePhoneButton);
        ArrangePhoneBar();
        QueueMoreMenu();
        MarkOpenSection();
    }

    private static void ShowButtons<T>(IList<T> buttons, List<AppCommand> commands, Func<AppCommand, AppBarButton> create)
        where T : class
    {
        buttons.UpdateTo(commands, (button, command) => ((AppBarButton)(object)button).Tag == command, command => (T)(object)create(command));

        // The same page can be open again, with a new view model.
        foreach (var button in buttons.Cast<AppBarButton>())
        {
            button.Command = ((AppCommand)button.Tag).Command;
        }
    }

    // All buttons get the same width.
    private void ArrangePhoneBar()
    {
        PhoneBarButtons.ColumnDefinitions.Clear();
        foreach (var button in PhoneBarButtons.Children.Cast<FrameworkElement>())
        {
            Grid.SetColumn(button, PhoneBarButtons.ColumnDefinitions.Count);
            PhoneBarButtons.ColumnDefinitions.Add(new());
        }
    }

    private void CommandBar_DynamicOverflowItemsChanging(CommandBar sender, DynamicOverflowItemsChangingEventArgs args) => QueueMoreMenu();

    // Once CommandBar has laid out its commands and knows which ones don't fit
    private void QueueMoreMenu() => DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, FillMoreMenu);

    private void FillMoreMenu()
    {
        MoreMenu.Items.Clear();
        foreach (var button in CommandBar.PrimaryCommands.OfType<AppBarButton>().Where(button => button.IsInOverflow))
        {
            var command = (AppCommand)button.Tag;
            var item = CreateItem(command);
            item.Icon = new FontIcon { Glyph = command.Glyph };
            MoreMenu.Items.Add(item);
        }

        MoreButton.Visibility = MoreMenu.Items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        MarkOpenSection();
    }

    private void AddItems(IList<MenuFlyoutItemBase> items, AppMenu menu, double minHeight = 0)
    {
        var accessKeys = AccessKeys.Pick(menu.Groups.SelectMany(group => group).Select(command => command.Title));
        var index = 0;
        foreach (var group in menu.Groups)
        {
            if (index > 0)
            {
                items.Add(new MenuFlyoutSeparator());
            }

            foreach (var command in group)
            {
                items.Add(CreateItem(command, accessKeys[index++], minHeight));
            }
        }
    }

    private MenuFlyoutItem CreateItem(AppCommand command, string accessKey = "", double minHeight = 0)
    {
        MenuFlyoutItem item;
        if (command.Section is { } section)
        {
            ToggleMenuFlyoutItem sectionItem = new() { Tag = section };

            // The click has just turned the mark around, also when the section was open already.
            sectionItem.Click += (_, _) => MarkOpenSection();
            item = sectionItem;
        }
        else
        {
            item = new();
        }

        item.Text = command.Title;
        item.Command = command.Command;
        SetAccessKey(item, accessKey);
        item.MinHeight = minHeight;
        AutomationProperties.SetAutomationId(item, $"{command.Id}MenuItem");
        if (command.Shortcut?.GetMenuText() is { } keys)
        {
            // Only the text. AddShortcuts has the real ones.
            item.KeyboardAcceleratorTextOverride = keys;
            AutomationProperties.SetAcceleratorKey(item, keys);
        }

        return item;
    }

    private static MenuBarItem CreateMenu(AppMenu menu)
    {
        MenuBarItem item = new() { Title = menu.Title, Tag = menu.Id };
        AutomationProperties.SetAutomationId(item, $"{menu.Id}Menu");
        return item;
    }

    private static AppBarButton CreateButton(AppCommand command)
    {
        AppBarButton button = new()
        {
            Label = command.Title,
            Icon = new FontIcon { Glyph = command.Glyph },
            Tag = command,
        };
        AutomationProperties.SetAutomationId(button, $"{command.Id}Item");
        return button;
    }

    private static AppBarButton CreateEndButton(AppCommand command)
    {
        var button = CreateButton(command);
        button.LabelPosition = CommandBarLabelPosition.Collapsed;
        button.Width = button.Height = TouchItemHeight;
        ToolTipService.SetToolTip(button, command.Title);
        return button;
    }

    private static AppBarButton CreatePhoneButton(AppCommand command)
    {
        var button = CreateButton(command);
        button.HorizontalAlignment = HorizontalAlignment.Stretch;
        button.Width = double.NaN;
        return button;
    }

    // Uno has no access keys yet: https://github.com/unoplatform/uno/issues/17130
    private static void SetAccessKey(UIElement element, string accessKey)
    {
#if !HAS_UNO
        element.AccessKey = accessKey;
#endif
    }

    private void MarkOpenSection()
    {
        var items = MenuBar.Items.SelectMany(menu => menu.Items)
            .Concat(PhoneMenu.Items.OfType<MenuFlyoutSubItem>().SelectMany(menu => menu.Items))
            .Concat(MoreMenu.Items);
        foreach (var item in items.OfType<ToggleMenuFlyoutItem>())
        {
            item.IsChecked = item.Tag == _sections.Selected;
        }
    }

    // Here, not on the menu items: those are hidden in a narrow window, and WinUI then ignores their shortcuts.
    private void AddShortcuts()
    {
        foreach (var shortcut in ViewModel.Shortcuts.Where(shortcut => !shortcut.HasCommandKey))
        {
            KeyboardAccelerator accelerator = new() { Key = shortcut.VirtualKey, Modifiers = shortcut.Modifiers };
            accelerator.Invoked += (_, args) => args.Handled = TryRun(shortcut);
            KeyboardAccelerators.Add(accelerator);
        }

#if HAS_UNO
        if (ViewModel.Shortcuts.Exists(shortcut => shortcut.HasCommandKey))
        {
            Loaded += (_, _) => ListenForCommandKey();
        }
#endif
    }

    // While a dialog is open, shortcuts do nothing. They count as handled then, or a browser would go back itself.
    private bool TryRun(Shortcut shortcut) => IsDialogOpen() || (!IsForTextBox(shortcut) && ViewModel.TryRun(shortcut));

    private bool IsDialogOpen() =>
        VisualTreeHelper.GetOpenPopupsForXamlRoot(XamlRoot).Any(popup => popup.Child is ContentDialog);

    // A text box cuts, copies and pastes itself, but doesn't mark the key as handled.
    private bool IsForTextBox(Shortcut shortcut) =>
        shortcut.IsForClipboard && FocusManager.GetFocusedElement(XamlRoot!) is TextBox or PasswordBox or RichEditBox;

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

        top.KeyDown -= Top_KeyDown;
        top.KeyDown += Top_KeyDown;
    }

    // Not PreviewKeyDown, so that a text box gets ⌘+Z first.
    private void Top_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        var pressed = Shortcut.From(e);
        if (!e.Handled && pressed.HasCommandKey && ViewModel.Shortcuts.Contains(pressed))
        {
            e.Handled = TryRun(pressed);
        }
    }

    // The on-screen keyboard leaves little room for the page. With a hardware keyboard, Android reports its navigation
    // bar as one too, hence the minimum height.
    private void MakeWayForKeyboard()
    {
        Loaded += (_, _) =>
        {
            InputPane.GetForCurrentView().Showing += OnKeyboardChanged;
            InputPane.GetForCurrentView().Hiding += OnKeyboardChanged;

            // It may have closed while nobody listened.
            OnKeyboardChanged(InputPane.GetForCurrentView(), null);
        };
        Unloaded += (_, _) =>
        {
            InputPane.GetForCurrentView().Showing -= OnKeyboardChanged;
            InputPane.GetForCurrentView().Hiding -= OnKeyboardChanged;
        };
    }

    private void OnKeyboardChanged(InputPane sender, InputPaneVisibilityEventArgs? args) =>
        PhoneBarButtons.Visibility = sender.OccludedRect.Height > 120 ? Visibility.Collapsed : Visibility.Visible;
#endif
}
