using Microsoft.Extensions.Logging;

namespace AppTemplate.Core.Services;

public sealed class ShareService(ISharePlatform platform, ILogger<ShareService> logger) : IShareService
{
    public Task<ShareResult> ShareAsync(string title, string uri) => Task.FromResult(Share(new(title, uri, new Uri(uri))));

    public Task<ShareResult> ShareTextAsync(string title, string text) => Task.FromResult(Share(new(title, text, Link: null)));

    private ShareResult Share(ShareContent content)
    {
        try
        {
            if (platform.TryOpenShareSheet(content))
            {
                return ShareResult.Opened;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The share sheet didn't open, so copying to the clipboard instead");
        }

        try
        {
            return platform.TryCopy(content.Text) ? ShareResult.Copied : ShareResult.Failed;
        }
        catch (Exception ex)
        {
            // Another app can hold the clipboard. The caller tells the user.
            logger.LogWarning(ex, "Could not copy to the clipboard");
            return ShareResult.Failed;
        }
    }
}
