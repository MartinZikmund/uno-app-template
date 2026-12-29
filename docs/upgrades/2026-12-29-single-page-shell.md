---
title: Add a shell with a single page, for small tools
impact: optional
features: []
platforms: []
---

## Why

There's another shell to choose from. `SingleShell` is for tools such as a calculator, a timer or a converter: the page fills
the window, and Settings is a button in the title bar. With two or three sections, a row above the page switches between
them, and phones have the bottom bar.

For that, a shell can now put something at the end of the title bar, with `IShell.TitleBarEnd`.

## Who is affected

Only apps that want this shell, or a button of their own at the end of the title bar. If you've written your own `IShell`, you
don't have to do anything: it compiles and looks as before.

Apply [Move the navigation into a shell](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-28-app-shells.md)
first.

## Steps

For `TitleBarEnd` alone, do only steps 2 and 3.

1. Create a new app with the same name, somewhere outside your repository, to copy files from:

   ```bash
   dotnet new install MZikmund.UnoApp.Templates
   dotnet new mzuno-app -n AppTemplate --shell single -o ../fresh-app
   ```

2. In `src/AppTemplate/Shells/IShell.cs`, add:

   ```csharp
   /// <summary>
   /// What to show at the end of the title bar, such as a Settings button. A long app name is shortened to make room for it,
   /// but not next to <see cref="TitleBarContent"/>. Heads without a title bar don't use it, so there the shell has to show
   /// the same itself.
   /// </summary>
   UIElement? TitleBarEnd => null;
   ```

3. In `src/AppTemplate/WindowShell.xaml`, give it a place next to the Dev badge. Before:

   ```xml
   <TitleBar.RightHeader>
       <controls:DevChannelBadge Margin="8,0" VerticalAlignment="Center" />
   </TitleBar.RightHeader>
   ```

   After:

   ```xml
   <TitleBar.RightHeader>
       <StackPanel Orientation="Horizontal">
           <controls:DevChannelBadge Margin="8,0" VerticalAlignment="Center" />
           <Border x:Name="TitleBarEnd" />
       </StackPanel>
   </TitleBar.RightHeader>
   ```

   In `CustomizeWindow` in `WindowShell.xaml.cs`, fill it after the `if (titleBarContent is FrameworkElement content)` block:

   ```csharp
   TitleBarEnd.Child = _shell.TitleBarEnd;
   TitleBarEnd.SizeChanged += (_, _) => UpdateTitleBarInput();
   ```

4. Copy `src/AppTemplate/Shells/SingleShell.xaml`, `SingleShell.xaml.cs` and `docs/shells.md` from the new app into yours.
   Delete the shell you have, such as `LeftShell.xaml` and `LeftShell.xaml.cs`, and `NavigationViewSections.cs`, which this one
   doesn't use.
5. In `RegisterServices` in `src/AppTemplate/App.xaml.cs`, register it instead of the old one:

   ```csharp
   services.AddScoped<IShell, SingleShell>();
   ```

6. In `.template-state.json`, set `"shell": "single"`, so that upgrades change the right one.
7. Delete the new app.

Your sections and pages stay as they are.

## Verify

Run the app. There's no pane, and a gear in the title bar opens Settings. The back button leads back. Make the window narrower
than 640: with several sections, they move to the bottom, and the same page stays open.
