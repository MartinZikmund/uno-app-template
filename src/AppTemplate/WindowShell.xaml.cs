using AppTemplate.Core.Services;
using AppTemplate.Core.ViewModels;
using AppTemplate.Infrastructure;
using AppTemplate.Services.Navigation;
using AppTemplate.Services.Settings;
using AppTemplate.Services.Theming;
using AppTemplate.Shells;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml.Data;
using Uno.UI.Behaviors;
using Windows.Foundation.Metadata;

namespace AppTemplate;

public sealed partial class WindowShell : Page, IWindowShell
{
    private readonly IServiceScope _windowScope;
    private readonly Window _associatedWindow;
    private readonly SectionsViewModel _sections;
    private readonly IShell _shell;
    private readonly INavigationService _navigationService;
    private Frame _openFrame;
    private bool _isWindowClosed;
    private bool _isFullScreen;
    private IconSource? _titleBarIcon;

    public WindowShell(IServiceProvider serviceProvider, Window associatedWindow)
    {
        InitializeComponent();

        _windowScope = serviceProvider.CreateScope();
        var windowShellProvider = (WindowShellProvider)ServiceProvider.GetRequiredService<IWindowShellProvider>();
        windowShellProvider.SetShell(this, associatedWindow);

        ViewModel = ServiceProvider.GetRequiredService<WindowShellViewModel>();
        _sections = ServiceProvider.GetRequiredService<SectionsViewModel>();
        _shell = ServiceProvider.GetRequiredService<IShell>();
        ShellHost.Child = (UIElement)_shell;

        _navigationService = ServiceProvider.GetRequiredService<INavigationService>();
        _navigationService.Initialize();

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
        if (_shell.FillsWindow)
        {
            FillWindow();
        }

        ViewModel.PropertyChanged += ViewModel_PropertyChanged;

        _openFrame = RootFrame;
        _openFrame.Navigated += RootFrame_Navigated;
        _shell.RootFrameChanged += Shell_RootFrameChanged;
        Loading += WindowShell_Loading;
        Loaded += (_, _) => _sections.OpenFirst();
        Loaded += (_, _) => UpdateStatusBarForeground();
        ActualThemeChanged += (_, _) => UpdateStatusBarForeground();
        AppTitleBar.Loaded += (_, _) => UpdateTitleBarInput();
        AppTitleBar.SizeChanged += AppTitleBar_SizeChanged;
        SizeChanged += (_, _) => UpdateSubtitle();
        if (OperatingSystem.IsAndroid() || OperatingSystem.IsIOS())
        {
            Root.LayoutUpdated += (_, _) => RestoreBottomPadding();
        }

        UpdateWindowTitle();
        UpdateSubtitle();
    }

    /// <summary>
    /// Whether the app draws the window's title bar. Linux, the web and phones have none to draw into.
    /// </summary>
    public static bool HasTitleBar { get; } = AppWindowTitleBar.IsCustomizationSupported();

    public IServiceProvider ServiceProvider => _windowScope.ServiceProvider;

    public WindowShellViewModel ViewModel { get; }

    public Frame RootFrame => _shell.RootFrame;

