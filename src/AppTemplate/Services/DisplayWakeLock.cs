// Uno has no DisplayRequest on desktop. That head's version is in Platforms/Desktop.
#if !__DESKTOP__
using Windows.System.Display;

namespace AppTemplate.Services;

internal sealed class DisplayWakeLock : IDisplayWakeLock
{
    private readonly DisplayRequest _displayRequest = new();

    public bool TryAcquire()
    {
        _displayRequest.RequestActive();
        return true;
    }

    public void Release() => _displayRequest.RequestRelease();
}
#endif
