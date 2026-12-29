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
    private readonly List<(ToggleMenuFlyoutItem Item, SectionItem Section)> _sectionItems = [];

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
        _sectionItems.Clear();
        MenuBar.Items.Clear();
        PhoneMenu.Items.Clear();
        foreach (var (menu, accessKey) in ViewModel.Menus.Zip(AccessKeys.Pick(ViewModel.Menus.Select(menu => menu.Title))))
        {
            MenuBarItem item = new() { Title = menu.Title };
            SetAccessKey(item, accessKey);
            AutomationProperties.SetAutomationId(item, $"{menu.Id}Menu");
            AddItems(item.Items, menu);
            MenuBar.Items.Add(item);

            MenuFlyoutSubItem phoneItem = new() { Text = menu.Title, MinHeight = TouchItemHeight };
            AutomationProperties.SetAutomationId(phoneItem, $"{menu.Id}Menu");
            AddItems(phoneItem.Items, menu, TouchItemHeight);
            PhoneMenu.Items.Add(phoneItem);
        }

        CommandBar.PrimaryCommands.Clear();
        foreach (var command in ViewModel.Bar)
        {
            CommandBar.PrimaryCommands.Add(CreateButton(command));
        }

        QueueMoreMenu();

        CommandBarEnd.Children.Clear();
        foreach (var command in ViewModel.BarEnd)
        {
            var button = CreateButton(command);
            button.LabelPosition = CommandBarLabelPosition.Collapsed;
            button.Width = button.Height = TouchItemHeight;
            ToolTipService.SetToolTip(button, command.Title);
            CommandBarEnd.Children.Add(button);
        }

        PhoneBarButtons.Children.Clear();
        PhoneBarButtons.ColumnDefinitions.Clear();
        foreach (var command in ViewModel.PhoneBar)
        {
            var button = CreateButton(command);
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.Width = double.NaN;
            Grid.SetColumn(button, PhoneBarButtons.ColumnDefinitions.Count);
            PhoneBarButtons.ColumnDefinitions.Add(new());
            PhoneBarButtons.Children.Add(button);
        }

        MarkOpenSection();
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
            ToggleMenuFlyoutItem sectionItem = new();
            _sectionItems.Add((sectionItem, section));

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
        if (command.Shortcut is { } shortcut)
        {
            // Only the text. AddShortcuts has the real ones.
            item.KeyboardAcceleratorTextOverride = $"{shortcut}";
            AutomationProperties.SetAcceleratorKey(item, $"{shortcut}");
        }

        return item;
    }

    private static AppBarButton CreateButton(AppCommand command)
    {
        AppBarButton button = new()
        {
            Label = command.Title,
            Icon = new FontIcon { Glyph = command.Glyph },
            Command = command.Command,
            Tag = command,
        };
        AutomationProperties.SetAutomationId(button, $"{command.Id}Item");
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
        foreach (var (item, section) in _sectionItems)
        {
            item.IsChecked = section == _sections.Selected;
        }
    }

    // Here, not on the menu items: those are hidden in a narrow window, and WinUI then ignores their shortcuts.
    private void AddShortcuts()
    {
        foreach (var shortcut in ViewModel.Shortcuts)
        {
            KeyboardAccelerator accelerator = new() { Key = shortcut.VirtualKey, Modifiers = shortcut.Modifiers };
            accelerator.Invoked += (_, args) => args.Handled = !IsDialogOpen() && ViewModel.TryRun(shortcut);
            KeyboardAccelerators.Add(accelerator);
        }
    }

    // On Uno, shortcuts work behind a dialog too.
    private bool IsDialogOpen() =>
        VisualTreeHelper.GetOpenPopupsForXamlRoot(XamlRoot).Any(popup => popup.Child is ContentDialog);

#if HAS_UNO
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
