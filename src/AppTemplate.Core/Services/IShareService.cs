namespace AppTemplate.Core.Services;

/// <summary>Shares a link or a text with other apps. Where there's no share sheet, it copies it to the clipboard instead.</summary>
public interface IShareService
{
    /// <param name="title">Shown in the share sheet, and used as the subject of an email. Windows can't share without it.</param>
    /// <param name="uri">An absolute link.</param>
    Task<ShareResult> ShareAsync(string title, string uri);

    /// <inheritdoc cref="ShareAsync" path="/param[@name='title']" />
    Task<ShareResult> ShareTextAsync(string title, string text);
}
