# Shells

The shell is the navigation around your pages, such as a pane with the app's sections and a bottom bar on phones.
You picked one when you created the app. It's in `src/AppTemplate/Shells/`, and `WindowShell` shows it under the title bar.

## Which shell fits

| `--shell` | Navigation | Fits |
|---|---|---|
| `left` (default) | A pane on the left | Most apps. It has room for many sections and long titles. |
| `top` | A row above the page | Up to about seven sections, and pages that need the full width. |
| `store` | A narrow bar on the left with an icon above each title | Three to seven sections with short titles that should always show, as in the Microsoft Store. |
| `tabs` | A tab for each open page, in the title bar | Several documents or records open at once, like in a browser. |
| `menu` | Menus such as File and Help, and a row of commands below them | Editors and tools with many commands and one place to work, like Notepad. |
| `single` | Only a button for Settings. With several sections, also a small row above the page | Small tools with one to three sections, such as a calculator, a timer or a converter. |
| `explorer` | A tree of folders, a list and details | Content in levels, such as folders, projects or categories, like File Explorer. |
| `canvas` | Icons that float over the page | A page that should fill the whole window, such as a map, a drawing or a photo. It can have its own tools and details, which float too. |
| `mail` | Icons on the left, a list, and the open item next to it | One kind of thing that people read one after the other, such as messages, notes or recipes, like Outlook. |
| `tiles` | A start page with a big tile for each section | TVs, kiosks and apps for children, with up to about six places to go. |

What changes with the window's width:

| Width | `left` | `top` | `store` | `tabs` | `menu` | `single` | `explorer` | `canvas` | `mail` | `tiles` |
|---|---|---|---|---|---|---|---|---|---|---|
| Wide, from 1008 | The pane is open | The whole row | The bar | The whole row | The menus and the whole row | The whole row, if there is one | Tree, list and details side by side | Icons at the top, details on the right | Icons, list and item side by side | As many tiles in a row as fill the window best. Larger on big screens |
| Medium, from 640 | Icons only. The pane opens over the page | Sections that don't fit move under "More" | The same bar | Tabs get narrower, then the row scrolls | Commands that don't fit move under "More" | The row scrolls, and "More" lists all sections | The tree opens over the list and the details | The same | The same with a narrower list | The same |
| Phone, below 640 | Bottom bar | Bottom bar | Bottom bar | One tab at a time, and a button that lists them all | All menus behind one button, and a bottom bar with commands | Bottom bar. With one section, only the button for Settings | Either the list or the details, and a bottom bar | Icons at the top, details above the tools | The list with a bottom bar, or the open item | Two tiles in a row |

The two widths are `MediumWindowWidth` and `WideWindowWidth` in `Resources/Styles.xaml`. Everything that adapts to the
window uses them, so change them there. The page, its state and the way back survive a resize.

The bottom bar has room for five sections. With more, it shows four and a "More" button with the rest. It makes way while
the on-screen keyboard is open.
<!--#if (tabsShell)-->

How to open your own documents in tabs is in [document-tabs.md](./document-tabs.md).
<!--#endif-->
<!--#if (canvasShell)-->

How a page fills the window, and how it gets tools and details, is in [canvas-shell.md](./canvas-shell.md).
<!--#endif-->
<!--#if (tilesShell)-->

The colors and sizes of the tiles, and what to know about TVs and kiosks, are in [tiles-shell.md](./tiles-shell.md).
<!--#endif-->

The bar of the `store` shell is as wide as the longest title, up to 120. A longer title is cut off, and on Windows,
pointing at it shows all of it. The bar scrolls when the window is too low for all sections, for example on a phone held
sideways.

With `menu`, the bottom bar has the main commands instead, and the sections are in the "Go" menu.
<!--#if (menuShell)-->
How to add your own commands is in [menu-commands.md](./menu-commands.md).
<!--#endif-->

The `single` shell has the button for Settings in the title bar. Linux, the web and phones don't have one, so there it's in a
row above the page. The row with the sections hides while Settings is open, and the back button leads back. The shell still
works with four or more sections, but `top` shows them better. With about nine or more, you can scroll the row so far that Tab
skips the open section and goes to "More", and Shift+Tab stops there.

