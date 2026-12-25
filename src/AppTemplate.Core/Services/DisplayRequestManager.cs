using Microsoft.Extensions.Logging;
using Uno.Disposables;

namespace AppTemplate.Core.Services;

/// <summary>Holds the platform's wake lock from the first active request until the last one is released.</summary>
public sealed class DisplayRequestManager(IDisplayWakeLock wakeLock, ILogger<DisplayRequestManager> logger) : IDisplayRequestManager
{
    private int _activeRequestCount;
    private int _generation;
    private bool _isHeld;
    private bool _hasWarned;

    public IDisposable RequestActive()
    {
        if (_activeRequestCount == 0)
        {
            AcquireWakeLock();
        }

        _activeRequestCount++;
        var currentGeneration = _generation;

        return Disposable.Create(() =>
        {
            // Only release if Clear() hasn't been called in between
            if (_generation == currentGeneration && --_activeRequestCount == 0)
            {
                ReleaseWakeLock();
            }
        });
    }

    public void Clear()
    {
        _activeRequestCount = 0;
        _generation++;
        ReleaseWakeLock();
    }

    private void AcquireWakeLock()
    {
        _isHeld = wakeLock.TryAcquire();
        if (!_isHeld && !_hasWarned)
        {
            _hasWarned = true;
            logger.LogWarning("The app can't keep the screen on here, so it may turn off. See docs/keep-screen-on.md.");
        }
    }

    private void ReleaseWakeLock()
    {
        if (_isHeld)
        {
            _isHeld = false;
            wakeLock.Release();
        }
    }
}
