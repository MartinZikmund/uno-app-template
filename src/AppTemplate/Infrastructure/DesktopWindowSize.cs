// Phones and the web decide the size themselves.
#if WINDOWS || __DESKTOP__
using System.Runtime.InteropServices;
using AppTemplate.Core.Infrastructure;
using Microsoft.UI.Windowing;
using Windows.Graphics;

namespace AppTemplate.Infrastructure;

/// <summary>Gives a desktop window the sizes in <see cref="WindowSizing"/>.</summary>
internal static class DesktopWindowSize
{
    private const uint NearestMonitor = 2;
    private const uint WindowDestroyed = 0x0082;
    private const uint DpiChanged = 0x02E0;
    private const double DefaultDpi = 96;

    // Keeps them from being garbage collected, because only Windows calls them.
    private static readonly Dictionary<nint, MessageHandler> _messageHandlers = [];

    private delegate nint MessageHandler(nint window, uint message, nint wParam, nint lParam, nuint id, nint data);

    /// <summary>
    /// Call it before the window shows.
    /// </summary>
    public static void Attach(Window window, FrameworkElement content)
    {
        ApplyDefault(window);

        if (GetHandle(window) is not 0 and var handle)
        {
            ApplyMinimum(window, GetDpiForWindow(handle) / DefaultDpi);
            FollowDisplayScale(window, handle);
            return;
        }

        // macOS and Linux
        content.Loading += (_, _) =>
        {
            var appliedScale = 0.0;
            UpdateMinimum();
            content.XamlRoot!.Changed += (_, _) => UpdateMinimum();

            // Changed also comes when the window is resized or closed.
            void UpdateMinimum()
            {
                if (content.XamlRoot?.RasterizationScale is { } scale && scale != appliedScale)
                {
                    appliedScale = scale;
                    ApplyMinimum(window, scale);
                }
            }
        };
    }

    private static void ApplyDefault(Window window)
    {
        // On macOS and Linux the window keeps Uno's own size, because Uno doesn't tell the work area there:
        // https://github.com/unoplatform/uno/issues/25453
        if (GetWorkArea(window) is not { } workArea)
        {
            return;
        }

        var scale = GetDpiForWindow(GetHandle(window)) / DefaultDpi;
        var bounds = WindowSizing.GetDefaultBounds(window.AppWindow.Position, workArea, scale);
        window.AppWindow.Move(new(bounds.X, bounds.Y));
        window.AppWindow.Resize(new(bounds.Width, bounds.Height));
    }

    // Windows resizes the window during this message when it comes to a display with another scale. The minimum of the
    // old display would keep the window too large there, so it's off until the new size is set.
    private static void FollowDisplayScale(Window window, nint handle)
    {
        _messageHandlers[handle] = OnMessage;
        SetWindowSubclass(handle, _messageHandlers[handle], 0, 0);

        nint OnMessage(nint _, uint message, nint wParam, nint lParam, nuint id, nint data)
        {
            if (message == DpiChanged)
            {
                SetMinimum(window, null);
                var result = DefSubclassProc(handle, message, wParam, lParam);
                ApplyMinimum(window, (ushort)wParam / DefaultDpi);
                return result;
            }

            if (message == WindowDestroyed && _messageHandlers.Remove(handle, out var handler))
            {
                RemoveWindowSubclass(handle, handler, 0);
            }

            return DefSubclassProc(handle, message, wParam, lParam);
        }
    }

    // On macOS, Uno takes points here instead of pixels: https://github.com/unoplatform/uno/issues/26110
    private static void ApplyMinimum(Window window, double scale)
        => SetMinimum(window, WindowSizing.GetMinimumSize(GetWorkArea(window), OperatingSystem.IsMacOS() ? 1 : scale));

    private static void SetMinimum(Window window, SizeInt32? size)
    {
        if (window.AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = size?.Width;
            presenter.PreferredMinimumHeight = size?.Height;
        }
    }

    /// <returns>Null on macOS and Linux.</returns>
    private static RectInt32? GetWorkArea(Window window)
    {
        var handle = GetHandle(window);
        MonitorInfo info = new() { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
        if (handle == 0 || !GetMonitorInfoW(MonitorFromWindow(handle, NearestMonitor), ref info))
        {
            return null;
        }

        var area = info.WorkArea;
        return new(area.Left, area.Top, area.Right - area.Left, area.Bottom - area.Top);
    }

    /// <returns>Zero on macOS and Linux.</returns>
    private static nint GetHandle(Window window) =>
#if HAS_UNO
        Uno.UI.Xaml.WindowHelper.GetNativeWindow(window) is Uno.UI.NativeElementHosting.Win32NativeWindow native ? native.Hwnd : 0;
#else
        WinRT.Interop.WindowNative.GetWindowHandle(window);
#endif

    [DllImport("comctl32.dll")]
    private static extern bool SetWindowSubclass(nint window, MessageHandler handler, nuint id, nint data);

    [DllImport("comctl32.dll")]
    private static extern bool RemoveWindowSubclass(nint window, MessageHandler handler, nuint id);

    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(nint window, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint window);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint window, uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public uint Size;
        public Rect Monitor;
        public Rect WorkArea;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
#endif
