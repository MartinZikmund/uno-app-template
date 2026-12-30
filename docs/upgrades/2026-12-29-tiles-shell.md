---
title: Another shell, which starts with big tiles
impact: optional
features: []
platforms: []
---

## Why

TVs, kiosks and apps for children need few words, big targets, and a way to use everything with a remote. In `TilesShell`, the
app starts with a big tile for each section. A tile opens its page, and Back returns to the tiles, with the focus on the one
people came from. Settings is a small button above them.

## Who is affected

Only apps that want this shell. Skip this if yours has another one and should keep it, or if it doesn't have
`src/AppTemplate/Shells/` yet. That comes with
[Move the navigation into a shell](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-28-app-shells.md).

## Steps

1. Create a new app with the same name, somewhere outside your repository, to copy files from:

   ```bash
   dotnet new install MZikmund.UnoApp.Templates
   dotnet new mzuno-app -n AppTemplate --shell tiles -o ../fresh-app
   ```

   Create it with the same options as your app, because they change some of these files. Yours are under `options` in
   `.template-state.json`.

2. Copy these into your app:

   - `src/AppTemplate/Shells/TilesShell.xaml`, `TilesShell.xaml.cs`, `SectionTile.xaml` and `SectionTile.xaml.cs`
   - `src/AppTemplate/Shells/PageHost.xaml` and `PageHost.xaml.cs`, if you don't have them
   - `src/AppTemplate/Views/StartView.xaml` and `StartView.xaml.cs`
   - `src/AppTemplate.Core/ViewModels/StartViewModel.cs`, and `LastInput.cs` and `TileLayout.cs` from
     `src/AppTemplate.Core/Infrastructure/`
   - `tests/AppTemplate.Core.Tests/ViewModels/StartViewModelTests.cs`, and `LastInputTests.cs` and `TileLayoutTests.cs` from
     `tests/AppTemplate.Core.Tests/Infrastructure/`
   - `docs/tiles-shell.md` and `docs/shells.md`

3. Delete the shell you have, such as `LeftShell.xaml` and `LeftShell.xaml.cs`, and what only the other shells use:
   `NavigationViewSections.cs`, `BottomBar.xaml`, `BottomBar.xaml.cs`, `SectionButton.xaml` and `SectionButton.xaml.cs`.
4. Add the page with the tiles as a section. In `src/AppTemplate.Core/Navigation/NavigationSection.cs`:

   ```csharp
   Start,
   ```

   And as the first line in `AppSections.All`, so that the app starts there and every way back ends there:

   ```csharp
   // The page with the tiles. It has to be first, so that the app starts there and every way back ends there.
   new(NavigationSection.Start, "ApplicationName", "\uE71D", navigation => navigation.Navigate<StartViewModel>()),
   ```

5. In `RegisterServices` in `src/AppTemplate/App.xaml.cs`, register the page with the other ones:

   ```csharp
   service.RegisterView(typeof(Views.StartView), typeof(StartViewModel));
   ```

   And the shell instead of the old one. The view model is scoped, because it remembers the last tile:

   ```csharp
   services.AddScoped<IShell, TilesShell>();
   services.AddScoped<StartViewModel>();
   ```

6. Only with the rating prompt: it should come when people are back at the tiles. If `WindowShellViewModel.cs` still has
   `AskForRatingOnReturnAsync`, add `private bool _hasTiles;` to the class, and change this in the method:

   ```csharp
   // Before
   if (page is not MainViewModel)

   // After
   var isMainPage =
       // People come back to the tiles, so the page behind the first one is like any other.
       (_hasTiles |= page is StartViewModel) ? page is StartViewModel :
       page is MainViewModel;
   if (!isMainPage)
   ```

7. In `.template-state.json`, set `"shell": "tiles"`, so that upgrades change the right one.
8. Delete the new app.

## Verify

Run the tests, then the app. It starts with a tile for each section and a small button for Settings. With the arrow keys and
Enter, open the second tile, and go back with Escape: the second tile has the focus again. Below 640, there are two tiles in a row.
