---
title: Handle a link in Settings that doesn't open
impact: recommended
features: []
platforms: []
---

## Why

**Report a problem** and **Source code** in Settings opened their page in `async void` click handlers that caught nothing.
When the system couldn't open the link, the user pressed the card and nothing happened. An exception, such as the one on
Linux without `xdg-open`, went on as an unhandled one, and a launcher that only reported a failure wasn't noticed at all.

The links are now commands in the view model, where a test can make them fail. A link that doesn't open is logged, and
the user gets its address in a dialog.

## Who is affected

Apps with the "Feedback & contributing" links in Settings. An app that only has the launcher feature needs steps 1 and 5.
Step 6 concerns every app.

## Steps

`mzuno-app upgrade --patch` delivers steps 1 to 5, except where you've changed the same lines.

1. Open links in one place. In `src/AppTemplate.Core/Infrastructure/IApplication.cs`:

   ```csharp
   /// <summary>
   /// Opens a link in the app the system uses for it. Returns <see langword="false"/> when nothing opened, and can
   /// throw, as it does on Linux without <c>xdg-open</c>.
   /// </summary>
   Task<bool> OpenLinkAsync(Uri link);
   ```

   In `src/AppTemplate/App.xaml.cs`:

   ```csharp
   public async Task<bool> OpenLinkAsync(Uri link)
   {
       var opened = await Windows.System.Launcher.LaunchUriAsync(link);
   #if __DESKTOP__
       // On Windows, Uno also returns false when a browser that's already running takes the link.
       opened |= OperatingSystem.IsWindows();
   #endif
       return opened;
   }
   ```

   A class of yours that implements `IApplication`, such as a fake for tests, needs `OpenLinkAsync` as well.

2. In `src/AppTemplate.Core/ViewModels/SettingsViewModel.cs`, add `using Microsoft.Extensions.Logging;`, inject
   `ILogger<SettingsViewModel> logger` right after `IApplication application`, keep it in `_logger`, and add the code
   below. If your app has no `IErrorDialogService`, leave out the last statement.

   ```csharp
   [RelayCommand]
   private Task ReportProblemAsync() => OpenLinkAsync(RepositoryLinks.ReportProblemUri);

   [RelayCommand]
   private Task OpenSourceCodeAsync() => OpenLinkAsync(RepositoryLinks.RepositoryUri);

   private async Task OpenLinkAsync(Uri? link)
   {
       if (link is null)
       {
           return;
       }

       try
       {
           if (await _application.OpenLinkAsync(link))
           {
               return;
           }

           _logger.LogWarning("Could not open {Link}", link);
       }
       catch (Exception ex)
       {
           _logger.LogWarning(ex, "Could not open {Link}", link);
       }

       // The address helps the user more than the exception does.
       await _errorDialog.ShowAsync(_localizer["OpenLinkFailed"], _localizer["OpenLinkFailedFormat", link]);
   }
   ```

   If you show the dialog, add these to every `Resources.resw` you ship. The template's
   [Czech file](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate/Strings/cs/Resources.resw) has
   them too.

   ```xml
   <data name="OpenLinkFailed" xml:space="preserve">
     <value>The link could not be opened</value>
   </data>
   <data name="OpenLinkFailedFormat" xml:space="preserve">
     <value>Open this address in a browser instead:&#10;{0}</value>
     <comment>{0} is the address of the web page.</comment>
   </data>
   ```

3. In `src/AppTemplate/Views/SettingsView.xaml`, use the commands, and delete `OnReportProblemClick`, `OnSourceCodeClick`
   and `LaunchAsync` from `SettingsView.xaml.cs`:

   ```diff
   -Click="OnReportProblemClick"
   +Command="{x:Bind ViewModel.ReportProblemCommand}"
   ```

   ```diff
   -Click="OnSourceCodeClick"
   +Command="{x:Bind ViewModel.OpenSourceCodeCommand}"
   ```

4. With the tests feature, copy
   [SettingsViewModelLinksTests.cs](https://github.com/MartinZikmund/uno-app-template/blob/main/tests/AppTemplate.Core.Tests/ViewModels/SettingsViewModelLinksTests.cs)
   into the same folder of your app, and `FakeStringLocalizer.cs` from
   [`Fakes/`](https://github.com/MartinZikmund/uno-app-template/tree/main/tests/AppTemplate.Core.Tests/Fakes) if you don't
   have it. Delete what's between `//#if (fileLogging)` or `//#if (rating)` and its `//#endif` if
   your app doesn't have that feature. In every other test that creates a `SettingsViewModel`, pass a logger after the
   `IApplication`, with `using Microsoft.Extensions.Logging.Abstractions;`:

   ```csharp
   NullLogger<SettingsViewModel>.Instance,
   ```

5. With the launcher feature, let `src/AppTemplate/Services/LauncherService.cs` use the method from step 1. Until then, the
   Desktop head on Windows can return `false` for a link that did open.

   ```csharp
   using AppTemplate.Core.Infrastructure;

   namespace AppTemplate.Services;

   public sealed class LauncherService(IApplication application) : ILauncherService
   {
       public Task<bool> LaunchUriAsync(Uri uri) => application.OpenLinkAsync(uri);
   }
   ```

6. Look for the same mistake in your own code. Search for `async void`, `+= async` and `TryEnqueue(async`. Each of them needs
   a `try`/`catch` around everything it does, and the `catch` has to log. `OnLaunched` also has to end the app, see
   [the note about that](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-29-startup-failure.md).

## Verify

Run the Core tests. Then open Settings and check that both links still open your repository.
