using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace AppTemplate.Services;

/// <summary>
/// Stands in for <c>DisplayRequest</c>, which does nothing on desktop: https://github.com/unoplatform/uno/issues/26094.
/// Works on Windows only. A power request belongs to the process, while <c>SetThreadExecutionState</c> ends with the
/// thread that called it.
/// </summary>
internal sealed class DisplayWakeLock : IDisplayWakeLock
{
    private const uint SimpleString = 1;
    private const int DisplayRequired = 0;
    private const int SystemRequired = 1;

    private SafeFileHandle? _powerRequest;

    public bool TryAcquire()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        var request = PowerCreateRequest(new() { Flags = SimpleString, Reason = "Keeping the screen on" });

        // The display alone isn't enough: the PC could still go to sleep.
        if (request.IsInvalid || !PowerSetRequest(request, DisplayRequired) || !PowerSetRequest(request, SystemRequired))
        {
            request.Dispose();
            return false;
        }

        _powerRequest = request;
        return true;
    }

    public void Release()
    {
        // Closing the handle ends the request.
        _powerRequest?.Dispose();
        _powerRequest = null;
    }

    [DllImport("kernel32.dll")]
    private static extern SafeFileHandle PowerCreateRequest(in ReasonContext context);

    [DllImport("kernel32.dll")]
    private static extern bool PowerSetRequest(SafeFileHandle request, int type);

    [StructLayout(LayoutKind.Sequential)]
    private struct ReasonContext
    {
        public uint Version;
        public uint Flags;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string Reason;

        // The rest of the native union, which is larger than the string.
        private readonly uint _reasonId;
        private readonly uint _stringCount;
        private readonly nint _strings;
    }
}
