---
title: Another shell, where the page fills the window and everything else floats over it
impact: optional
features: []
platforms: []
---

## Why

A map, a drawing or a photo wants the whole window. In `CanvasShell`, such a page reaches every edge, also behind the title
bar and a phone's notch. The sections float over it, together with the page's own tools and details, and a button for full
screen on Windows and Linux. Ordinary pages, such as Settings, still start below the sections.

For that, a shell can now fill the whole window. Nothing changes in an app that keeps its shell.

## Who is affected

Only apps that want this shell. Skip this if yours has another one and should keep it, or if it doesn't have
`src/AppTemplate/Shells/` yet. That comes with
[Move the navigation into a shell](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-28-app-shells.md).

## Steps

1. Create a new app with the same name, somewhere outside your repository, to copy files from:

   ```bash
   dotnet new install MZikmund.UnoApp.Templates
   dotnet new mzuno-app -n AppTemplate --shell canvas -o ../fresh-app
   ```

   Create it with the same options as your app, because they change some of these files. Yours are under `options` in
   `.template-state.json`.

2. Copy these into your app:

   - `src/AppTemplate/Shells/CanvasShell.xaml`, `CanvasShell.xaml.cs` and `CanvasShellOverlay.cs`
   - `src/AppTemplate/Shells/SectionButton.xaml` and `SectionButton.xaml.cs`
   - `docs/canvas-shell.md` and `docs/shells.md`

3. Delete the shell you have, such as `LeftShell.xaml` and `LeftShell.xaml.cs`, and what only the other shells use:
   `NavigationViewSections.cs`, `BottomBar.xaml`, `BottomBar.xaml.cs`, `PageHost.xaml` and `PageHost.xaml.cs`.
4. In `src/AppTemplate/Shells/IShell.cs`, add these, unless they're there already:

   ```csharp
   /// <summary>
   /// Whether the shell reaches every edge of the window, also behind the title bar and a phone's notch. It then keeps
   /// its own parts clear of them.
   /// </summary>
   bool FillsWindow => false;

   /// <summary>
   /// Tells a shell that <see cref="FillsWindow"/> how much the title bar covers. Zero in full screen, and without one.
   /// </summary>
   void OnTitleBarHeightChanged(double height)
   {
   }
   ```

5. In `src/AppTemplate/WindowShell.xaml`, give the outer grid this name, unless it has it already:

   ```xml
   <Grid x:Name="Root" toolkit:VisibleBoundsPadding.PaddingMask="All">
   ```

6. In `src/AppTemplate/WindowShell.xaml.cs`, with `using Microsoft.UI.Input;` and
   `using Uno.UI.Behaviors;`, add the fields and the two methods, unless they're there already:

   ```csharp
   private bool _isFullScreen;
   private IconSource? _titleBarIcon;

   // Puts the shell behind the title bar.
   private void FillWindow()
   {
       VisibleBoundsPadding.SetPaddingMask(Root, VisibleBoundsPadding.PaddingMask.None);
       Grid.SetRow(ShellHost, 0);
       Grid.SetRowSpan(ShellHost, 2);
       Canvas.SetZIndex(ShellHost, -1);

       if (HasTitleBar)
       {
           AppTitleBar.SizeChanged += (_, e) => _shell.OnTitleBarHeightChanged(e.NewSize.Height);
           _associatedWindow.AppWindow.Changed += HideTitleBarInFullScreen;
       }
   }

   private void HideTitleBarInFullScreen(AppWindow sender, AppWindowChangedEventArgs args)
   {
       var isFullScreen = sender.Presenter.Kind == AppWindowPresenterKind.FullScreen;
       if (args.DidPresenterChange && isFullScreen != _isFullScreen)
       {
           _isFullScreen = isFullScreen;
           AppTitleBar.Visibility = isFullScreen ? Visibility.Collapsed : Visibility.Visible;

           // Hidden, it would still take the mouse where it was, and open the window's menu instead of its icon.
           (AppTitleBar.IconSource, _titleBarIcon) = (_titleBarIcon, AppTitleBar.IconSource);
   #if WINDOWS
           if (isFullScreen)
           {
               InputNonClientPointerSource.GetForWindowId(sender.Id).ClearRegionRects(NonClientRegionKind.Caption);
           }
   #elif __DESKTOP__
           // Uno would leave the window's own buttons over the page, and a click on Settings would close the app.
           if (OperatingSystem.IsWindows())
           {
               sender.TitleBar.PreferredHeightOption = isFullScreen ? TitleBarHeightOption.Collapsed : TitleBarHeightOption.Tall;
           }
   #endif
           _shell.OnTitleBarHeightChanged(isFullScreen ? 0 : AppTitleBar.ActualHeight);
       }
   }
   ```

   And the same for this call in the constructor, right after `CustomizeWindow();`:

   ```csharp
   if (_shell.FillsWindow)
   {
       FillWindow();
   }
   ```

7. In `RegisterServices` in `src/AppTemplate/App.xaml.cs`, register the shell instead of the old one:

   ```csharp
   services.AddScoped<IShell, CanvasShell>();
   ```

8. Add the texts to `src/AppTemplate/Strings/en/Resources.resw`, and translated to your other languages:

   ```xml
   <data name="FullScreen" xml:space="preserve">
     <value>Full screen</value>
   </data>
   <data name="ExitFullScreen" xml:space="preserve">
     <value>Exit full screen</value>
   </data>
   <data name="CloseDetails" xml:space="preserve">
     <value>Close details</value>
   </data>
   ```

9. Say which pages fill the window, for example in the constructor of `src/AppTemplate/Views/MainView.xaml.cs`, after
   `InitializeComponent()`. [canvas-shell.md](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/canvas-shell.md)
   has the rest, such as tools and details:

   ```csharp
   Shells.CanvasShell.SetOverlay(this, new());
   ```

10. In `.template-state.json`, set `"shell": "canvas"`, so that upgrades change the right one.
11. Delete the new app.

## Verify

Run the app. The first page reaches up behind the title bar, with the sections floating over it at the top left. Settings
starts below the sections. Make the window narrower than 640: the same page is still open. On Windows and Linux, F11 switches
to full screen, and Esc back.
