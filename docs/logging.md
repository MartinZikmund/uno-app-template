# Logging and crash handling

Failures leave a trail on the device, and users can attach it to a bug report.

## Where the log is

The app writes the log with [Serilog](https://serilog.net/), through the `LoggingSerilog` Uno feature
in `src/Directory.Build.props`. The file is `Logs/app.log` under the app's data folder:

| Head | Folder | Can the user open it? |
| --- | --- | --- |
| Windows (packaged) | `%LOCALAPPDATA%\Packages\<PackageFamilyName>\LocalState\Logs` | Yes |
| Desktop on Windows | `%LOCALAPPDATA%\<Publisher>\<ApplicationId>\LocalState\Logs` | Yes |
| Desktop on macOS and Linux | `Logs` inside `ApplicationData.Current.LocalFolder` | Yes |
| Android, iOS | `Logs` inside the app's private local folder | No |
| tvOS | `Logs` inside the app's caches folder. The system may delete it | No |
| WebAssembly | `Logs` inside the temporary folder, in memory. It's gone after a reload | No |

A file is limited to 5 MB and the last 5 files are kept. The log rolls on size, not date. After
`app.log` comes `app_001.log`, then `app_002.log`. The highest number is the newest. The limits are in
`LogPaths.cs` in the Core project.

In the sandboxed Mac App Store build, the macOS folder is inside the app's container, which the app can write
to.

If a head can't write the file, the app still starts and runs without it.

On WebAssembly, don't create anything under `ApplicationData.Current.LocalFolder` or `RoamingFolder` in
the `App` constructor. Uno mounts them afterwards, and fails if they already exist.

## What gets logged

`App`'s constructor creates the logger before the host exists, so startup crashes are recorded. The
host then uses the same logger. Everything that goes through `ILogger<T>` is filtered by the host's
minimum level: Information in Debug builds, Warning otherwise. Uno's own warnings and errors go there
too. The code is in `App.Logging.cs`.

These handlers record crashes. None of them marks the exception handled.

- `Application.UnhandledException`: UI thread exceptions.
- `AppDomain.CurrentDomain.UnhandledException`: exceptions that take the process down.
- `TaskScheduler.UnobservedTaskException`: failed tasks that nobody awaited.
- `AndroidEnvironment.UnhandledExceptionRaiser`: Android only.

On Uno's Skia heads, an exception after an `await` in an `async void` handler doesn't raise
`Application.UnhandledException`
([unoplatform/uno#6569](https://github.com/unoplatform/uno/issues/6569)). Uno only logs it, and on the
Desktop head not into this file. So catch and log in every `async void` handler.
<!--#if (useAgents)-->
See [the error handling rule](../.claude/rules/error-handling.md).
<!--#endif-->

An app that can't start logs `Application startup failed`. On Windows and Linux, the message the user gets
says where the log is. See [startup-failure.md](./startup-failure.md).

## Personal data

Nothing is sent anywhere. The log stays on the device until the user attaches it to a report.

The app's own messages leave out file paths, because they usually contain the user's account name.
Exception messages and stack traces are written as thrown, though, and they can contain paths or other
data. Say so when you ask users for logs, and don't log secrets or personal data yourself.

## Showing an error to the user

Inject `IErrorDialogService`. It is defined in Core, so view models can use it.

```csharp
using AppTemplate.Services.Dialogs;

try
{
    await SaveAsync();
}
catch (Exception ex)
{
    _logger.LogError(ex, "Saving failed");
    await _errorDialog.ShowAsync(_localizer["SaveFailedTitle"], _localizer["SaveFailedMessage"], ex);
}
```

`SaveAsync` and the two string keys are placeholders. The dialog shows your message and the exception
message. On Windows, macOS and Linux it also shows where the logs are, with an **Open logs folder**
button. That path is only shown on screen.

## Opening the logs folder

`IFolderLauncher` opens a folder in the system file manager. `IsSupported` is `false` where users
can't reach the app's data, so hide your UI based on it. The Windows head uses
`Launcher.LaunchFolderPathAsync`. The desktop head asks the operating system to open the folder.
`ILogFolderProvider` gives the path.

Settings has an **Open logs folder** card under About. It's hidden where opening isn't supported.
