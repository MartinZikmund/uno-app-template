using AppTemplate.Services.Theming;
using Microsoft.UI.Xaml.Input;

namespace AppTemplate.Services.Dialogs;

public sealed class DialogCoordinator : IDialogCoordinator
{
    private readonly DialogQueue _queue = new();
    private readonly IThemeManager _themeManager;

    public DialogCoordinator(IThemeManager themeManager)
    {
        _themeManager = themeManager ?? throw new ArgumentNullException(nameof(themeManager));
    }

    public Task<ContentDialogResult> ShowAsync(ContentDialog dialog) => _queue.ShowAsync(() => ShowInAppThemeAsync(dialog));

    // Dialogs open outside the shell, so they don't get the theme picked in Settings by themselves.
    private async Task<ContentDialogResult> ShowInAppThemeAsync(ContentDialog dialog)
    {
        if (dialog.RequestedTheme != ElementTheme.Default)
        {
            return await ShowAndReturnFocusAsync(dialog);
        }

        dialog.RequestedTheme = _themeManager.CurrentTheme;
        try
        {
            return await ShowAndReturnFocusAsync(dialog);
        }
        finally
        {
            // The theme may be a different one if the same dialog is shown again.
            dialog.RequestedTheme = ElementTheme.Default;
        }
    }

    private static async Task<ContentDialogResult> ShowAndReturnFocusAsync(ContentDialog dialog)
    {
#if HAS_UNO
        // WinUI does it by itself. Uno will too: https://github.com/unoplatform/uno/pull/27846
        var focused = dialog.XamlRoot is null ? null : FocusManager.GetFocusedElement(dialog.XamlRoot) as UIElement;
        dialog.Closed += ReturnFocus;
        return await dialog.ShowAsync();

        // Before anyone else hears that it's closed, so that a page can still move the focus somewhere better.
        void ReturnFocus(ContentDialog sender, ContentDialogClosedEventArgs args)
        {
            sender.Closed -= ReturnFocus;
            focused?.Focus(FocusState.Programmatic);
        }
#else
        return await dialog.ShowAsync();
#endif
    }
}
