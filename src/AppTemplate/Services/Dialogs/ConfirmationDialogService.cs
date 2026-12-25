using AppTemplate.Services.Localization;
using AppTemplate.Services.Navigation;

namespace AppTemplate.Services.Dialogs;

public sealed class ConfirmationDialogService : IConfirmationDialogService
{
    private readonly IDialogCoordinator _dialogCoordinator;
    private readonly IXamlRootProvider _xamlRootProvider;

    public ConfirmationDialogService(IDialogCoordinator dialogCoordinator, IXamlRootProvider xamlRootProvider)
    {
        _dialogCoordinator = dialogCoordinator ?? throw new ArgumentNullException(nameof(dialogCoordinator));
        _xamlRootProvider = xamlRootProvider ?? throw new ArgumentNullException(nameof(xamlRootProvider));
    }

    public async Task<ConfirmationResult> ShowAsync(string title, string text, string confirmText)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = text,
            PrimaryButtonText = confirmText,
            CloseButtonText = Localizer.Instance.GetString("Cancel"),
            // Enter cancels, because what gets confirmed often can't be undone.
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = _xamlRootProvider.XamlRoot,
        };

        var result = await _dialogCoordinator.ShowAsync(dialog);
        return result == ContentDialogResult.Primary ? ConfirmationResult.Confirmed : ConfirmationResult.Denied;
    }
}
