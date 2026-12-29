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
        // Nothing in here may throw, or the app doesn't end.
        //#if (fileLogging)
        Try(() => Log.LogCritical(exception, "Application startup failed"));
        //#endif
        try
        {
            if (Debugger.IsAttached)
            {
                // Not through Try, so that it stops here, next to the exception.
                Debugger.Break();
            }
        }
        catch (Exception)
        {
            // Then without the debugger.
        }

        var endsLater = false;
#if __ANDROID__
        // Android closes the app and reports the exception like any other crash, unless Uno's dispatcher catches it first.
        Try(() => endsLater = new Android.OS.Handler(Android.OS.Looper.MainLooper!).Post(() => ExceptionDispatchInfo.Throw(exception)));
#else
        // For the browser's console and the terminal
        Try(() => Console.Error.WriteLine(exception));
        Try(() => endsLater = ShowStartupFailure(exception));
#endif

#if WINDOWS || __DESKTOP__ || __ANDROID__
        if (!endsLater)
        {
            // Not Environment.Exit, because this leaves a crash report, also in an app without a log file.
            Environment.FailFast("Application startup failed", exception);
        }
#endif
    }

    private static void Try(Action step)
    {
        try
        {
            step();
        }
        catch (Exception)
        {
            // Nothing left to tell it to: the log, the error output or the message itself is what failed.
        }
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
