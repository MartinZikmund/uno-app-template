---
title: Keep the shell's buttons and DEV badge off the page
impact: recommended
features: []
platforms: [android, ios, tvos, desktop, wasm]
---

## Why

On every platform except Windows, two parts of the shell were drawn on top of the page:

- In a narrow window or on a phone, the back and menu buttons covered whatever the page has in its top left corner,
  usually its title.
- In Dev builds, the DEV badge covered the top right corner, where pages put their command bar.

The page now starts below the buttons while the menu is collapsed, and the badge has a row of its own.

## Who is affected

Apps that use the template's `WindowShell`. Skip step 1 if you already move `InnerFrame` down in minimal mode. If your
pages leave room for the buttons or the badge themselves, remove that extra space.

## Steps

1. In `src/AppTemplate/WindowShell.xaml`, add this attribute to the `NavigationView`:

   ```xml
   not_win:DisplayModeChanged="NavView_DisplayModeChanged"
   ```

   Then change `src/AppTemplate/WindowShell.xaml.cs`:

   ```csharp
   // Before
   private void NavView_Loaded(object sender, RoutedEventArgs e)
       => NavigateToSection(NavigationSection.Main);

   // After
   private void NavView_Loaded(object sender, RoutedEventArgs e)
   {
   #if HAS_UNO
       // A window that starts out narrow never raises DisplayModeChanged, because Minimal is the default.
       UpdateContentInset();
   #endif
       NavigateToSection(NavigationSection.Main);
   }

   #if HAS_UNO
   // The back and menu buttons float over the page in minimal mode. On Windows the title bar hosts them.
   private const double MinimalModeButtonsHeight = 48;

   private void NavView_DisplayModeChanged(NavigationView sender, NavigationViewDisplayModeChangedEventArgs args)
       => UpdateContentInset();

   private void UpdateContentInset()
       => InnerFrame.Margin = new(0, NavView.DisplayMode == NavigationViewDisplayMode.Minimal ? MinimalModeButtonsHeight : 0, 0, 0);
   #endif
   ```

2. In `src/AppTemplate/WindowShell.xaml`, move the badge into the first row:

   ```xml
   <!--  Before  -->
   <not_win:Border
       Grid.RowSpan="2"
       Margin="0,8,8,0"
       HorizontalAlignment="Right"
       VerticalAlignment="Top">
       <controls:DevChannelBadge />
   </not_win:Border>

   <!--  After  -->
   <not_win:Border Grid.Row="0" HorizontalAlignment="Right">
       <controls:DevChannelBadge Margin="0,4,8,4" />
   </not_win:Border>
   ```

## Verify

Run a Dev build on desktop and open Settings. Make the window narrower than 640: the title moves below the back and
menu buttons. The DEV badge sits above the page at every width.
