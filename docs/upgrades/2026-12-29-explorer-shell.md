---
title: Another shell, with folders, a list and details
impact: optional
features: []
platforms: []
---

## Why

Some apps have their content in levels: folders, projects or categories with items in them. For those, there's now a shell
like File Explorer, with a tree, the open folder as a list, the page of an item next to it, and the path above them. On phones,
it shows one level at a time.

The app only says what's in a folder, in `IExplorerSource`. The shell loads a folder when somebody opens it, and shows when it
is loading, empty or couldn't be loaded.

## Who is affected

Only apps that want this shell. An app that keeps its shell, or has one of its own, doesn't have to do anything.

If your app doesn't have `src/AppTemplate/Shells/` yet, start with
[Move the navigation into a shell](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-28-app-shells.md).

## Steps

1. Create a new app with the same name, somewhere outside your repository, to copy files from:

   ```bash
   dotnet new install MZikmund.UnoApp.Templates
   dotnet new mzuno-app -n AppTemplate --shell explorer -o ../fresh-app
   ```

   Copy these into your app, then delete it:

   - `src/AppTemplate/Shells/ExplorerShell.xaml` and `ExplorerShell.xaml.cs`
   - `src/AppTemplate/Views/FolderView` and `SampleItemView`, each `.xaml` and `.xaml.cs`
   - `src/AppTemplate.Core/Explorer/`, the whole folder
   - `ExplorerViewModel.cs`, `FolderViewModel.cs` and `SampleItemViewModel.cs` from `src/AppTemplate.Core/ViewModels/`
   - `src/AppTemplate.Core/Infrastructure/Keyboard.cs`
   - `tests/AppTemplate.Core.Tests/Explorer/`, the whole folder, and `Infrastructure/KeyboardTests.cs`
   - `docs/explorer.md` and `docs/shells.md`

   If your app was created with other options, such as no rating prompt, create the new one with the same.

2. Add the section. In `NavigationSection.cs`:

   ```csharp
   Folders,
   ```

   And as the first line in `AppSections.All`, or further down if your app shouldn't start in the folders:

   ```csharp
   new(NavigationSection.Folders, "SampleFolders", "\uE8B7", navigation => navigation.Navigate<FolderViewModel>()),
   ```

3. In `RegisterServices` in `src/AppTemplate/App.xaml.cs`, replace the line with your shell. This needs
   `using AppTemplate.Core.Explorer;`:

   ```csharp
   services.AddScoped<IShell, ExplorerShell>();
   services.AddScoped<ExplorerViewModel>();
   services.AddScoped<IExplorerSource, SampleFolders>();
   ```

   Register the two pages with the other ones:

   ```csharp
   service.RegisterView(typeof(Views.FolderView), typeof(FolderViewModel));
   service.RegisterView(typeof(Views.SampleItemView), typeof(SampleItemViewModel));
   ```

   ```csharp
   services.AddTransient<FolderViewModel>();
   services.AddTransient<SampleItemViewModel>();
   ```

4. Copy these texts from the new app to every `Resources.resw`: `ShowFolders`, `OtherSections`, `Path`, `Folder`,
   `FolderLoading`, `FolderEmpty`, `FolderFailed`, `TryAgain`, `NothingOpen`, and those that start with `Sample`. If your app
   already has one of the names for something else, rename it in the new files.
5. Delete your old shell's two files, and `PageHost` and `NavigationViewSections` if nothing else uses them. In
   `.template-state.json`, set `"shell": "explorer"`.
6. Show your own folders instead of the made-up ones, as described in `docs/explorer.md`.

## Verify

Run the tests, then start the app at 1180, 800 and 390 wide. Open a few folders and an item, jump back through the path, and
press Back until you're where you started. Settings has to be reachable at each width.