    private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WindowShellViewModel.WindowTitle))
        {
            UpdateWindowTitle();
        }

        if (e.PropertyName == nameof(WindowShellViewModel.Title))
        {
            UpdateSubtitle();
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

    // A narrow window has room for the app's name only.
    // Not a visual state: WinUI's TitleBar crashes when a setter empties its subtitle.
    private void UpdateSubtitle() =>
        AppTitleBar.Subtitle = !_shell.ShowsTitle || ActualWidth < (double)Application.Current.Resources["MediumWindowWidth"] ? "" : ViewModel.Title;

    // TitleBar works out where its buttons and search box are before it lays them out again. In their new places, the
    // mouse then drags the window instead of using them. Queued, because this runs a layout pass.
    public void UpdateTitleBarInput()
    {
        if (!HasTitleBar)
        {
            return;
        }

        DispatcherQueue.TryEnqueue(() =>
        {
            if (!_isWindowClosed)
            {
                UpdateRoomForWindowButtons();
                UpdateRoomForTexts();
                AppTitleBar.RecomputeDragRegions();
            }
        });
    }

    // Part of TitleBar's template, so it may look different one day. Then the title bar just keeps its own widths.
    private Grid? TitleBarLayout =>
        VisualTreeHelper.GetChildrenCount(AppTitleBar) > 0 ? VisualTreeHelper.GetChild(AppTitleBar, 0) as Grid : null;

    // TitleBar keeps room for the window's buttons in pixels, so at 250 % it takes two and a half times too much.
    private void UpdateRoomForWindowButtons()
    {
        if (XamlRoot is { RasterizationScale: var scale }
            && TitleBarLayout?.ColumnDefinitions is [{ Width.IsAbsolute: true } start, .., { Width.IsAbsolute: true } end])
        {
            var titleBar = _associatedWindow.AppWindow.TitleBar;
            var isLeftToRight = AppTitleBar.FlowDirection == FlowDirection.LeftToRight;

            // The insets are negative in a minimised window.
            start.Width = new(Math.Max(0, isLeftToRight ? titleBar.LeftInset : titleBar.RightInset) / scale);
            end.Width = new(Math.Max(0, isLeftToRight ? titleBar.RightInset : titleBar.LeftInset) / scale);
        }
    }

    // TitleBar gives its texts all the room they want, so a long name would end up under the window's buttons. Without
    // content next to them, the last text gets the room that's left instead, and is shortened to it.
    private void UpdateRoomForTexts()
    {
        if (AppTitleBar.Content is null
            && TitleBarLayout is { ColumnDefinitions: var columns } layout
            && layout.Children.OfType<FrameworkElement>().FirstOrDefault(child => child.Name == "PART_TitleText") is { } title
            && Grid.GetColumn(title) is var column
            && column + 2 < columns.Count)
        {
            GridLength rest = new(1, GridUnitType.Star);
            var isTitleLast = string.IsNullOrEmpty(AppTitleBar.Subtitle);

            columns[column].Width = isTitleLast ? rest : GridLength.Auto;
            columns[column + 1].Width = isTitleLast ? GridLength.Auto : rest;
            columns[column + 2].Width = GridLength.Auto;
        }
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

    private void RootFrame_Navigated(object sender, Microsoft.UI.Xaml.Navigation.NavigationEventArgs e) => UpdateNavigation();

    private void Shell_RootFrameChanged(object? sender, EventArgs e)
    {
        _openFrame.Navigated -= RootFrame_Navigated;
        _openFrame = RootFrame;
        _openFrame.Navigated += RootFrame_Navigated;

        _navigationService.Initialize();
        UpdateNavigation();
    }

    private void UpdateNavigation()
    {
        ViewModel.NotifyCanGoBackChanged();
        _sections.UpdateSelection();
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
        _shell.RootFrameChanged -= Shell_RootFrameChanged;
        _openFrame.Navigated -= RootFrame_Navigated;
        ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
        ViewModel.ShowPage(null);

        // The pages unload after the shell and may still use their services. Low priority waits for all of them.
        Unloaded += (_, _) => DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, _windowScope.Dispose);
    }

    // The on-screen keyboard moves the window up. VisibleBoundsPadding then leaves out the bottom, and a text box down there
    // slides behind the keyboard, so this puts back what's missing. Remove it once Uno has fixed
    // https://github.com/unoplatform/uno/issues/28107.
    private void RestoreBottomPadding()
    {
        var isPadded = VisibleBoundsPadding.GetPaddingMask(Root).HasFlag(VisibleBoundsPadding.PaddingMask.Bottom);
        var missing = isPadded ? VisibleBoundsPadding.WindowPadding.Bottom - Root.Padding.Bottom : 0;
        ShellHost.Margin = new(0, 0, 0, Math.Max(0, missing));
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

        _associatedWindow.SetTitleBar(titleBar ?? (HasTitleBar ? AppTitleBar : null));
    }

    private void CustomizeWindow()
    {
#if WINDOWS || __DESKTOP__
        DesktopWindowSize.Attach(_associatedWindow, this);
#endif

        var titleBarContent = _shell.TitleBarContent;
        if (HasTitleBar)
        {
            _associatedWindow.ExtendsContentIntoTitleBar = true;
            _associatedWindow.AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
            _associatedWindow.SetTitleBar(AppTitleBar);
            AppTitleBar.Content = titleBarContent;
            if (!_shell.ShowsTitle)
            {
                AppTitleBar.Title = "";
            }

            if (titleBarContent is FrameworkElement content)
            {
                content.SizeChanged += (_, _) => UpdateTitleBarInput();
            }

            TitleBarEnd.Child = _shell.TitleBarEnd;
            TitleBarEnd.SizeChanged += (_, _) => UpdateTitleBarInput();
        }
        else
        {
            AppTitleBar.Visibility = Visibility.Collapsed;
            TitleBarContentRow.Child = titleBarContent;
        }

        // With a backdrop set, the macOS desktop head leaves stale frames on screen while scrolling and navigating
        // (https://github.com/unoplatform/uno/issues/24495), so the page keeps its own background there.
        if (_shell is Control { Background: not null })
        {
            SetBinding(BackgroundProperty, new Binding { Source = _shell, Path = new("Background") });
        }
        else if (ApiInformation.IsPropertyPresent("Microsoft.UI.Xaml.Window", "SystemBackdrop") && !OperatingSystem.IsMacOS())
        {
            _associatedWindow.SystemBackdrop = new MicaBackdrop();
            Background = null;
        }
    }

    // Puts the shell behind the title bar.
    private void FillWindow()
    {
        VisibleBoundsPadding.SetPaddingMask(Root, VisibleBoundsPadding.PaddingMask.None);
        Grid.SetRow(ShellHost, 0);
        Grid.SetRowSpan(ShellHost, 2);
        Canvas.SetZIndex(ShellHost, -1);

        if (HasTitleBar)
        {
            AppTitleBar.SizeChanged += (_, e) => _shell.OnTitleBarHeightChanged(e.NewSize.Height);
            _associatedWindow.AppWindow.Changed += HideTitleBarInFullScreen;
        }
    }

    private void HideTitleBarInFullScreen(AppWindow sender, AppWindowChangedEventArgs args)
    {
        var isFullScreen = sender.Presenter.Kind == AppWindowPresenterKind.FullScreen;
        if (args.DidPresenterChange && isFullScreen != _isFullScreen)
        {
            _isFullScreen = isFullScreen;
            AppTitleBar.Visibility = isFullScreen ? Visibility.Collapsed : Visibility.Visible;

            // Hidden, it would still take the mouse where it was, and open the window's menu instead of its icon.
            (AppTitleBar.IconSource, _titleBarIcon) = (_titleBarIcon, AppTitleBar.IconSource);
#if WINDOWS
            if (isFullScreen)
            {
                InputNonClientPointerSource.GetForWindowId(sender.Id).ClearRegionRects(NonClientRegionKind.Caption);
            }
#elif __DESKTOP__
            // Uno would leave the window's own buttons over the page, and a click on Settings would close the app.
            if (OperatingSystem.IsWindows())
            {
                sender.TitleBar.PreferredHeightOption = isFullScreen ? TitleBarHeightOption.Collapsed : TitleBarHeightOption.Tall;
            }
#endif
            _shell.OnTitleBarHeightChanged(isFullScreen ? 0 : AppTitleBar.ActualHeight);
        }
    }

    private void AppTitleBar_BackRequested(TitleBar sender, object args) => ViewModel.GoBack();
}
