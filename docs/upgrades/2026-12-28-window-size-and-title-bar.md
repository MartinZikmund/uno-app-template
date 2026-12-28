---
title: Give the desktop window a default and a minimum size, and fix its title bar and closing
impact: recommended
features: []
platforms: [windows, desktop]
---

## Why

Five things about the window were missing or wrong:

- **Size.** Nothing set a size, so the window opened at whatever size the system picked and could be shrunk until only
  the caption buttons were left. It now opens at 1180x800 and stops at 390x500, both scaled to the display and limited
  to the screen's work area. The minimum follows the window to displays with another scale.
- **Starting minimised.** The Windows (WinAppSDK) app crashed if its window was minimised before the first layout, for
  example while it was still starting.
- **The window's title.** After making the window narrow and wide again, the taskbar and Alt+Tab showed only the app's
  name, without the page's. `TitleBar` writes its own title over the window's.
- **Buttons and search box in the title bar.** After the first navigation, the menu button ignored the mouse and dragged
  the window instead, because the back button had moved it. The same happened to a search box after maximising a narrow
  window, and to both after moving the window to a display with another scale. `TitleBar` works out which parts take the
  mouse too early, and in pixels.
- **Closing.** The window's service scope was never disposed, so nothing disposed the services in it.

## Who is affected

Apps with the `windows` or `desktop` platform. The minimised start concerns only `windows`. If your app already sets a
window size, keep your numbers and put them in `WindowSizing`.

Apply [Extend the title bar on desktop](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-28-shell-chrome-off-the-page.md)
first, because step 4 uses its `_hasTitleBar` field.

## Steps

`mzuno-app upgrade --patch` applies all of this, except where you've changed the same lines. By hand:

1. Add these files:

   - [`src/AppTemplate.Core/Infrastructure/WindowSizing.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Infrastructure/WindowSizing.cs)
     holds the sizes. Change them to suit your app, but keep the minimum width at 390 or less if you want the phone layout.
   - [`src/AppTemplate/Infrastructure/DesktopWindowSize.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate/Infrastructure/DesktopWindowSize.cs)
     applies them.
   - [`tests/AppTemplate.Core.Tests/Infrastructure/WindowSizingTests.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/tests/AppTemplate.Core.Tests/Infrastructure/WindowSizingTests.cs)
     tests them. It works with any sizes.

2. In `src/AppTemplate/WindowShell.xaml.cs`, apply the sizes at the start of `CustomizeWindow`:

   ```csharp
   private void CustomizeWindow()
   {
   #if WINDOWS || __DESKTOP__
       DesktopWindowSize.Attach(_associatedWindow, this);
   #endif
   ```

   Remove any other code that sets the size of the window.

3. In `WindowShell.xaml.cs`, add this to the end of `WindowShell_Loading`, and the two methods after it:

   ```csharp
   #if WINDOWS
       // WinUI's TitleBar throws when its first layout happens in a minimised window, so it waits until the window
       // opens.
       if (IsMinimized(_associatedWindow.AppWindow))
       {
           AppTitleBar.Visibility = Visibility.Collapsed;
           _associatedWindow.AppWindow.Changed += ShowTitleBarOnceOpen;
       }
   #endif
   }

   #if WINDOWS
   private void ShowTitleBarOnceOpen(AppWindow sender, AppWindowChangedEventArgs args)
   {
       if (!IsMinimized(sender))
       {
           sender.Changed -= ShowTitleBarOnceOpen;
           AppTitleBar.Visibility = Visibility.Visible;
       }
   }

   private static bool IsMinimized(AppWindow window)
       => window.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized };
   #endif
   ```

4. Add this method:

   ```csharp
   // TitleBar works out where its buttons and search box are before it lays them out again. In their new places, the
   // mouse then drags the window instead of using them. Queued, because this runs a layout pass.
   private void UpdateTitleBarInput()
   {
       if (!_hasTitleBar)
       {
           return;
       }

       DispatcherQueue.TryEnqueue(() =>
       {
           if (!_isWindowClosed)
           {
               AppTitleBar.RecomputeDragRegions();
           }
       });
   }
   ```

   Call it from the end of `ViewModel_PropertyChanged`:

   ```csharp
   // Both can move what's in the title bar.
   if (e.PropertyName is nameof(WindowShellViewModel.CanGoBack) or nameof(WindowShellViewModel.Title))
   {
       UpdateTitleBarInput();
   }
   ```

   Then when the title bar changes size, in the constructor of `WindowShell`, before `UpdateWindowTitle();`:

   ```csharp
   AppTitleBar.SizeChanged += AppTitleBar_SizeChanged;
   ```

   Its handler also restores the window's title:

   ```csharp
   private void AppTitleBar_SizeChanged(object sender, SizeChangedEventArgs e)
   {
       UpdateTitleBarInput();

       // TitleBar writes its own title over the window's at its first layout, and when a narrow window gets wide again.
       UpdateWindowTitle();
   }
   ```

   And when the window comes to a display with another scale, in `WindowShell_Loading` after the call of `SetXamlRoot`:

   ```csharp
   // TitleBar keeps the places of its buttons in pixels, so they're wrong on a display with another scale.
   XamlRoot.Changed += (_, _) => UpdateTitleBarInput();
   ```

   If your app has no `private bool _isWindowClosed;` field yet, add it. Step 5 sets it.

   `RecomputeDragRegions` needs Windows App SDK 2.1.3 or newer. If your app changes the title bar in other places, call
   `UpdateTitleBarInput` there too.

5. Dispose the scope. In the constructor of `WindowShell`, before and after:

   ```csharp
   // Before
   _associatedWindow.Closed += OnWindowClosed;

   // After
   #if WINDOWS || __DESKTOP__
       // Elsewhere the same window and shell can come back after Closed, for example with a new Android activity.
       _associatedWindow.Closed += OnWindowClosed;
   #endif
   ```

   Then `OnWindowClosed`:

   ```csharp
   private void OnWindowClosed(object sender, WindowEventArgs args)
   {
       // Another handler keeps the window open.
       if (args.Handled)
       {
           return;
       }

       _isWindowClosed = true;
       _associatedWindow.Closed -= OnWindowClosed;
       InnerFrame.Navigated -= InnerFrame_Navigated;
       ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
       ViewModel.ShowPage(null);

       // The pages unload after the shell and may still use their services. Low priority waits for all of them.
       Unloaded += (_, _) => DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, _windowScope.Dispose);
   }
   ```

   It needs `using Microsoft.UI.Dispatching;`.

   From now on, your scoped services and view models that implement `IDisposable` really are disposed. Check that they
   don't dispose something that lives longer than the window. If you set `args.Handled` in a `Closed` handler of your own,
   add it before the `WindowShell` is created.

## Verify

`dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj` passes. Then run the app on Windows:

- The window opens at your default size, 1180x800 in the template, or smaller on a small screen, and stops at your minimum.
- If you have displays with different scales: open Settings, then drag the window from the one with the higher scale to the
  other. It keeps its size in proportion and doesn't get too tall. The back and menu buttons still react to the mouse
  there, and after dragging the window back.
- Open Settings, then make the window as narrow as it gets and wide again. The taskbar still shows "Settings".
- Open Settings, then click the menu button in the title bar with the mouse. The menu opens or closes.
- If your title bar has a search box: make the window narrow, maximise it, then click the search box. It gets the focus.
