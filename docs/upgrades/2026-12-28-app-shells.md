---
title: Move the navigation into a shell, with one list of sections and a bottom bar on phones
impact: recommended
features: []
platforms: []
---

## Why

The navigation was part of `WindowShell`, and every page needed changes in three places there. On phones it was a pane
behind a menu button, with the back button floating over the page.

Now `AppSections` in Core lists the app's sections once, and a shell shows them: `LeftShell` is the pane you have, with a
bottom bar in narrow windows and on phones. New apps can choose another shell, and yours can switch later. It also fixes:

- Back selects the right section again, also for sections other than the first one and Settings.
- In a narrow window, a long app name, the page's title and the Dev badge no longer cover the window's own buttons.
- On a scaled display, the title bar no longer keeps too much room free next to the window's buttons.
- The search box in the title bar is gone. It never did anything.

## Who is affected

Every app that still has a `NavigationView` in `WindowShell.xaml`. If you've built your own navigation there, you can skip
this, but later changes to the template's navigation won't fit your app.

Apply [Extend the title bar on desktop](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-28-shell-chrome-off-the-page.md)
and [Window size and title bar](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-28-window-size-and-title-bar.md)
first.

## Steps

`mzuno-app upgrade --patch` applies all of this, except where you've changed the same lines. You'll have to do step 2
yourself in any case, because only you know your pages.

