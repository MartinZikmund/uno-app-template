---
title: Keep every section reachable after Back and after a page refused to be left
impact: recommended
features: []
platforms: []
---

## Why

`NavigationService` remembered the open section by itself, and set it before the frame had navigated. That went wrong twice:

- After Back to a page without `[NavigationInfo]`, the section that was just left stayed selected. Choosing it again did
  nothing.
- When a page refused to be left, with `e.Cancel` in `OnNavigatingFrom`, the other section counted as open. It couldn't be
  opened anymore, even once the page let go. `GoBack` also returned `true` although the page stayed.

`CurrentSection` now comes from the pages in the frame. A page without `[NavigationInfo]` belongs to the section it was opened
from.

## Who is affected

Every app that uses the template's `NavigationService`. You only notice it with a page that has no `[NavigationInfo]`, or one
that sets `e.Cancel`.

## Steps

`mzuno-app upgrade --patch` delivers all of this, except where you've changed the same lines.

1. Copy
   [PageSections.cs](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Navigation/PageSections.cs)
   to `src/AppTemplate.Core/Navigation/`, and
   [PageSectionsTests.cs](https://github.com/MartinZikmund/uno-app-template/blob/main/tests/AppTemplate.Core.Tests/Navigation/PageSectionsTests.cs)
   to `tests/AppTemplate.Core.Tests/Navigation/`.

2. In `src/AppTemplate/Services/Navigation/NavigationService.cs`:

   - Replace `using System.Reflection;` with `using System.Runtime.CompilerServices;`, and `CurrentSection` with:

     ```csharp
     // The section that was open when a frame's way back was cleared. A page without a section still belongs to it.
     private readonly ConditionalWeakTable<Frame, object> _clearedSections = new();

     public NavigationSection? CurrentSection
     {
         get
         {
             if (!_initialized)
             {
                 return null;
             }

             // Not remembered from the last navigation: the page may have refused to be left.
             var pages = Frame.BackStack.Select(entry => entry.SourcePageType).Append(Frame.CurrentSourcePageType).OfType<Type>();
             _clearedSections.TryGetValue(Frame, out var cleared);
             return PageSections.Find(pages) ?? (NavigationSection?)cleared;
         }
     }
     ```

   - Remove every line that sets `CurrentSection`, in `Initialize`, `Navigate` and `GoBack`, with the `if` around it. Remove
     `GetNavigationInfo`, and `GetOpenSection` if you have it. Where `GetNavigationInfo` was used for the transition, call
     `PageSections.GetInfo` instead.
   - At the start of `ClearBackStack`, add:

     ```csharp
     if (CurrentSection is { } section)
     {
         _clearedSections.AddOrUpdate(Frame, section);
     }
     ```

   - In `GoBack`, tell whether the page was left:

     ```diff
     +    // The page can open another tab, which has a frame of its own.
     +    var frame = Frame;
     +    var depth = frame.BackStackDepth;
     -    var backEntry = Frame.BackStack.LastOrDefault();
     +    var backEntry = frame.BackStack.LastOrDefault();
     ```

     ```diff
     -    Frame.GoBack(GetTransitionInfo(transition, isForward: false));
     +    frame.GoBack(GetTransitionInfo(transition, isForward: false));
     ```

     ```diff
     -    return true;
     +    return frame.BackStackDepth < depth;
     ```

   - `OnBackRequested` can't use that result anymore, or Android would close the app when a page refuses to be left:

     ```diff
     -    if (GoBack())
     +    if (CanGoBack)
          {
     +        // Also when the page refuses to be left. Android would close the app.
              e.Handled = true;
     +        GoBack();
          }
     ```

3. In `src/AppTemplate.Core/ViewModels/SectionsViewModel.cs`, add this in `Choose`, after `UpdateSelection();`:

   ```csharp
   if (Selected != item)
   {
       // The page refused to be left, but the control that was used may show the other section already.
       OnPropertyChanged(nameof(Selected));
   }
   ```

   With the `left` or `top` shell, also change this in `src/AppTemplate/Shells/NavigationViewSections.cs`:

   ```diff
   -    sections.PropertyChanged += (_, _) => UpdateSelection();
   +    // Queued, because the page may have refused to be left while NavigationView is still selecting the other section. On
   +    // Uno, setting it back right then loses the mark beside the item.
   +    sections.PropertyChanged += (_, _) => view.DispatcherQueue.TryEnqueue(UpdateSelection);
   ```

   An app without `SectionsViewModel.cs` has its navigation in `WindowShell`. If that's a control that selects what people
   click, such as `NavigationView`, set its selection back after a navigation that didn't happen. Or
   [move the navigation into a shell](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-28-app-shells.md)
   first.

   The tests are in `SectionsViewModelTests.cs` and `FakeNavigationService.cs` in
   [AppTemplate.Core.Tests](https://github.com/MartinZikmund/uno-app-template/tree/main/tests/AppTemplate.Core.Tests).

4. If you wrote a shell of your own, let it show `SectionsViewModel.Selected` on every `PropertyChanged`, also when it's the
   same section as before. With `NavigationView`, queue that as in step 3.

5. Look for code that uses what `GoBack` returns. `false` now also means that the page refused to be left, so don't close the
   window or navigate elsewhere then. Check `CanGoBack` first if you need to know whether there was a page to go back to.

   With the `explorer` shell, that's `Open` in `src/AppTemplate.Core/ViewModels/ExplorerViewModel.cs`. Without this change,
   it asks a page that refuses a second time, and opens the folder or item anyway if the page then lets go:

   ```diff
   -        while (!IsOpen() && Contains(Place) && _pages is [.., { Place: var previous }, _] && Contains(previous))
   +        while (_navigationService.CanGoBack && !IsOpen() && Contains(Place) && _pages is [.., { Place: var previous }, _] && Contains(previous))
            {
   -            var count = _pages.Count;
                if (!_navigationService.GoBack())
                {
   -                break;
   -            }
   -
   -            if (_pages.Count == count)
   -            {
                    // The page stays, for example because of unsaved changes.
                    return;
                }
            }
   ```

   `GoBack` in `tests/AppTemplate.Core.Tests/Explorer/FakeExplorer.cs` has to return `false` too when the page stays.

## Verify

```bash
dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj
```

Then, in the app, open a page without `[NavigationInfo]` from Home, open Settings and go back. Home is selected, and Settings
opens again.
