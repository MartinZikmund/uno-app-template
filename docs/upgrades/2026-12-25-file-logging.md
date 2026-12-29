---
title: Write a log file, record crashes and add "Open logs folder"
impact: optional
features: []
platforms: []
---

## Why

A failure on a user's device used to leave nothing behind. The app now writes a rolling log file, records unhandled
exceptions, can show an error dialog that points at the log, and has an "Open logs folder" card in Settings.
[logging.md](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/logging.md) describes it.

New apps get this through the `fileLogging` option, which is on by default.

## Who is affected

Any app that doesn't have its own file logging or crash reporting. Skip this if it does.

`mzuno-app upgrade --patch` brings the feature in, because a new option starts switched on. It also adds the dialog
services if your app left them out. If you don't want it, discard those changes and set `"fileLogging": "false"` under
`options` in `.template-state.json` after the patch has run. Don't add it before, because the older template doesn't
know the option.

## Steps

Skip to "Verify" if `mzuno-app upgrade --patch` merged cleanly. Otherwise copy from the template's `main` branch,
replacing `AppTemplate` with your app's name.

1. Add `LoggingSerilog;` to `UnoFeatures` in `src/Directory.Build.props`, after `Logging;`.

2. Copy these new files:
   - [App.Logging.cs](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate/App.Logging.cs)
   - [FolderLauncher.cs](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate/Services/FolderLauncher.cs)
   - [ErrorDialogService.cs](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate/Services/Dialogs/ErrorDialogService.cs)
   - [IFolderLauncher.cs](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Services/IFolderLauncher.cs)
   - [IErrorDialogService.cs](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Services/Dialogs/IErrorDialogService.cs)
   - [the Services/Logging folder](https://github.com/MartinZikmund/uno-app-template/tree/main/src/AppTemplate.Core/Services/Logging) in the Core project

   `ErrorDialogService` needs `IDialogService`. If your app has no dialog services, copy and register
   [Services/Dialogs](https://github.com/MartinZikmund/uno-app-template/tree/main/src/AppTemplate/Services/Dialogs) too,
   and the folder of the same name
   [in the Core project](https://github.com/MartinZikmund/uno-app-template/tree/main/src/AppTemplate.Core/Services/Dialogs).

3. In `src/AppTemplate/App.xaml.cs`, add `using AppTemplate.Services.Logging;`, then start logging
   in the constructor:

   ```csharp
   public App()
   {
       this.InitializeComponent();
       StartFileLogging();
   }
   ```

4. In the same file, turn `OnLaunched` into a wrapper and move its old body to `LaunchAsync`:

   ```csharp
   protected override async void OnLaunched(LaunchActivatedEventArgs args)
   {
       try
       {
           await LaunchAsync(args);
       }
       catch (Exception ex)
       {
           Log.LogCritical(ex, "Application startup failed");
           throw;
       }
   }

   private async Task LaunchAsync(LaunchActivatedEventArgs args)
   {
       // what OnLaunched did before
   }
   ```

   `throw;` keeps the process running without a window.
   [A later note](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-29-startup-failure.md)
   replaces it.

5. Register the services in `RegisterServices`, and hand the logger to the host at the end of `ConfigureLogging`:

   ```csharp
   services.AddSingleton<ILogFolderProvider>(new LogFolderProvider(_logFolder));
   services.AddSingleton<IFolderLauncher, FolderLauncher>();
   services.AddScoped<IErrorDialogService, ErrorDialogService>();
   ```

   ```csharp
   logBuilder.AddFileLog(_fileLogger);
   ```

   Don't use Serilog's `AddSerilog` here. It lets every debug message into the file, whatever the host's levels are.

6. Copy `CanOpenLogsFolder`, `OpenLogsFolderCommand` and the three new constructor parameters from
   [SettingsViewModel.cs](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/ViewModels/SettingsViewModel.cs).
   Tests that construct this view model need the three arguments as well.

7. Copy the `OpenLogsFolderCard` card from
   [SettingsView.xaml](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate/Views/SettingsView.xaml).

8. Add these strings from each of the template's `Resources.resw` files to yours: `Close`, `OpenLogsFolder`,
   `OpenLogsFolderDescription`, `OpenLogsFolderFailed` and `ErrorDialogLogHintFormat`. Keep your own `Close` if
   you already have one. Translate the values for any other language your app ships.

## Verify

Build and run the app. `Logs/app.log` appears in its data folder, and on Windows, macOS and Linux, Settings shows
"Open logs folder" and it opens that folder.