The patch also records `"shell": "left"` in `.template-state.json`. Leave it like that if you make a shell of your own:
[Write your own shell](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/shells.md#write-your-own-shell)
explains what upgrades do then.

1. Create a new app with the same name, somewhere outside your repository, to copy files from:

   ```bash
   dotnet new install MZikmund.UnoApp.Templates
   dotnet new mzuno-app -n AppTemplate -o ../fresh-app
   ```

   Copy these into your app, then delete it:

   - `src/AppTemplate/Shells/`, the whole folder
   - `src/AppTemplate.Core/Navigation/AppSection.cs` and `AppSections.cs`
   - `src/AppTemplate.Core/ViewModels/SectionItem.cs` and `SectionsViewModel.cs`
   - `src/AppTemplate/Controls/DevChannelBadge.xaml` and `DevChannelBadge.xaml.cs`
   - `tests/AppTemplate.Core.Tests/Navigation/AppSectionsTests.cs`, `ViewModels/SectionsViewModelTests.cs` and
     `Fakes/FakeNavigationService.cs`
   - `docs/shells.md`

   `SectionsViewModel` asks whether a page is open. In `src/AppTemplate.Core/Services/INavigationService.cs`, add:

   ```csharp
   /// <summary>Whether the open frame shows a page. That page may have no section.</summary>
   bool HasPage { get; }
   ```

   And in `src/AppTemplate/Services/Navigation/NavigationService.cs`:

   ```csharp
   public bool HasPage => Frame.Content is not null;
   ```

2. In `AppSections.cs`, add a line for each `NavigationViewItem` you have. For example, this item and its `case` in
   `NavigateToSection`:

   ```xml
   <NavigationViewItem Content="{markup:Localize Key=Reports}" Tag="Reports">
       <NavigationViewItem.Icon>
           <FontIcon Glyph="&#xE9F9;" />
       </NavigationViewItem.Icon>
   </NavigationViewItem>
   ```

   become:

   ```csharp
   new(NavigationSection.Reports, "Reports", "\uE9F9", navigation => navigation.Navigate<ReportsViewModel>()),
   ```

   Keep Settings last, with `IsFooter: true`.

3. In `src/AppTemplate/WindowShell.xaml`:

   - On the `TitleBar`, remove `IsPaneToggleButtonVisible`, `PaneToggleRequested` and `Subtitle`, and the `TitleBar.Content`
     with the search box. If you made that box work, move it to the shell's `TitleBarContent`, as described in
     `docs/shells.md`.
   - Replace the whole `NavigationView` and the `PageRowBadge` after it with:

     ```xml
     <!--  What the shell puts in the title bar, on heads without one.  -->
     <Border x:Name="TitleBarContentRow" />

     <!--  The navigation and the pages  -->
     <Border x:Name="ShellHost" Grid.Row="1" />
     ```

4. In `src/AppTemplate/WindowShell.xaml.cs`:

   - Delete the `Navigation` region, except `AppTitleBar_BackRequested`, which becomes:

     ```csharp
     private void AppTitleBar_BackRequested(TitleBar sender, object args) => ViewModel.GoBack();
     ```

   - Replace the `_hasTitleBar` field with a property, and use it everywhere:

     ```csharp
     /// <summary>
     /// Whether the app draws the window's title bar. Linux, the web and phones have none to draw into.
     /// </summary>
     public static bool HasTitleBar { get; } = AppWindowTitleBar.IsCustomizationSupported();
     ```

   - Add two fields, and create the shell in the constructor, right after `windowShellProvider.SetShell(...)`. Remove the
     later line that sets `ViewModel`. This needs `using AppTemplate.Shells;`:

     ```csharp
     private readonly SectionsViewModel _sections;
     private readonly IShell _shell;
     ```

     ```csharp
     ViewModel = ServiceProvider.GetRequiredService<WindowShellViewModel>();
     _sections = ServiceProvider.GetRequiredService<SectionsViewModel>();
     _shell = ServiceProvider.GetRequiredService<IShell>();
     ShellHost.Child = (UIElement)_shell;
     ```

   - Return the shell's frame, and use `RootFrame` instead of `InnerFrame` in the rest of the file:

     ```csharp
     public Frame RootFrame => _shell.RootFrame;
     ```

   - In the `Navigated` handler, replace `UpdateNavigationViewSelection();` with `_sections.UpdateSelection();`.
   - In the constructor, open the first page and keep the subtitle up to date:

     ```csharp
     Loaded += (_, _) => _sections.OpenFirst();
     SizeChanged += (_, _) => UpdateSubtitle();
     UpdateSubtitle();
     ```

     ```csharp
     // A narrow window has room for the app's name only.
     // Not a visual state: WinUI's TitleBar crashes when a setter empties its subtitle.
     private void UpdateSubtitle() =>
         AppTitleBar.Subtitle = ActualWidth < (double)Application.Current.Resources["MediumWindowWidth"] ? "" : ViewModel.Title;
     ```

     Call `UpdateSubtitle()` in `ViewModel_PropertyChanged` too, when `Title` changes.
   - In `CustomizeWindow`, show what the shell puts in the title bar:

     ```csharp
     var titleBarContent = _shell.TitleBarContent;
     if (HasTitleBar)
     {
         _associatedWindow.ExtendsContentIntoTitleBar = true;
         _associatedWindow.AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
         _associatedWindow.SetTitleBar(AppTitleBar);
         AppTitleBar.Content = titleBarContent;
         if (titleBarContent is FrameworkElement content)
         {
             content.SizeChanged += (_, _) => UpdateTitleBarInput();
         }
     }
     else
     {
         AppTitleBar.Visibility = Visibility.Collapsed;
         TitleBarContentRow.Child = titleBarContent;
     }
     ```

   - Make `UpdateTitleBarInput` public, and add it to `src/AppTemplate/Infrastructure/IWindowShell.cs`:

     ```csharp
     void UpdateTitleBarInput();
     ```

   - Give the title bar's texts the right amount of room. `TitleBar` keeps too much of it for the window's buttons on a
     scaled display, and lets a long app name run under them. Add these methods:

     ```csharp
     // Part of TitleBar's template, so it may look different one day. Then the title bar just keeps its own widths.
     private Grid? TitleBarLayout =>
         VisualTreeHelper.GetChildrenCount(AppTitleBar) > 0 ? VisualTreeHelper.GetChild(AppTitleBar, 0) as Grid : null;

     // TitleBar keeps room for the window's buttons in pixels, so at 250 % it takes two and a half times too much.
     private void UpdateRoomForWindowButtons()
     {
         if (XamlRoot is { RasterizationScale: var scale }
             && TitleBarLayout?.ColumnDefinitions is [{ Width.IsAbsolute: true } start, .., { Width.IsAbsolute: true } end])
         {
             var titleBar = _associatedWindow.AppWindow.TitleBar;
             var isLeftToRight = AppTitleBar.FlowDirection == FlowDirection.LeftToRight;

             // The insets are negative in a minimised window.
             start.Width = new(Math.Max(0, isLeftToRight ? titleBar.LeftInset : titleBar.RightInset) / scale);
             end.Width = new(Math.Max(0, isLeftToRight ? titleBar.RightInset : titleBar.LeftInset) / scale);
         }
     }

     // TitleBar gives its texts all the room they want, so a long name would end up under the window's buttons. Without
     // content next to them, the last text gets the room that's left instead, and is shortened to it.
     private void UpdateRoomForTexts()
     {
         if (AppTitleBar.Content is null
             && TitleBarLayout is { ColumnDefinitions: var columns } layout
             && layout.Children.OfType<FrameworkElement>().FirstOrDefault(child => child.Name == "PART_TitleText") is { } title
             && Grid.GetColumn(title) is var column
             && column + 2 < columns.Count)
         {
             GridLength rest = new(1, GridUnitType.Star);
             var isTitleLast = string.IsNullOrEmpty(AppTitleBar.Subtitle);

             columns[column].Width = isTitleLast ? rest : GridLength.Auto;
             columns[column + 1].Width = isTitleLast ? GridLength.Auto : rest;
             columns[column + 2].Width = GridLength.Auto;
         }
     }
     ```

     In `UpdateTitleBarInput`, call them right before `RecomputeDragRegions`:

     ```csharp
     UpdateRoomForWindowButtons();
     UpdateRoomForTexts();
     AppTitleBar.RecomputeDragRegions();
     ```

     And in the constructor, before `AppTitleBar.SizeChanged`, for the title bar's first layout:

     ```csharp
     AppTitleBar.Loaded += (_, _) => UpdateTitleBarInput();
     ```

5. In `RegisterServices` in `src/AppTemplate/App.xaml.cs`, register both, with `using AppTemplate.Core.Navigation;` and
   `using AppTemplate.Shells;`:

   ```csharp
   services.AddScoped<IShell, LeftShell>();
   ```

   ```csharp
   services.AddScoped(sp => new SectionsViewModel(
       AppSections.All,
       sp.GetRequiredService<INavigationService>(),
       sp.GetRequiredService<IStringLocalizer>()));
   ```

6. In `src/AppTemplate/Resources/Styles.xaml`, add the window widths:

   ```xml
   <!--  Window widths where the shell changes. Narrower than the first one is a phone. See docs/shells.md.  -->
   <x:Double x:Key="MediumWindowWidth">640</x:Double>
   <x:Double x:Key="WideWindowWidth">1008</x:Double>
   ```

7. Add `Back` ("Back", "Zpět") and `More` ("More", "Více") to every `Resources.resw`.
8. If you have UI tests, update their ids. Items are now called after their section, so `MainNavItem` is `MainItem`.
   `SettingsItem` stays.
9. If you have `.github/scripts/smoke_windows.ps1`, copy it from the new app again. The older one finds the app's window
   only with the navigation on the left, so it would fail once you switch to another shell.

## Verify

```bash
dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj
```

Then run the app. Make the window narrower: at about 640 the pane turns into a bar at the bottom, with the same page open.
Open Settings and go back: the first section is selected again.
