using AppTemplate.Core.Infrastructure;
using AppTemplate.Core.ViewModels;
using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Windows.System;
using Windows.System.Profile;

namespace AppTemplate.Shells;

/// <summary>
/// For TVs, kiosks and children: the app starts with big tiles, one for each section, and Back returns to them. The tiles
/// are a page of their own, <see cref="Views.StartView"/>. See docs/tiles-shell.md.
/// </summary>
public sealed partial class TilesShell : UserControl, IShell
{
    private readonly WindowShellViewModel _window;
    private readonly LastInput _lastInput = new(isPointer: OperatingSystem.IsIOS() || (OperatingSystem.IsAndroid() && !IsAndroidTv));
    private readonly PointerEventHandler _pointerPressed;

    public TilesShell(WindowShellViewModel window)
    {
        InitializeComponent();
        _window = window;
        PageHost.Initialize(window);
        RootFrame.Navigated += RootFrame_Navigated;
        _pointerPressed = (_, _) => _lastInput.OnPointer();
        Loaded += TilesShell_Loaded;

        if (IsAndroidTv)
        {
            // Some TVs cut off the edges of the picture. Apple TV reports it as a safe area instead.
            Root.Padding = new(48, 27, 48, 27);
        }
    }

    public static bool IsAndroidTv { get; } = OperatingSystem.IsAndroid() && AnalyticsInfo.DeviceForm == "Television";

    public Frame RootFrame => PageHost.Frame;

    private void TilesShell_Loaded(object sender, RoutedEventArgs e)
    {
        // Not only the shell, because the title bar has a back button and can have the focus.
        var window = XamlRoot!.Content!;

        // On Uno, dialogs and menus are next to the window's content, not in it. The top element gets the input of them all.
        var top = window.FindAscendants().OfType<UIElement>().LastOrDefault() ?? window;

        // Buttons mark both as handled, so ask for the handled ones too, or be earlier.
        top.RemoveHandler(PointerPressedEvent, _pointerPressed);
        top.AddHandler(PointerPressedEvent, _pointerPressed, handledEventsToo: true);
        top.PreviewKeyDown -= Top_PreviewKeyDown;
        top.PreviewKeyDown += Top_PreviewKeyDown;

        // Android and tvOS report their Back button to NavigationService themselves.
        if (!OperatingSystem.IsAndroid() && !OperatingSystem.IsTvOS())
        {
            window.KeyDown -= Window_KeyDown;
            window.KeyDown += Window_KeyDown;
        }
    }

    private void Top_PreviewKeyDown(object sender, KeyRoutedEventArgs e) => _lastInput.OnKey(e.OriginalKey, IsTextBox(e.OriginalSource));

    private void Window_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        var isBack = e.OriginalKey switch
        {
            VirtualKey.GoBack or VirtualKey.GamepadB => true,
            // In a text box, people want to leave the text box, not the page.
            VirtualKey.Escape => !IsTextBox(e.OriginalSource),
            _ => false,
        };

        if (isBack && GetOpenDialog() is not null)
        {
            // Otherwise, a browser would go back itself and leave the app.
            e.Handled = e.OriginalKey == VirtualKey.GoBack;
        }
        else if (isBack && _window.CanGoBack)
        {
            e.Handled = true;
            _window.GoBack();
        }
    }

    private static bool IsTextBox(object element) => element is TextBox or PasswordBox or RichEditBox;

    // A dialog without a button leaves the focus behind it.
    private ContentDialog? GetOpenDialog() =>
        VisualTreeHelper.GetOpenPopupsForXamlRoot(XamlRoot).Select(popup => popup.Child).OfType<ContentDialog>().FirstOrDefault();

    private DependencyObject? GetFocusedElement() => XamlRoot is null ? null : FocusManager.GetFocusedElement(XamlRoot) as DependencyObject;

    // The tile that had the focus is gone. With keys, the way on starts in the page. After a touch, a text box there would open
    // the on-screen keyboard.
    private void RootFrame_Navigated(object sender, NavigationEventArgs e)
    {
        if (e.Content is not Page page)
        {
            return;
        }

        page.Loaded += Page_Loaded;
        if (_lastInput.IsPointer && !WindowShell.HasTitleBar && RootFrame.CanGoBack)
        {
            page.Loading += Page_Loading;
        }
    }

    // If nothing has the focus, Uno gives it to the page's first control, and that opens the keyboard too. So the back button
    // gets it: https://github.com/unoplatform/uno/issues/28091
    private void Page_Loading(FrameworkElement sender, object args)
    {
        sender.Loading -= Page_Loading;
        if (GetFocusedElement() is null)
        {
            (FocusManager.FindFirstFocusableElement(PageHost) as UIElement)?.Focus(FocusState.Programmatic);
        }
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        var page = (Page)sender;
        page.Loaded -= Page_Loaded;
        MoveFocusInto(page);
    }

    private void MoveFocusInto(Page page)
    {
        if (GetOpenDialog() is { } dialog)
        {
            // The page opened it while loading. It keeps the focus until it closes.
            dialog.Closed += Dialog_Closed;
        }
        else if (!_lastInput.IsPointer && (GetFocusedElement() is not { } focused || !focused.FindAscendants().Contains(page)))
        {
            (FocusManager.FindFirstFocusableElement(page) as UIElement)?.Focus(FocusState.Programmatic);
        }
    }

    private void Dialog_Closed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        sender.Closed -= Dialog_Closed;
        if (RootFrame.Content is Page page)
        {
            MoveFocusInto(page);
        }
    }
}
