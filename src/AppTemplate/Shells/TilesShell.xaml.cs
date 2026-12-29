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
    private bool _isPointerUsed;

    public TilesShell(WindowShellViewModel window)
    {
        InitializeComponent();
        _window = window;
        PageHost.Initialize(window);
        RootFrame.Navigating += RootFrame_Navigating;
        RootFrame.Navigated += RootFrame_Navigated;

        if (IsAndroidTv)
        {
            // Some TVs cut off the edges of the picture. Apple TV reports it as a safe area instead.
            Root.Padding = new(48, 27, 48, 27);
        }

        // Android and tvOS report their Back button to NavigationService themselves.
        if (!OperatingSystem.IsAndroid() && !OperatingSystem.IsTvOS())
        {
            Loaded += (_, _) =>
            {
                // Not only the shell, because the focus may be in the title bar.
                XamlRoot!.Content!.KeyDown -= Window_KeyDown;
                XamlRoot.Content.KeyDown += Window_KeyDown;
            };
        }
    }

    public static bool IsAndroidTv { get; } = OperatingSystem.IsAndroid() && AnalyticsInfo.DeviceForm == "Television";

    public Frame RootFrame => PageHost.Frame;

    private void Window_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        var isBack = e.OriginalKey switch
        {
            VirtualKey.GoBack or VirtualKey.GamepadB => true,
            // In a text box, people want to leave the text box, not the page.
            VirtualKey.Escape => e.OriginalSource is not (TextBox or PasswordBox or RichEditBox),
            _ => false,
        };

        if (isBack && IsDialogOpen())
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

    // A dialog without a button leaves the focus behind it.
    private bool IsDialogOpen() => VisualTreeHelper.GetOpenPopupsForXamlRoot(XamlRoot).Any(popup => popup.Child is ContentDialog);

    private DependencyObject? GetFocusedElement() => XamlRoot is null ? null : FocusManager.GetFocusedElement(XamlRoot) as DependencyObject;

    private void RootFrame_Navigating(object sender, NavigatingCancelEventArgs e) =>
        _isPointerUsed = GetFocusedElement() is Control { FocusState: FocusState.Pointer };

    // The tile that had the focus is gone. Without a mouse, the way on starts in the page. With one, a text box there would
    // open the on-screen keyboard.
    private void RootFrame_Navigated(object sender, NavigationEventArgs e)
    {
        if (!_isPointerUsed && e.Content is Page page)
        {
            page.Loaded += Page_Loaded;
        }
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        var page = (Page)sender;
        page.Loaded -= Page_Loaded;
        if (GetFocusedElement() is not { } focused || !focused.FindAscendants().Contains(page))
        {
            (FocusManager.FindFirstFocusableElement(page) as UIElement)?.Focus(FocusState.Programmatic);
        }
    }
}