<!--#if (hasWindows || hasDesktop)-->
For a small tool you may also want [a smaller window](./window.md#size).

<!--#endif-->
With `explorer`, the folders are the first section. The other ones are below the tree, and their pages take the place of the
list and the details.
<!--#if (explorerShell)-->
How to show your own folders is in [explorer.md](./explorer.md).
<!--#endif-->

With `mail`, each section can have a list. Sections without one, such as Settings, use the whole width.
<!--#if (mailShell)-->
How to show your own list is in [lists.md](./lists.md).
<!--#endif-->

## Add a section

1. Add the page: view model, view and registration, as in [views.md](./views.md#adding-a-view).
2. Add a value to `NavigationSection`, and put it on the view with `[NavigationInfo(NavigationSection.Reports)]`.
3. Add one line to `AppSections.All` in `src/AppTemplate.Core/Navigation/AppSections.cs`:

   ```csharp
   new(NavigationSection.Reports, "Reports", "\uE9F9", navigation => navigation.Navigate<ReportsViewModel>()),
   ```

   That's the section, the key of its title, its icon from
   [Segoe Fluent Icons](https://learn.microsoft.com/windows/apps/design/style/segoe-fluent-icons-font), and what it opens.
   `IsFooter: true` puts it at the end with Settings.
4. Add the title to every `Resources.resw`.

The order in the list is the order on the screen, and the app starts in the first section. A page that opens from another
page, such as details, doesn't go into the list. The section it was opened from stays selected. If it should always be the
same one, give the page the `[NavigationInfo]` of that section.

`ReportsViewModel` is only an example, it isn't in the app.

## Put something in the title bar

The title bar has no search box, because an app has to decide what it finds. To add one, return it from your shell's
`TitleBarContent`:

```csharp
private readonly AutoSuggestBox _search = new()
{
    MaxWidth = 480,
    PlaceholderText = Localizer.Instance["Search"],
    QueryIcon = new SymbolIcon(Symbol.Find),
};

public UIElement? TitleBarContent => _search;
```

Linux, the web and phones have no title bar to draw into, so there it's a row above the shell. In a narrow window, the title
bar hides it, so don't make it the only way to something.

`TitleBarEnd` is for a button or two next to the window's own, such as Settings. The title bar never hides it, and shortens a
long app name instead. It's only for heads with a title bar. On the others, the shell has to show its buttons itself, as
`SingleShell` does when `WindowShell.HasTitleBar` is `false`.

Use `TitleBarContent` and `TitleBarEnd` together only if your app's name is short. The title bar doesn't shorten the name
then, and in a narrow window on Windows, a long one pushes the button under the window's own.

When something inside it moves without the whole content changing its size, such as a new tab that pushes a button along,
call `IWindowShell.UpdateTitleBarInput()`. Otherwise the mouse drags the window where the button is now.

## Switch to another shell

An app has only the shell it uses. [Bring the app up to date](./template-upgrades.md) first, because the new shell comes from
the newest template. Then:

1. Create a second app with the same name next to yours:

   ```bash
   dotnet new mzuno-app -n AppTemplate --shell top -o ../other-shell
   ```

   Create it with the same options as your app, because they change the files you copy. They're under `options` in
   `.template-state.json`: `"rating": "false"` there is `--rating false` here.

2. Make your `src/AppTemplate/Shells/` like the one from there: copy the files you don't have, and delete those of the template
   that it doesn't have, such as `LeftShell.xaml`.
3. In `App.xaml.cs`, register `TopShell` as the `IShell`:

   ```csharp
   services.AddScoped<IShell, TopShell>();
   ```

4. In `.template-state.json`, set `"shell": "top"`, so that upgrades change the right one. `mzuno-app upgrade --patch` stops if
   the template has no shell of that name.
5. Only for `tabs`: also copy `DocumentTab.cs`, `TabsViewModel.cs` and `WindowShellViewModel.cs` from
   `src/AppTemplate.Core/ViewModels/`, `Keyboard.cs` from `src/AppTemplate.Core/Infrastructure/`, their tests,
   `docs/document-tabs.md`, `TabViewItemMinWidth` from `Resources/Styles.xaml`, and the texts `NewTab`, `CloseTab` and
   `OpenTabsFormat` from every `Resources.resw`. Register the view model next to the shell:

   ```csharp
   services.AddScoped<TabsViewModel>();
   ```

6. Only for `menu`: also copy `src/AppTemplate.Core/Commands/`, `Keyboard.cs` from `src/AppTemplate.Core/Infrastructure/`,
   `MenuViewModel.cs` and `WindowShellViewModel.cs` from `src/AppTemplate.Core/ViewModels/`, their tests,
   `docs/menu-commands.md`, and the texts `FileMenu`, `GoMenu`, `HelpMenu`, `Menu`, `Exit` and `VersionFormat` from every
   `Resources.resw`. Register these next to the shell:

   ```csharp
   services.AddScoped<AppCommands>();
   services.AddScoped<MenuViewModel>();
   ```

7. Only for `explorer`: also do the steps of its
   [upgrade note](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-29-explorer-shell.md),
   because it comes with a section, view models and pages of its own.
8. Only for `canvas`: also copy `docs/canvas-shell.md`, and the texts `FullScreen`, `ExitFullScreen` and `CloseDetails` from
   every `Resources.resw`. Then
   [say which pages fill the window](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/canvas-shell.md). Coming
   from `canvas`, delete these, and remove `CanvasShell.Overlay` from your pages.
9. Only for `mail`: also do the steps of its
   [upgrade note](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-29-mail-shell.md),
   because it comes with a section, view models, pages and a package of its own.
10. Only for `tiles`: also do the steps of its
    [upgrade note](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-29-tiles-shell.md),
    because it comes with a section and a page of its own. Coming from `tiles`, remove the `Start` section and its page.
11. Delete the second app.

Otherwise, your sections and pages stay as they are.

## Write your own shell

A shell is a `UserControl` that implements `IShell`. Start from `TopShell`, the shorter one. It gets a
`SectionsViewModel`, with the sections and the selected one, and has these parts to build from:

| Part | What it does |
|---|---|
| `PageHost` | The open page. On heads without a title bar, it also has the back button. |
| `BottomBar` | The sections on phones, with "More" |
| `ShowSections` | The sections in a `NavigationView`. Comes with the `left`, `top` and `mail` shells |
| `SectionButton` | One section as an icon above its title, for a bar of your own. `isInSideBar` puts the mark of the open one beside it, `isIconOnly` moves the title into the tooltip |

An app with `tabs` or `menu` doesn't have these, because those shells use none of them. If yours needs one, copy it from an app
with `top`, and enter `top` in `.template-state.json`, as described below. With `tabs` or `menu` there, upgrades would leave out
changes to it.

An app with `explorer` or `mail` doesn't have `PageHost`, because those shells don't use it. Copy it from an app with `top`.

An app with `canvas` doesn't have the first three, because that shell doesn't use them. If yours needs one, copy it from an
app with `top`, and enter `top` in `.template-state.json`, as described below. With `canvas` there, upgrades would leave out
changes to it. The same goes for an app with `tiles`, which has only `PageHost`.

Give it a name of its own, such as `ContosoShell`, and register it in `App.xaml.cs` as above.

In `.template-state.json`, `"shell"` still has to be one of the template's. Enter one that comes with every shared part yours
uses, because upgrades can remove the other parts. With `ShowSections`, that's `left` or `top`, even if yours looks more like
another one. `mzuno-app upgrade --patch` then leaves your shell alone, and lists changes to the template's as skipped, so you
can decide whether yours needs them too. If a newer template no longer has the shell you use, it's your own from then on, so
choose one here the same way. `mzuno-app adopt` leaves the entry out for a shell it doesn't know, which counts as `left`.

A few rules keep it working everywhere:

- **One `PageHost`, at every width.** A second one would lose the page and the way back when the window is resized. Move
  and hide things around it with visual states instead. A shell that keeps several pages open, such as one in each tab, needs a
  frame for each. It returns the open one as `RootFrame`, and raises `RootFrameChanged` when that's another one.
- **Use the two shared widths** in `AdaptiveTrigger`, not your own.
- **Report every choice to `SectionsViewModel.Choose`, and take the selection from `Selected`.** Choosing the open section
  does nothing, so a control's `SelectionChanged` can call it directly, also after Back. When the open page refuses to be left,
  `PropertyChanged` reports the same section again, so that your control goes back to it. `ShowSections` and `BottomBar` do
  this for you.
- **Name the items for UI tests** with the section's `AutomationId`, as `ShowSections` and `BottomBar` do. From 640 up,
  `SettingsItem` has to open Settings without anything else being opened first, because UI tests start there.
- **Everything you can touch is at least 44 high and wide.**
- **Make a bar of your own one stop for Tab,** at the open section, with the arrow keys moving inside. Set
  `TabFocusNavigation="Once"` on the element that scrolls, because one further out has no effect. Tell screen readers the
  place of each section with `AutomationProperties.PositionInSet` and `SizeOfSet`. `NavigationView` has this built in.
- **Let it scroll when the window is low.** A phone held sideways is wider than 640, but only about 370 high. Bring the open
  section into view again when the bar appears or its height changes.
- **Call `UpdateTitleBarInput()`** as described above, if you put something in the title bar.
- **To go behind the title bar and a phone's notch,** return `true` from `FillsWindow`. `WindowShell` then leaves it to you to
  keep your parts clear of them. It calls `OnTitleBarHeightChanged` for the one, and `VisibleBoundsPadding` tells the other.
- **Leave the window's title to `WindowShell`.** It has the open page's name. With something in the title bar, WinUI writes
  the plain app name over it when a narrow window gets wide again, and `WindowShell` sets it back. If your shell shows the
  page's name in the title bar itself, return `false` from `ShowsTitle`.
- **Set the shell's `Background`** if the title bar should have a color of its own instead of Mica.
<!--#if (rating)-->
- **Keep a moment for the rating prompt.** [The app asks](./app-rating.md#when-the-app-asks) when someone comes back to the
  main page. If that moment never comes in your shell, ask at another one, such as after something was finished.
<!--#endif-->

Try it at 390, 800 and 1180 wide, in light, dark and high contrast, and with the keyboard only.
