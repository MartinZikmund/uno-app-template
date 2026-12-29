# App icon and splash screen

A new app starts with the template's logo as a placeholder. It isn't yours to ship, so replace it before your first release:

1. **Replace two files with your artwork.** They can hold the same drawing.
   - `src/AppTemplate/Assets/Icons/icon_foreground.svg`: the app icon
   - `src/AppTemplate/Assets/Splash/splash_screen.svg`: the splash screen
<!--#if (useMacAppStore)-->
2. **Render the Mac icon** from them, for the [Mac App Store](./mac-app-store.md):

   ```bash
   dotnet run build/macos/export-icon.cs -- src/AppTemplate/Platforms/Desktop/macOS/AppIcon src/AppTemplate/Assets/Icons/icon.svg src/AppTemplate/Assets/Icons/icon_foreground.svg 0.65
   ```

   The second path is the background, an SVG or a colour such as `#4C7A56`. The last number scales the foreground.
<!--#endif-->

The build makes everything else from the two files: the icon in every size, the splash screen on every platform, the logo in
the title bar and on the About card in Settings, and the web app's favicon, install icons and loading screen.
<!--#if (devAssets)-->
Dev builds stamp a badge onto them. See [dev-assets.md](./dev-assets.md).
<!--#endif-->

If you've built the app before, **delete the `src/AppTemplate/obj` folder once**. Otherwise the Windows and Desktop programs and
the browser tab [keep the old icon](https://github.com/unoplatform/uno.resizetizer/issues/424), also in a release that you
publish from this computer. `dotnet clean` isn't enough: each run cleans one platform, configuration and runtime.

<!--#if (hasAndroid || hasIos || hasTvos)-->
## The background on phones and TV

Android, iOS and tvOS put the icon on `src/AppTemplate/Assets/Icons/icon.svg`, which is a white square. If your artwork needs
another colour, change its `fill`. Keep it opaque, because Apple rejects icons with transparency.

<!--#endif-->
## Artwork that works everywhere

- **A square `viewBox`,** with the drawing in the middle.
- **Nothing important in the corners.** Android launchers cut the icon to a circle or another shape. Only a circle as wide as
  the image is safe on all of them.
- **Readable on light and dark.** The title bar and the About card show `icon_foreground.svg` with nothing behind it, and so do
  the Windows taskbar and the web's loading screen.
- **Readable at 16 pixels,** which is its size in the taskbar and on browser tabs.
