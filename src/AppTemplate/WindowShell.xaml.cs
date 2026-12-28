using AppTemplate.Core.Navigation;
using AppTemplate.Core.Services;
using AppTemplate.Core.ViewModels;
using AppTemplate.Infrastructure;
using AppTemplate.Services.Navigation;
using AppTemplate.Services.Settings;
using AppTemplate.Services.Theming;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Windows.Foundation.Metadata;

namespace AppTemplate;

public sealed partial class WindowShell : Page, IWindowShell
{
    private readonly IServiceScope _windowScope;
    private readonly Window _associatedWindow;
    private readonly bool _hasTitleBar = AppWindowTitleBar.IsCustomizationSupported();
    private bool _isWindowClosed;

    public WindowShell(IServiceProvider serviceProvider, Window associatedWindow)
    {
        InitializeComponent();

        _windowScope = serviceProvider.CreateScope();
        var windowShellProvider = (WindowShellProvider)ServiceProvider.GetRequiredService<IWindowShellProvider>();
        windowShellProvider.SetShell(this, associatedWindow);

        var navigationService = ServiceProvider.GetRequiredService<INavigationService>();
        navigationService.Initialize();

        // Restore saved theme
        var settings = ServiceProvider.GetRequiredService<IAppPreferences>();
        var themeManager = ServiceProvider.GetRequiredService<IThemeManager>();
        themeManager.SetTheme(settings.Theme);

        _associatedWindow = associatedWindow;
#if WINDOWS || __DESKTOP__
        // Elsewhere the same window and shell can come back after Closed, for example with a new Android activity.
        _associatedWindow.Closed += OnWindowClosed;
#endif
        CustomizeWindow();

        ViewModel = ServiceProvider.GetRequiredService<WindowShellViewModel>();
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;

        InnerFrame.Navigated += InnerFrame_Navigated;
        Loading += WindowShell_Loading;
        Loaded += (_, _) => UpdateStatusBarForeground();
        ActualThemeChanged += (_, _) => UpdateStatusBarForeground();
        AppTitleBar.SizeChanged += AppTitleBar_SizeChanged;

        UpdateWindowTitle();
    }

    public IServiceProvider ServiceProvider => _windowScope.ServiceProvider;

    public WindowShellViewModel ViewModel { get; }

    public Frame RootFrame => InnerFrame;

    private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WindowShellViewModel.WindowTitle))
        {
            UpdateWindowTitle();
        }

        // Both can move what's in the title bar.
        if (e.PropertyName is nameof(WindowShellViewModel.CanGoBack) or nameof(WindowShellViewModel.Title))
        {
            UpdateTitleBarInput();
        }
    }

    private void AppTitleBar_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateTitleBarInput();

        // TitleBar writes its own title over the window's at its first layout, and when a narrow window gets wide again.
        UpdateWindowTitle();
    }

    // TitleBar works out where its buttons and search box are before it lays them out again. In their new places, the
    // mouse then drags the window instead of using them. Queued, because this runs a layout pass.
    private void UpdateTitleBarInput()
    {
        if (!_hasTitleBar)
        {
            return;
        }

        DispatcherQueue.TryEnqueue(() =>
        {
            if (!_isWindowClosed)
            {
                AppTitleBar.RecomputeDragRegions();
            }
        });
    }

    private void UpdateWindowTitle()
    {
        if (!_isWindowClosed)
        {
            _associatedWindow.Title =
                //#if (worktreeIdentity)
                // Worktree builds carry their own package identity; showing the worktree here is what
                // makes two simultaneously-running builds tellable apart in the taskbar and Alt-Tab.
                AppEnvironment.WorktreeName is { Length: > 0 } worktree ? $"{ViewModel.WindowTitle} — {worktree}" :
                //#endif
                ViewModel.WindowTitle;
        }
    }

    private void InnerFrame_Navigated(object sender, Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        ViewModel.NotifyCanGoBackChanged();
        UpdateNavigationViewSelection();
    }

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        // Another handler keeps the window open.
        if (args.Handled)
        {
            return;
        }

        _isWindowClosed = true;
        _associatedWindow.Closed -= OnWindowClosed;
        InnerFrame.Navigated -= InnerFrame_Navigated;
        ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
        ViewModel.ShowPage(null);

        // The pages unload after the shell and may still use their services. Low priority waits for all of them.
        Unloaded += (_, _) => DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, _windowScope.Dispose);
    }

    // The Android theme asks for dark status bar icons, which vanish against the dark theme.
    private void UpdateStatusBarForeground()
    {
#if __ANDROID__
        Windows.UI.ViewManagement.StatusBar.GetForCurrentView().ForegroundColor =
            ActualTheme == ElementTheme.Dark ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Black;
#endif
    }

    private void WindowShell_Loading(FrameworkElement sender, object args)
    {
        var windowShellProvider = (WindowShellProvider)ServiceProvider.GetRequiredService<IWindowShellProvider>();
        windowShellProvider.SetXamlRoot(XamlRoot ?? throw new InvalidOperationException("XamlRoot must be set."));

        // TitleBar keeps the places of its buttons in pixels, so they're wrong on a display with another scale.
        XamlRoot.Changed += (_, _) => UpdateTitleBarInput();

#if WINDOWS
        // WinUI's TitleBar throws when its first layout happens in a minimised window, so it waits until the window
        // opens.
        if (IsMinimized(_associatedWindow.AppWindow))
        {
            AppTitleBar.Visibility = Visibility.Collapsed;
            _associatedWindow.AppWindow.Changed += ShowTitleBarOnceOpen;
        }
#endif
    }

