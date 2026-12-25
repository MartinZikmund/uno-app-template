namespace AppTemplate.Services.Dialogs;

/// <summary>
/// Shows one dialog at a time, in the order they were asked for. Use it from the UI thread.
/// </summary>
public sealed class DialogQueue
{
    private readonly Queue<(Func<Task<ContentDialogResult>> Show, TaskCompletionSource<ContentDialogResult> Answer)> _waiting = new();
    private bool _isShowing;

    /// <param name="show">Opens the dialog and completes when it closes.</param>
    public Task<ContentDialogResult> ShowAsync(Func<Task<ContentDialogResult>> show)
    {
        TaskCompletionSource<ContentDialogResult> answer = new();
        _waiting.Enqueue((show, answer));

        // Not awaited: the caller waits for its own dialog, not for the ones queued behind it.
        _ = ProcessQueueAsync();
        return answer.Task;
    }

    private async Task ProcessQueueAsync()
    {
        if (_isShowing)
        {
            return;
        }

        _isShowing = true;
        while (_waiting.TryDequeue(out var next))
        {
            try
            {
                next.Answer.SetResult(await next.Show());
            }
            catch (Exception ex)
            {
                next.Answer.SetException(ex);
            }
        }

        _isShowing = false;
    }
}
