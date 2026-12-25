---
title: Fix the macOS title bar theme and the stale frames left by Mica
impact: recommended
features: []
platforms: [desktop]
---

## Why

Two Uno Platform bugs hit the Desktop head on macOS:

- **Stale frames.** With a `SystemBackdrop` set, the window leaves earlier frames on screen: scrolling smears into doubled
  text, and switching pages leaves a ghost of the previous one
  ([uno#24495](https://github.com/unoplatform/uno/issues/24495)). The template sets `MicaBackdrop` in `WindowShell`, so
  every app had it.
- **Wrong title bar.** AppKit draws the title bar from the system appearance, not the app's theme, so a dark app on a
  light Mac gets a light title bar ([uno#24667](https://github.com/unoplatform/uno/issues/24667)).

The shell now skips the backdrop on macOS, and the theme manager hands the chosen theme to AppKit. Both issues are open;
drop each workaround once its issue is fixed in the Uno.Sdk you use.

## Who is affected

Apps with the `desktop` platform. Windows, Linux and the other heads behave as before.

## Steps

`mzuno-app upgrade --patch` applies both. By hand:

1. Add [`src/AppTemplate.Core/Infrastructure/MacAppearance.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Infrastructure/MacAppearance.cs)
   to the Core project. It sets `NSApp.appearance` through the Objective-C runtime and does nothing on other systems.

2. In `WindowShell.xaml.cs`, keep the backdrop off macOS. Before:

   ```csharp
   if (ApiInformation.IsPropertyPresent("Microsoft.UI.Xaml.Window", "SystemBackdrop"))
   {
       _associatedWindow.SystemBackdrop = new MicaBackdrop();
       Background = null;
   }
   ```

   After:

   ```csharp
   // With a backdrop set, the macOS desktop head leaves stale frames on screen while scrolling and navigating
   // (https://github.com/unoplatform/uno/issues/24495), so the page keeps its own background there.
   if (ApiInformation.IsPropertyPresent("Microsoft.UI.Xaml.Window", "SystemBackdrop") && !OperatingSystem.IsMacOS())
   {
       _associatedWindow.SystemBackdrop = new MicaBackdrop();
       Background = null;
   }
   ```

   If your app sets the backdrop somewhere else, make the change there.

3. In `Services/Theming/ThemeManager.cs`, pass the chosen theme on. Before:

   ```csharp
   public void SetTheme(ElementTheme theme)
   {
       GetRootElement().RequestedTheme = theme;
       UpdateTitleBarTheming();
   }
   ```

   After:

   ```csharp
   public void SetTheme(ElementTheme theme)
   {
       GetRootElement().RequestedTheme = theme;
       Core.Infrastructure.MacAppearance.Apply(theme);
       UpdateTitleBarTheming();
   }
   ```

   If your app sets `RequestedTheme` somewhere else, make the call there. Always pass the theme the user picked, never
   `ActualTheme`, and don't call it from `ActualThemeChanged`. Uno reads the system theme from the property this sets, so
   a resolved Light or Dark stops the app from following the system: with the theme on "System", switching macOS between
   light and dark would do nothing until a restart. `ElementTheme.Default` clears it.

## Verify

`dotnet build src/AppTemplate/AppTemplate.csproj -f net11.0-desktop` succeeds. On a Mac, run the desktop head:

- Switch the app to the theme opposite to the system's: the title bar follows.
- Switch the app back to "System", then switch macOS between light and dark: the whole app follows, without a restart.
- Scroll a long page and switch pages: neither leaves trails.