#if WINDOWS
    private void ShowTitleBarOnceOpen(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (!IsMinimized(sender))
        {
            sender.Changed -= ShowTitleBarOnceOpen;
            AppTitleBar.Visibility = Visibility.Visible;
        }
    }

    private static bool IsMinimized(AppWindow window)
        => window.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized };
#endif

    public void SetTitleBar(UIElement? titleBar)
    {
        if (_isWindowClosed)
        {
            return;
        }

        _associatedWindow.SetTitleBar(titleBar ?? (_hasTitleBar ? AppTitleBar : null));
    }

    private void CustomizeWindow()
    {
#if WINDOWS || __DESKTOP__
        DesktopWindowSize.Attach(_associatedWindow, this);
#endif

        if (_hasTitleBar)
        {
            _associatedWindow.ExtendsContentIntoTitleBar = true;
            _associatedWindow.AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
            _associatedWindow.SetTitleBar(AppTitleBar);
        }
        else
        {
            ShowButtonsInPage();
        }

        // With a backdrop set, the macOS desktop head leaves stale frames on screen while scrolling and navigating
        // (https://github.com/unoplatform/uno/issues/24495), so the page keeps its own background there.
        if (ApiInformation.IsPropertyPresent("Microsoft.UI.Xaml.Window", "SystemBackdrop") && !OperatingSystem.IsMacOS())
        {
            _associatedWindow.SystemBackdrop = new MicaBackdrop();
            Background = null;
        }
    }

    #region Navigation

    private void NavView_Loaded(object sender, RoutedEventArgs e)
        => NavigateToSection(NavigationSection.Main);

    // The back and menu buttons float over the page in minimal mode, and the Dev badge always does.
    private const double ButtonsRowHeight = 48;

    // Linux, WebAssembly and mobile have no title bar to extend into.
    private void ShowButtonsInPage()
    {
        AppTitleBar.Visibility = Visibility.Collapsed;
        PageRowBadge.Visibility = Visibility.Visible;
        NavView.IsBackButtonVisible = NavigationViewBackButtonVisible.Auto;
        NavView.IsPaneToggleButtonVisible = true;
        NavView.DisplayModeChanged += (_, _) => UpdateContentInset();

        // A window that starts out narrow never raises DisplayModeChanged, because Minimal is the default.
        UpdateContentInset();
    }

    private void UpdateContentInset()
    {
        var isRowInUse = NavView.DisplayMode == NavigationViewDisplayMode.Minimal || AppEnvironment.IsDevChannel;
        InnerFrame.Margin = new(0, isRowInUse ? ButtonsRowHeight : 0, 0, 0);
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer is not NavigationViewItem item)
        {
            return;
        }

        var tag = item.Tag?.ToString();
        if (tag is null && item == (NavigationViewItem)sender.SettingsItem)
        {
            tag = NavigationSection.Settings.ToString();
        }

        if (Enum.TryParse<NavigationSection>(tag, out var section))
        {
            NavigateToSection(section);
        }
    }

    private void NavigateToSection(NavigationSection section)
    {
        var nav = ServiceProvider.GetRequiredService<INavigationService>();
        switch (section)
        {
            case NavigationSection.Main:
                nav.Navigate<MainViewModel>();
                break;
            case NavigationSection.Settings:
                nav.Navigate<SettingsViewModel>();
                break;
            default:
                throw new NotSupportedException($"Navigation section not supported: {section}");
        }
    }

    private void NavView_BackRequested(NavigationView sender, NavigationViewBackRequestedEventArgs args)
    {
        var nav = ServiceProvider.GetRequiredService<INavigationService>();
        if (nav.GoBack())
        {
            UpdateNavigationViewSelection();
        }
    }

    private void AppTitleBar_BackRequested(TitleBar sender, object args)
    {
        var nav = ServiceProvider.GetRequiredService<INavigationService>();
        if (nav.GoBack())
        {
            UpdateNavigationViewSelection();
        }
    }

    private void AppTitleBar_PaneToggleRequested(TitleBar sender, object args)
        => NavView.IsPaneOpen = !NavView.IsPaneOpen;

    private void UpdateNavigationViewSelection()
    {
        var section = ServiceProvider.GetRequiredService<INavigationService>().CurrentSection;
        NavView.SelectedItem = section switch
        {
            NavigationSection.Main => MainNavItem,
            NavigationSection.Settings => NavView.SettingsItem,
            _ => NavView.SelectedItem,
        };
    }

    #endregion
}
