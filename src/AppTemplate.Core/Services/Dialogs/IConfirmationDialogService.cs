namespace AppTemplate.Services.Dialogs;

public interface IConfirmationDialogService
{
    /// <param name="confirmText">What the confirming button does, as a verb: "Delete", not "Yes". The other button is always Cancel.</param>
    Task<ConfirmationResult> ShowAsync(string title, string text, string confirmText);
}
