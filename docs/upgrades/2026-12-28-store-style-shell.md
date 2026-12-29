---
title: Add a shell with a narrow bar on the left, like the Microsoft Store's
impact: optional
features: []
platforms: []
---

## Why

There's a third shell to choose from. `StoreShell` shows every section as an icon above its title, in a narrow bar on the
left. From 640 wide the bar always looks the same, and phones have the bottom bar. It fits apps with three to seven sections
that have short titles.

`SectionButton`, which the bottom bar uses too, now shows the whole title in a tooltip when it's cut off. For now,
that works on Windows only.

## Who is affected

Apps that want this shell, and apps with titles that are too long for the bottom bar. Everyone else can skip this.

Apply [Move the navigation into a shell](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-28-app-shells.md)
first.

## Steps

1. Create a new app with the same name, somewhere outside your repository, to copy files from:

   ```bash
   dotnet new install MZikmund.UnoApp.Templates
   dotnet new mzuno-app -n AppTemplate --shell store -o ../fresh-app
   ```

2. Copy `src/AppTemplate/Shells/SectionButton.xaml`, `SectionButton.xaml.cs` and `docs/shells.md` from it into your app.
3. To switch to the new shell, copy `src/AppTemplate/Shells/StoreShell.xaml` and `StoreShell.xaml.cs` too, and delete the
   shell you have, such as `LeftShell.xaml` and `LeftShell.xaml.cs`. Delete `NavigationViewSections.cs` as well, which only
   the other shells use.
4. In `RegisterServices` in `src/AppTemplate/App.xaml.cs`, register it instead of the old one:

   ```csharp
   services.AddScoped<IShell, StoreShell>();
   ```

5. In `.template-state.json`, set `"shell": "store"`, so that upgrades change the right one.
6. Delete the new app.

Your sections and pages stay as they are.

## Verify

Run the app. The sections are in a narrow bar on the left, with a mark beside the open one. Make the window narrower: at
about 640 the bar moves to the bottom, with the same page open.
