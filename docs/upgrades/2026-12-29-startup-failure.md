---
title: Tell the user when the app can't start, and end it
impact: recommended
features: []
platforms: []
---

## Why

When something failed while the app was starting, no window appeared, but the process kept running until somebody ended it
in Task Manager. On the web, the loading screen stayed forever, and on Android the splash screen did.

`OnLaunched` is `async void`. An exception that leaves it goes to the dispatcher, which logs it and carries on, so
throwing it again didn't end the app.

The app now shows a short message with the reason and ends, in the way that fits each platform.
[startup-failure.md](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/startup-failure.md) has the details.

## Who is affected

Every app, with or without a log file. Skip this if your `OnLaunched` already shows a message of its own and ends the app.

## Steps

`mzuno-app upgrade --patch` delivers all of this, except where you've changed the same lines.

1. Copy
   [StartupFailure.cs](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Infrastructure/StartupFailure.cs)
   to `src/AppTemplate.Core/Infrastructure/` and
   [App.StartupFailure.cs](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate/App.StartupFailure.cs)
   to `src/AppTemplate/`. In the second one, delete every line with `//#if (fileLogging)` or `//#endif`. If your app writes
   no log file, delete what's between them as well.

2. In `OnLaunched` in `src/AppTemplate/App.xaml.cs`, call it instead of logging and throwing again:

   ```diff
        catch (Exception ex)
        {
   -        Log.LogCritical(ex, "Application startup failed");
   -
   -        // A half-started app is worse than a crash, so let it surface.
   -        throw;
   +        HandleStartupFailure(ex);
        }
   ```

   If your `OnLaunched` has no `try`, which is so in apps without the log file, move its body to `LaunchAsync`:

   ```csharp
   protected override async void OnLaunched(LaunchActivatedEventArgs args)
   {
       try
       {
           await LaunchAsync(args);
       }
       catch (Exception ex)
       {
           HandleStartupFailure(ex);
       }
   }

   private async Task LaunchAsync(LaunchActivatedEventArgs args)
   {
       // what OnLaunched did before
   }
   ```

3. In the same file, do it in the constructor too. A missing file, for example, already fails there. The log starts first
   now, so that it has the reason. Without a log file, leave out `StartFileLogging`.

   ```csharp
   public App()
   {
       try
       {
           StartFileLogging();
           this.InitializeComponent();
       }
       catch (Exception ex)
       {
           HandleStartupFailure(ex);
           throw;
       }
   }
   ```

4. With the tests feature, copy
   [StartupFailureTests.cs](https://github.com/MartinZikmund/uno-app-template/blob/main/tests/AppTemplate.Core.Tests/Infrastructure/StartupFailureTests.cs)
   to `tests/AppTemplate.Core.Tests/Infrastructure/`.

5. If your app runs the Windows smoke test, copy
   [smoke_windows.ps1](https://github.com/MartinZikmund/uno-app-template/blob/main/.github/scripts/smoke_windows.ps1).
   The old one takes the message for the app's window and then blames the navigation. The new one also breaks a copy of the
   app and checks that it says so and ends, which takes about 15 seconds. It does that by leaving out
   `Uno.Extensions.Hosting.WinUI.dll`. If your app doesn't use that, pass another file it needs for starting as
   `-BreakStart`, or `''` to skip the check.

## Verify

Make `throw new InvalidOperationException("Test");` the first line of `LaunchAsync` and start the app. On Windows, a message
says that the app couldn't start. Close it, and check in Task Manager that the process is gone. Then take the line out.
