---
title: Keep the screen on in the desktop app on Windows
impact: recommended
features: [displayRequest]
platforms: [desktop]
---

## Why

`IDisplayRequestManager` did nothing in the desktop app. Uno doesn't implement `DisplayRequest` there
([unoplatform/uno#26094](https://github.com/unoplatform/uno/issues/26094)), and the only trace was a debug message that
the app's log level hides. The screen turned off while the app believed it was on.

Now the desktop app keeps the screen on when it runs on Windows. On macOS and Linux it still can't, and it logs one
warning instead of staying quiet. The other platforms keep using `DisplayRequest`.

`IDisplayRequestManager` also moved to `AppTemplate.Core`, so view models there can use it and its counting has tests.

## Who is affected

Apps with a desktop head that call `IDisplayRequestManager.RequestActive()`. Skip this if yours never does, or if you ship
the desktop app only for macOS or Linux and don't need the warning.

## Steps

`mzuno-app upgrade --patch` delivers these, except where you've changed the same lines.

1. Delete `IDisplayRequestManager.cs` and `DisplayRequestManager.cs` from `src/AppTemplate/Services/`.

2. Copy these files from the template, and replace `AppTemplate` with your app's name:

   - [`src/AppTemplate.Core/Services/IDisplayRequestManager.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Services/IDisplayRequestManager.cs)
   - [`src/AppTemplate.Core/Services/DisplayRequestManager.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Services/DisplayRequestManager.cs)
   - [`src/AppTemplate.Core/Services/IDisplayWakeLock.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Services/IDisplayWakeLock.cs)
   - [`src/AppTemplate/Services/DisplayWakeLock.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate/Services/DisplayWakeLock.cs)
   - [`src/AppTemplate/Platforms/Desktop/DisplayWakeLock.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate/Platforms/Desktop/DisplayWakeLock.cs)
   - [`tests/AppTemplate.Core.Tests/Services/DisplayRequestManagerTests.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/tests/AppTemplate.Core.Tests/Services/DisplayRequestManagerTests.cs)
   - [`docs/keep-screen-on.md`](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/keep-screen-on.md), and its
     line in `docs/README.md`

3. In `src/AppTemplate/App.xaml.cs`, register the platform part:

   ```diff
   +        services.AddSingleton<IDisplayWakeLock, DisplayWakeLock>();
            services.AddSingleton<IDisplayRequestManager, DisplayRequestManager>();
   ```

4. If a file doesn't find `IDisplayRequestManager` any more, its namespace is now `AppTemplate.Core.Services`:

   ```diff
   -using AppTemplate.Services;
   +using AppTemplate.Core.Services;
   ```

5. If your app calls `SetThreadExecutionState` itself to work around this, remove that code. Its effect ends with the
   thread that called it, and clearing it from another thread does nothing.

6. Call `RequestActive()`, `Clear()` and the request's `Dispose()` on the UI thread. Android, iOS and WinUI need it.

## Verify

```bash
dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj
dotnet build src/AppTemplate/AppTemplate.csproj -f net11.0-desktop
```

The build no longer reports `Uno0001` for `DisplayRequest`. Then run the desktop app on Windows, open the page that keeps
the screen on, and run `powercfg /requests` in an elevated terminal. The app is listed under both `DISPLAY` and `SYSTEM`,
and is gone after you leave the page.
