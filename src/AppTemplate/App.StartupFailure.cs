using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using AppTemplate.Core.Infrastructure;
using Microsoft.UI;

namespace AppTemplate;

/// <summary>Tells the user that the app couldn't start, and ends it. See docs/startup-failure.md.</summary>
public partial class App
{
    // Throwing again in OnLaunched wouldn't end the app. It's async void, so the exception goes to the dispatcher, which
    // carries on, and the process stays without a window. Uno's Win32 host does the same with one from the constructor.
    private void HandleStartupFailure(Exception exception)
    {
        //#if (fileLogging)
        try
        {
            Log.LogCritical(exception, "Application startup failed");
        }
        catch (Exception)
        {
            // The log may be what failed. The user still gets the message.
        }

        //#endif
        if (Debugger.IsAttached)
        {
            Debugger.Break();
        }

#if __ANDROID__
        // Android closes the app and reports the exception like any other crash, unless Uno's dispatcher catches it first.
        new Android.OS.Handler(Android.OS.Looper.MainLooper!).Post(() => ExceptionDispatchInfo.Throw(exception));
#else
        // For the browser's console and the terminal
        Console.Error.WriteLine(exception);

        var isWindowOpen = false;
        try
        {
            isWindowOpen = ShowStartupFailure(exception);
        }
        catch (Exception)
        {
            // Whatever failed takes the message with it. The reason is written down already.
        }

#if WINDOWS || __DESKTOP__
        if (!isWindowOpen)
        {
            // Not Environment.Exit, because this leaves a crash report, also in an app without a log file.
            Environment.FailFast("Application startup failed", exception);
        }
#endif
#endif
    }

#if !__ANDROID__
    /// <returns>Whether a window shows the message. Then the app ends when the user closes it.</returns>
    private bool ShowStartupFailure(Exception exception)
    {
        string? logFolder = null;
        //#if (fileLogging)
#if WINDOWS || __DESKTOP__
        logFolder = _bootstrapLogger is null ? null : _logFolder;
#endif
        //#endif
        var appName = Windows.ApplicationModel.Package.Current.DisplayName;
        var message = StartupFailure.Describe(appName, exception, logFolder);

#if WINDOWS || __DESKTOP__
        if (OperatingSystem.IsWindows())
        {
            const uint IconError = 0x10, SetForeground = 0x10000;
            _ = MessageBoxW(0, message, appName, IconError | SetForeground);
            return false;
        }

        if (OperatingSystem.IsMacOS())
        {
            return false; // macOS has a message of its own for an app that crashed.
        }
#endif

        // With its own colors, because the theme may be what failed.
        var window = MainWindow ?? new Window();
        window.Content = new Grid
        {
            Background = new SolidColorBrush(Colors.White),
            Padding = new(24),
            Children =
            {
                new TextBlock
                {
                    Text = message,
                    Foreground = new SolidColorBrush(Colors.Black),
                    TextWrapping = TextWrapping.Wrap,
                    MaxWidth = 480,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            },
        };
        window.Activate();
        return true;
    }
#endif

#if WINDOWS || __DESKTOP__
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(nint owner, string text, string caption, uint type);
#endif
}
