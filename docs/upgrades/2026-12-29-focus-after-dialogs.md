---
title: Keep the focus where it was after a dialog
impact: recommended
features: [dialogs]
platforms: [android, ios, tvos, desktop, wasm]
---

## Why

When a dialog closes, WinUI gives the focus back to the button that opened it. Uno doesn't yet
([unoplatform/uno#27846](https://github.com/unoplatform/uno/pull/27846)), so people with a keyboard, a remote or a screen
reader started again at the top of the window after every dialog. `DialogCoordinator` now does it on Uno.

## Who is affected

Apps with the template's dialogs, on every platform except Windows. Skip this if your `DialogCoordinator` already remembers the
focus.

## Steps

In `src/AppTemplate/Services/Dialogs/DialogCoordinator.cs`:

1. Add `using Microsoft.UI.Xaml.Input;`.
2. Add this method:

   ```csharp
   private static async Task<ContentDialogResult> ShowAndReturnFocusAsync(ContentDialog dialog)
   {
   #if HAS_UNO
       // WinUI does it by itself. Uno will too: https://github.com/unoplatform/uno/pull/27846
       var focused = dialog.XamlRoot is null ? null : FocusManager.GetFocusedElement(dialog.XamlRoot) as UIElement;
       dialog.Closed += ReturnFocus;
       return await dialog.ShowAsync();

       // Before anyone else hears that it's closed, so that a page can still move the focus somewhere better.
       void ReturnFocus(ContentDialog sender, ContentDialogClosedEventArgs args)
       {
           sender.Closed -= ReturnFocus;
           focused?.Focus(FocusState.Programmatic);
       }
   #else
       return await dialog.ShowAsync();
   #endif
   }
   ```

3. Replace both `await dialog.ShowAsync()` in `ShowInAppThemeAsync` with `await ShowAndReturnFocusAsync(dialog)`.

## Verify

Run the desktop app. Move to a button that opens a dialog with Tab, press Enter, and close the dialog with Escape. The button has
the focus again.
