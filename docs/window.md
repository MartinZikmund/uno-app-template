# The app window

What `WindowShell` and its helpers do with the window on Windows and desktop. Phones and the web decide the size of the
app themselves, so none of the size code runs there.

## Size

Change the sizes in `src/AppTemplate.Core/Infrastructure/WindowSizing.cs`:

```csharp
public const int DefaultWidth = 1180;
public const int DefaultHeight = 800;

/// <summary>Narrow enough for the phone layout.</summary>
public const int MinimumWidth = 390;
public const int MinimumHeight = 500;
```

They're in device-independent pixels, for the whole window with its title bar. The navigation pane starts open when the
default is wider than about 1025. The tests work with any sizes. `DesktopWindowSize` in the head applies them:

- It scales them to the display, because `AppWindow` takes the screen's own pixels. The minimum follows when the window
  moves to a display with another scale. On Windows it's off while the system resizes the window for that display,
  because the old one would keep the window too large there.
- Neither size gets larger than the work area, which is the screen without the taskbar. The window stays where the system
  put it, unless it has to move to fit.

| Platform | Default size | Minimum size |
| --- | --- | --- |
| Windows (WinUI), Desktop on Windows | Yes | Yes |
| Desktop on macOS and Linux | Uno's own, 1024x640. Uno [doesn't tell the work area](https://github.com/unoplatform/uno/issues/25453) there. | Yes, but not limited to the work area |

The size isn't remembered between starts.

## Backdrop

`CustomizeWindow` sets Mica, except on [macOS](https://github.com/unoplatform/uno/issues/24495). Where it can't be drawn, such as on
Windows 10 or Linux, WinUI and Uno fill the window with a plain colour of the app's theme.

A [shell](./shells.md) with a `Background` of its own has that instead of Mica.

## Title bar

Windows, and desktop on Windows and macOS, have the `TitleBar` control in the window's own title bar.

- **Starting minimised.** WinUI's `TitleBar` throws when its first layout happens in a minimised window, so the Windows
  head shows it only once the window opens. Uno's doesn't throw.
- **The window's title.** `TitleBar` replaces it with its own `Title`, the plain app name, at its first layout and when a
  narrow window gets wide enough for the text again. The shell sets the title with the page's name again when the title
  bar changes size.
- **Your own content.** A shell can put something in the middle, such as a search box, or at the end, such as a button:
  see [shells.md](./shells.md#put-something-in-the-title-bar).
- **Clickable buttons.** `TitleBar` works out which parts take the mouse before it lays them out again, and keeps them in
  the screen's own pixels. `WindowShell` corrects that with `UpdateTitleBarInput()` when the back button, the page's title,
  a size or the display's scale changes. Call it too when something else in the title bar moves, or the mouse drags the
  window instead of pressing your button. UI Automation presses it either way, so UI tests don't notice.
- **Displays with another scale.** `TitleBar` keeps room for the window's buttons in pixels instead of scaled units, so
  at 250 % it takes two and a half times too much. `UpdateTitleBarInput()` corrects that too.
- **Narrow windows.** Below 640, `WindowShell` leaves out the page's title, and the Dev badge leaves out the worktree's
  name.
- **Long names.** `TitleBar` doesn't shorten its texts, so a long app name would end up under the window's buttons.
  `WindowShell` limits the last text to the room that's left, unless your own content is next to it.

## Closing

The window's services live in its own scope, which `WindowShell` disposes when the window closes. The order is:

1. `Window.Closed`. Set `Handled` in a handler to keep the window open, and add that handler before you create the
   `WindowShell`, so that the shell sees it.
2. The pages unload, and their view models get `ViewUnloaded`. Their services still work.
3. The scope is disposed, with every scoped service and view model that implements `IDisposable`.

This happens on Windows and desktop. On phones and the web, the same window and shell can come back after `Closed`, so
the scope stays.
