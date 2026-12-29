---
title: Another shell, with a menu bar and a row of commands
impact: optional
features: []
platforms: []
---

## Why

Editors and tools have many commands and one place to work. For those, there's now a shell with menus such as File and Help,
and a row with the main commands below them. On phones, all menus are behind one button, and the main commands are at the
bottom.

An app describes each command once, in `AppCommands`. The menus, both bars and the shortcuts come from there. A page can have
commands of its own, which show only while it's open.

For that, `WindowShellViewModel` now tells which page is open, in `CurrentPage`. It was a private field before.

## Who is affected

Only apps that want this shell. An app that keeps its shell, or has one of its own, doesn't have to do anything.

If your app doesn't have `src/AppTemplate/Shells/` yet, start with
[Move the navigation into a shell](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-28-app-shells.md).

## Steps

1. Create a new app with the same name, somewhere outside your repository, to copy files from:

   ```bash
   dotnet new install MZikmund.UnoApp.Templates
   dotnet new mzuno-app -n AppTemplate --shell menu -o ../fresh-app
   ```

   Copy these into your app, then delete it:

   - `src/AppTemplate/Shells/MenuShell.xaml` and `MenuShell.xaml.cs`
   - `src/AppTemplate.Core/Commands/`, the whole folder
   - `src/AppTemplate.Core/ViewModels/MenuViewModel.cs`
   - `src/AppTemplate.Core/Infrastructure/Keyboard.cs`
   - `tests/AppTemplate.Core.Tests/Commands/`, the whole folder, `ViewModels/MenuViewModelTests.cs` and
     `Infrastructure/KeyboardTests.cs`
   - `docs/menu-commands.md` and `docs/shells.md`

   If your app was created with other options, such as no dialogs, create the new one with the same.

2. In `src/AppTemplate.Core/ViewModels/WindowShellViewModel.cs`, replace the `_currentPage` field with a property, and
   `_currentPage` with `CurrentPage` in the rest of the file. `mzuno-app upgrade --patch` does this for you. Before:

   ```csharp
   private ViewModelBase? _currentPage;
   ```

   After:

   ```csharp
   [ObservableProperty]
   public partial ViewModelBase? CurrentPage { get; private set; }
   ```

3. In `RegisterServices` in `src/AppTemplate/App.xaml.cs`, replace the line with your shell. This needs
   `using AppTemplate.Core.Commands;`:

   ```csharp
   services.AddScoped<IShell, MenuShell>();
   services.AddScoped<AppCommands>();
   services.AddScoped<MenuViewModel>();
   ```

4. Add these texts to every `Resources.resw`:

   | Name | English | Czech |
   |---|---|---|
   | `FileMenu` | File | Soubor |
   | `GoMenu` | Go | Přejít |
   | `HelpMenu` | Help | Nápověda |
   | `Menu` | Menu | Nabídka |
   | `Exit` | Exit | Ukončit |
   | `VersionFormat` | Version {0} | Verze {0} |

5. Delete your old shell's two files, and `PageHost`, `BottomBar`, `SectionButton` and `NavigationViewSections` if nothing else
   uses them. In `.template-state.json`, set `"shell": "menu"`.
6. Add your own commands to `AppCommands`, as described in `docs/menu-commands.md`.

## Verify

```bash
dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj
```

Then run the app. Open Settings with Ctrl+comma, and go back with Alt+Left, or ⌘+[ on a Mac (the key right of P). Make
the window narrower than 640: the menus move behind a button, the commands to the bottom, and the same page stays open.
