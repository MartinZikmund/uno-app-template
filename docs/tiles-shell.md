# Tiles shell

With `--shell tiles`, the app starts with big tiles, one for each of its sections. A tile opens its page, and Back returns to
the tiles, with the focus on the one you came from. It's for TVs, kiosks and children: few words, big targets, and everything
works with arrow keys and a remote.

## The tiles

They come from the [list of sections](./shells.md#add-a-section), in the same order. Two things are different here:

- The first line of `AppSections.All` is the page with the tiles. Leave it there, so that the app starts with them and every way
  back ends there.
- A section with `IsFooter: true`, such as Settings, is a small button at the top right. It's not where a child or a visitor
  should end up. Take `IsFooter` away to make it a tile.

Keep the titles to a word or two. A tile has room for two lines.

The page is `Views/StartView.xaml`, for example for a logo or a greeting above the tiles. The tiles take six colors in turn.
Change them in `Shells/SectionTile.xaml`, and keep them dark enough for the white text. In high contrast, all tiles have the
system's colors.

## Sizes

`TileLayout` in `src/AppTemplate.Core/Infrastructure/` finds the number of columns with the biggest tiles:

| Tiles | 1100 x 700 | 800 x 600 | Phone, below 640 |
|---|---|---|---|
| 2 | 2 in a row | 2 in a row | 2 in a row |
| 5 | 3 + 2 | 3 + 2 | 2 + 2 + 1 |
| 12 | 3 rows of 4 | 3 rows of 4 | 6 rows of 2 |

A tile is never smaller than 160 x 104. When they don't all fit, the page scrolls.

On a big screen, the page grows as a whole, up to twice its size at 1920 x 1080. So give everything on it the size that's right in a
small window.

## Back

There's a back button in the title bar, or above the page where there's no title bar. Escape, a gamepad's B and the Back button
of a phone or a remote do the same. A page that cancels `OnNavigatingFrom` stays open.

On the page with the tiles, the shell leaves Back to the system: Android and Apple TV close the app, a browser goes to the page
it showed before, and on the others nothing happens.

The app always opens on the tiles, not on the page from last time.

## Your pages

The focus moves into a page that people opened with a keyboard or a remote, to its first button or box. From there, arrow keys and
remotes reach everything that can have the focus. After a touch or a click it stays out of the page, because a text box there would
open the on-screen keyboard. A dialog that a page shows while it opens has the focus first, and the page gets it afterwards.

Two things to know:

- A page with only text has nothing to move to, so a long text needs something to scroll it with.
- In a page that scrolls, the arrow keys of a keyboard scroll first on Windows, and move on at the end. Tab always moves on.
  `TilesPanel_KeyDown` in `StartView.xaml.cs` shows how to change that.

Only the page with the tiles grows on a big screen. If your app is for TVs, give your other pages larger text too. An Apple TV is
1920 x 1080 for the app, so 14 is tiny there. Most Android TVs are 960 x 540, where the usual sizes are fine.

## Gamepads and remotes

| With | Works |
|---|---|
| Arrow keys, Enter and Escape | Everywhere |
| Apple TV remote | It should. Uno turns it into [the same keys](https://platform.uno/docs/articles/features/apple-tv.html), but nobody has tried the template on an Apple TV. |
| Android TV remote | It should, for the same reason. Nobody has tried it on an Android TV. |
| Gamepad on Windows | The shell knows its keys, but Windows doesn't send them to WinUI 3 apps by default. A [later Windows App SDK](https://github.com/microsoft/microsoft-ui-xaml/pull/11853) has an option for that. |
| Gamepad on Android, macOS, Linux and the web | Not yet, because [Uno doesn't pass its buttons on](https://github.com/unoplatform/uno/issues/27097) |
<!--#if (hasAndroid)-->

## Android TV

The shell keeps clear of the edges that some TVs cut off. To show up on an Android TV, the app also needs a launcher category and a
banner, and has to say that it doesn't need a touchscreen.
[Uno's guide](https://platform.uno/docs/articles/features/android-tv.html) has the steps.
<!--#endif-->
<!--#if (hasWindows || hasDesktop)-->

## Kiosks

To start in full screen, add this in `App.xaml.cs`, before `MainWindow.Activate()`:

```csharp
MainWindow.AppWindow.SetPresenter(Microsoft.UI.Windowing.AppWindowPresenterKind.FullScreen);
```

The title bar stays, because it has the back button.
<!--#endif-->
