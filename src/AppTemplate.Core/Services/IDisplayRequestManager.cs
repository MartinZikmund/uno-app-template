namespace AppTemplate.Core.Services;

/// <summary>
/// Keeps the screen on while at least one request is active. Use it on the UI thread, which Android, iOS and WinUI need.
/// See docs/keep-screen-on.md.
/// </summary>
public interface IDisplayRequestManager
{
    /// <summary>Dispose the result to release the request.</summary>
    IDisposable RequestActive();

    /// <summary>Releases every active request.</summary>
    void Clear();
}
