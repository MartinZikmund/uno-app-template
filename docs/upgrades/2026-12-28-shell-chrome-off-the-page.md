---
title: Extend the title bar on desktop and keep the shell's buttons off the page
impact: recommended
features: []
platforms: [android, ios, tvos, windows, desktop, wasm]
---

## Why

Only the Windows (WinAppSDK) head had the custom title bar. Everywhere else, the shell drew on top of the page: in a
narrow window the back and menu buttons covered its title, and in Dev builds the DEV badge covered its top right corner.

Uno Platform 7 supports the `TitleBar` control and extending into the title bar on the Desktop head on Windows and
macOS. Those heads now use the same title bar as WinAppSDK, with the buttons and the badge in it. Linux, WebAssembly
and mobile have no title bar to extend into, so there the page leaves one row free for the buttons and the badge.

## Who is affected

Apps that use the template's `WindowShell` and Uno.Sdk 7.0 or later. If you already move `InnerFrame` down for the
buttons or the badge, remove that.

## Steps

1. In `src/AppTemplate/WindowShell.xaml`:
   - Rename every `win:TitleBar` element to `TitleBar`, including `win:TitleBar.Resources` and the other properties.
   - Replace the icon. Uno draws nothing for `ImageIconSource` in a title bar
     ([unoplatform/uno#25465](https://github.com/unoplatform/uno/issues/25465)):

     ```xml
     <!--  Before  -->
     <ImageIconSource ImageSource="ms-appx:///Assets/Icons/icon_foreground.png" />

     <!--  After  -->
     <BitmapIconSource ShowAsMonochrome="False" UriSource="ms-appx:///Assets/Icons/icon_foreground.png" />
     ```

   - On the `NavigationView`, replace the four `win:` and `not_win:` attributes with these two:

     ```xml
     IsBackButtonVisible="Collapsed"
     IsPaneToggleButtonVisible="False"
     ```

   - Replace the `not_win:Border` around the second `DevChannelBadge`:

     ```xml
     <Border
         x:Name="PageRowBadge"
         Grid.RowSpan="2"
         Height="48"
         HorizontalAlignment="Right"
         VerticalAlignment="Top"
         Visibility="Collapsed">
         <controls:DevChannelBadge Margin="8,0" VerticalAlignment="Center" />
     </Border>
     ```

   - Delete the `win`, `not_win` and `mc` namespaces and `mc:Ignorable`, unless you use them elsewhere in the file.

2. In `src/AppTemplate/WindowShell.xaml.cs`, add a field:

   ```csharp
   private readonly bool _hasTitleBar = AppWindowTitleBar.IsCustomizationSupported();
   ```

   Remove `#if !HAS_UNO` and `#endif` around `AppTitleBar_BackRequested` and `AppTitleBar_PaneToggleRequested`, replace
   the `#if` block in `SetTitleBar` with one line, and the `#if` block in `CustomizeWindow` with an `if`:

   ```csharp
   // In SetTitleBar
   _associatedWindow.SetTitleBar(titleBar ?? (_hasTitleBar ? AppTitleBar : null));

   // In CustomizeWindow
   if (_hasTitleBar)
   {
       _associatedWindow.ExtendsContentIntoTitleBar = true;
       _associatedWindow.AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
       _associatedWindow.SetTitleBar(AppTitleBar);
   }
   else
   {
       ShowButtonsInPage();
   }
   ```

   Then add:

   ```csharp
   // The back and menu buttons float over the page in minimal mode, and the Dev badge always does.
   private const double ButtonsRowHeight = 48;

   // Linux, WebAssembly and mobile have no title bar to extend into.
   private void ShowButtonsInPage()
   {
       AppTitleBar.Visibility = Visibility.Collapsed;
       PageRowBadge.Visibility = Visibility.Visible;
       NavView.IsBackButtonVisible = NavigationViewBackButtonVisible.Auto;
       NavView.IsPaneToggleButtonVisible = true;
       NavView.DisplayModeChanged += (_, _) => UpdateContentInset();

       // A window that starts out narrow never raises DisplayModeChanged, because Minimal is the default.
       UpdateContentInset();
   }

   private void UpdateContentInset()
   {
       var isRowInUse = NavView.DisplayMode == NavigationViewDisplayMode.Minimal || AppEnvironment.IsDevChannel;
       InnerFrame.Margin = new(0, isRowInUse ? ButtonsRowHeight : 0, 0, 0);
   }
   ```

3. In `UpdateTitleBarTheming` in `src/AppTemplate/Services/Theming/ThemeManager.cs`, replace `#if !HAS_UNO` and its
   `#endif` with a check, so the window buttons follow the theme on the Desktop head too. It needs
   `using Microsoft.UI.Windowing;`:

   ```csharp
   if (!AppWindowTitleBar.IsCustomizationSupported())
   {
       return;
   }
   ```

## Verify

Run the Desktop head on Windows or macOS. The back and menu buttons, the title and the DEV badge are in the window's
title bar, and dragging it moves the window. On other platforms, open Settings in a narrow window: its title is below
the back and menu buttons.
