namespace AppTemplate.Services.Dialogs;

public sealed class DialogCoordinator : IDialogCoordinator
{
    private readonly DialogQueue _queue = new();

    public Task<ContentDialogResult> ShowAsync(ContentDialog dialog) =>
        _queue.ShowAsync(async () => await dialog.ShowAsync());
}
