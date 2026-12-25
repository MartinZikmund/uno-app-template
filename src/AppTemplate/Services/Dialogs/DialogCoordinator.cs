using AppTemplate.Services.Theming;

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
            return await dialog.ShowAsync();
        }

        dialog.RequestedTheme = _themeManager.CurrentTheme;
        try
        {
            return await dialog.ShowAsync();
        }
        finally
        {
            // The theme may be a different one if the same dialog is shown again.
            dialog.RequestedTheme = ElementTheme.Default;
        }
    }
}
