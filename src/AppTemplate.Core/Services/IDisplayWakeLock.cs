namespace AppTemplate.Core.Services;

/// <summary>How a platform keeps the screen on. Use <see cref="IDisplayRequestManager"/>, which counts the requests.</summary>
public interface IDisplayWakeLock
{
    /// <returns>False when the screen can't be kept on here.</returns>
    bool TryAcquire();

    /// <summary>Only called after <see cref="TryAcquire"/> returned true.</summary>
    void Release();
}
