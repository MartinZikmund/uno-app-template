---
title: Dialogs follow the app's theme, answer right away, and can be used from Core
impact: recommended
features: [dialogs, rating, fileLogging]
platforms: []
---

## Why

Four things about the dialog services were wrong or in the way:

- **Theme.** `ThemeManager` themes the shell, but dialogs open outside it. With the app on Light and the system on Dark,
  every dialog was dark.
- **Late answers.** When several dialogs were queued, the first caller got its answer only once all of them were closed.
- **Yes and No.** Confirmations now name the action ("Delete") and offer Cancel. Cancel is the dialog's close button, so
  Esc and Cancel are the same thing. It's also the default button, as "No" was, so Enter never confirms by accident.
- **Out of reach.** The interfaces were in the head, so view models in `AppTemplate.Core` couldn't ask for a confirmation.

## Who is affected

Apps with `src/AppTemplate/Services/Dialogs`. If your app already fixed one of these, keep your version of that part and
take the others.

## Steps

`mzuno-app upgrade --patch` delivers steps 1 to 4, except where you've changed the same lines. Step 5 is always yours.

1. Move these files from `src/AppTemplate/Services/Dialogs/` to `src/AppTemplate.Core/Services/Dialogs/`:

   - `IDialogService.cs`
   - `IConfirmationDialogService.cs`
   - `ConfirmationResult.cs`

   Their namespace stays `AppTemplate.Services.Dialogs`, so no `using` changes. Make sure the old copies are gone: with
   both in place the head uses its own copy, and a Core view model fails to resolve the service at runtime.
   `IDialogCoordinator` stays in the head, because only the dialog services use it.

2. Add [`DialogQueue.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Services/Dialogs/DialogQueue.cs)
   to `src/AppTemplate.Core/Services/Dialogs/`, and replace `DialogCoordinator.cs` in the head. Before, it had the queue
   inside and showed each dialog as it was:

   ```csharp
   public async Task<ContentDialogResult> ShowAsync(ContentDialog dialog)
   {
       var queuedDialog = new QueuedDialog(dialog);
       _dialogQueue.Enqueue(queuedDialog);
       await ProcessQueueAsync();
       return await queuedDialog.CompletionSource.Task;
   }
   ```

   After, the whole file:

   ```csharp
   using AppTemplate.Services.Theming;

   namespace AppTemplate.Services.Dialogs;

   public sealed class DialogCoordinator : IDialogCoordinator
   {
       private readonly DialogQueue _queue = new();
       private readonly IThemeManager _themeManager;

       public DialogCoordinator(IThemeManager themeManager)
       {
           _themeManager = themeManager ?? throw new ArgumentNullException(nameof(themeManager));
       }

       public Task<ContentDialogResult> ShowAsync(ContentDialog dialog) => _queue.ShowAsync(() => ShowInAppThemeAsync(dialog));

       // Dialogs open outside the shell, so they don't get the theme picked in Settings by themselves.
       private async Task<ContentDialogResult> ShowInAppThemeAsync(ContentDialog dialog)
       {
           if (dialog.RequestedTheme != ElementTheme.Default)
           {
               return await dialog.ShowAsync();
           }

           dialog.RequestedTheme = _themeManager.CurrentTheme;
           try
           {
               return await dialog.ShowAsync();
           }
           finally
           {
               // The theme may be a different one if the same dialog is shown again.
               dialog.RequestedTheme = ElementTheme.Default;
           }
       }
   }
   ```

   A theme you set on a dialog yourself still wins. If you set it only to work around this, you can remove that.
   Dialogs you open with `dialog.ShowAsync()` don't pass through here, so open them with `IDialogService.ShowAsync(dialog)`.

3. Give the confirmation a text for its button. In `IConfirmationDialogService.cs`, before:

   ```csharp
   Task<ConfirmationResult> ShowAsync(string title, string text);
   ```

   After:

   ```csharp
   Task<ConfirmationResult> ShowAsync(string title, string text, string confirmText);
   ```

   In `ConfirmationDialogService.cs`, add the same parameter and change the buttons. Before:

   ```csharp
   PrimaryButtonText = Localizer.Instance.GetString("Yes"),
   SecondaryButtonText = Localizer.Instance.GetString("No"),
   DefaultButton = ContentDialogButton.Secondary,
   ```

   After:

   ```csharp
   PrimaryButtonText = confirmText,
   CloseButtonText = Localizer.Instance.GetString("Cancel"),
   // Enter cancels, because what gets confirmed often can't be undone.
   DefaultButton = ContentDialogButton.Close,
   ```

4. In each `Strings/<language>/Resources.resw`, add `Cancel` ("Cancel", "Zrušit"). With the rating feature, also add
   `RateAppConfirm` ("Rate the app", "Ohodnotit aplikaci") and pass it in `AppRatingService`:

   ```csharp
   var result = await _confirmationDialogService.ShowAsync(
       Localizer.Instance.GetString("RateAppTitle"),
       Localizer.Instance.GetString("RateAppMessage"),
       Localizer.Instance.GetString("RateAppConfirm"));
   ```

   The template no longer uses `Yes` and `No`. Keep them if your own code does.

5. Fix your own confirmations. Each one stops compiling until it says what its button does. Before:

   ```csharp
   var result = await _confirmation.ShowAsync(_localizer["DeleteNoteTitle"], _localizer["DeleteNoteText"]);
   ```

   After, with a new string such as "Delete" or "Delete note":

   ```csharp
   var result = await _confirmation.ShowAsync(_localizer["DeleteNoteTitle"], _localizer["DeleteNoteText"], _localizer["DeleteNote"]);
   ```

   The result is still `Confirmed` or `Denied`, and Cancel and Esc are both `Denied`. Fakes of
   `IConfirmationDialogService` in your tests need the new parameter too.

With the tests feature, also copy
[`DialogQueueTests.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/tests/AppTemplate.Core.Tests/Services/Dialogs/DialogQueueTests.cs)
to `tests/AppTemplate.Core.Tests/Services/Dialogs/`.

## Verify

```bash
dotnet build src/AppTemplate/AppTemplate.csproj -f net11.0-desktop
dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj
```

Then set the app to the theme your system isn't using and open a dialog: it has the app's theme, and a confirmation shows
your verb and Cancel.
