# When the app can't start

If the `App` constructor or `App.LaunchAsync` throws, for example because a service can't be created or a database can't be
opened, the app tells the user and doesn't stay behind as a process without a window.

| Head | What the user sees | How it ends |
|---|---|---|
| Windows, Desktop on Windows | A message box | When the message is closed, with a crash report |
| Desktop on Linux | The message in the app's window | When the window is closed |
| Desktop on macOS | The system's message that the app quit unexpectedly | At once, with a crash report |
| Android | The home screen, or the system's message that the app keeps stopping | At once, like any other crash |
| iOS, tvOS | The message in the app's window | The user closes the app. Apple [asks apps not to quit by themselves](https://developer.apple.com/library/archive/qa/qa1561/_index.html) |
| WebAssembly | The message on the page, instead of a loading screen that never goes away | The user closes the page |

The message has the app's name and the first 300 characters of the exception's message.
<!--#if (fileLogging)-->
On Windows and Linux it also says where [the log](./logging.md) is.
<!--#endif-->
It's in English, has colors of its own and uses no services, because the translations, the theme or the services may be
what failed. The text is in `StartupFailure.cs` in the Core project, the rest in `App.StartupFailure.cs`.

## Where the reason is

<!--#if (fileLogging)-->
- The log file has the whole exception, as `Application startup failed`. It's written before the message appears.
<!--#endif-->
- On Windows, the event log has it: **Windows Logs > Application**, source `.NET Runtime`.
- On Android, it's in `logcat` and in the store's crash reports.
- Everywhere else, it's on the error output. On the web, that's the browser's console.

With a debugger attached, the app stops in `HandleStartupFailure` before it shows anything. `exception` has the reason.

## Why it doesn't throw again

`OnLaunched` is `async void`, so an exception that leaves it doesn't end the app. It goes to the dispatcher, which logs it
and carries on, and the process stays without a window. On the Desktop head on Windows, the same happens to an exception
from the constructor, until your Uno version has [unoplatform/uno#25929](https://github.com/unoplatform/uno/pull/25929).

The app ends with `Environment.FailFast` rather than `Environment.Exit`, because that leaves a crash report with the
exception, also in an app that writes no log file.

## What it doesn't cover

- **The message for a failed constructor on Linux and the web.** On Linux, the app ends right away. On the web, the loading
  screen stays. The reason is on the error output and in the console.
- **Anything before the constructor**, such as `Program.cs`.
- **Anything after the start.** A button that fails doesn't end the app.

## Try it

Make `throw new InvalidOperationException("Test");` the first line of `LaunchAsync` and start the app. The compiler warns
about unreachable code. Take the line out again afterwards.
