---
title: Keep a text box at the bottom of a page above the Android keyboard
impact: recommended
features: []
platforms: [android, ios]
---

## Why

On Android, tap a text box near the bottom of a page, such as the one in a chat. The on-screen keyboard opens and the page
moves up, but not far enough, so the text box is behind the keyboard. With three navigation buttons only its upper edge
shows, with gesture navigation its lower edge is cut off.

It's a bug in Uno's `VisibleBoundsPadding`, which the window's root uses to stay clear of the navigation bar: it drops
the bottom padding as soon as the page has moved ([unoplatform/uno#28107](https://github.com/unoplatform/uno/issues/28107)).
The shell now makes up for the missing part.

iOS shares that code in Uno. It hasn't been tried there, but the workaround does nothing where the padding is right.

## Who is affected

Apps for Android or iOS whose `WindowShell.xaml` has `VisibleBoundsPadding.PaddingMask="All"` on its outer grid. Skip this
if your Uno version has the fix for the issue above.

## Steps

1. In `src/AppTemplate/WindowShell.xaml`, give the outer grid a name, unless it has one already:

   ```xml
   <!--  Before  -->
   <Grid toolkit:VisibleBoundsPadding.PaddingMask="All">

   <!--  After  -->
   <Grid x:Name="Root" toolkit:VisibleBoundsPadding.PaddingMask="All">
   ```

2. In `src/AppTemplate/WindowShell.xaml.cs`, add `using Uno.UI.Behaviors;` and this in the constructor, after
   `InitializeComponent()`:

   ```csharp
   if (OperatingSystem.IsAndroid() || OperatingSystem.IsIOS())
   {
       Root.LayoutUpdated += (_, _) => RestoreBottomPadding();
   }
   ```

3. In the same file, add the method:

   ```csharp
   // The on-screen keyboard moves the window up. VisibleBoundsPadding then leaves out the bottom, and a text box down there
   // slides behind the keyboard, so this puts back what's missing. Remove it once Uno has fixed
   // https://github.com/unoplatform/uno/issues/28107.
   private void RestoreBottomPadding()
   {
       var isPadded = VisibleBoundsPadding.GetPaddingMask(Root).HasFlag(VisibleBoundsPadding.PaddingMask.Bottom);
       var missing = isPadded ? VisibleBoundsPadding.WindowPadding.Bottom - Root.Padding.Bottom : 0;
       ShellHost.Margin = new(0, 0, 0, Math.Max(0, missing));
   }
   ```

   `ShellHost` is the `Border` that holds the navigation and the pages. If your app doesn't have it yet, use the
   `NavigationView` in the grid's second row instead, `NavView`.

## Verify

Put a `TextBox` at the bottom of a page and run the app on an Android device or emulator. Tap it: it stays about 20 pixels
above the keyboard, with three navigation buttons as well as with gesture navigation. Close the keyboard, and the page
looks as before.
