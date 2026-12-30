---
title: Fix colors, focus and endless loading in the explorer shell
impact: recommended
features: []
platforms: []
---

## Why

On every platform:

- If the source returned an empty entry (`null`), the folder loaded forever, without an error or a way to try again. On Windows,
  the app closed. With two folders of the same id, it loaded forever once somebody called `ReloadAsync`. Now an entry without an
  id counts as an error, with "Try again", and the tree shows only the first of two folders with the same id.
- If somebody clicked an item and another folder opened right then, the item opened in that other folder. Now it doesn't open.
- If folders came or went in the tree while a row there had the focus, the focus went to the open folder. Now it stays.

Everywhere but on Windows:

- After a change between light and dark, texts in the list and in the list of sections kept their color, so nobody could read
  them. The settings button of a medium window did the same. This is
  [a bug of Uno's](https://github.com/unoplatform/uno/issues/24868).
- If a page put the focus somewhere when it opened, such as in a text box, the list or the page's first button took it away.
- After folders came or went above the focused one in the tree, the arrow keys went to the wrong folder or nowhere. This is also
  a bug of Uno's, which [a pull request there](https://github.com/unoplatform/uno/pull/26867) fixes.

## Who is affected

Apps with the explorer shell, which have `src/AppTemplate/Shells/ExplorerShell.xaml.cs`. Skip this if that file already has a
variable called `isPageFocused`.

## Steps

`mzuno-app upgrade --patch` delivers all of this, except where you've changed the same lines.

1. In `src/AppTemplate.Core/Explorer/FolderNode.cs`, in `LoadEntriesAsync`:

   ```diff
   -    entries = [.. await _source.GetEntriesAsync(Parent is null ? null : Folder, _windowClosed)];
   +    List<ExplorerEntry> result = [.. await _source.GetEntriesAsync(Parent is null ? null : Folder, _windowClosed)];
   +
   +    // The shell would fail on it later, when nobody could show the error anymore.
   +    entries = result.TrueForAll(entry => entry?.Id is not null)
   +        ? result
   +        : throw new InvalidOperationException("The source returned an entry without an id.");
   ```

   ```diff
   -    List<FolderNode> folders = [.. entries.OfType<ExplorerFolder>().Select(GetNode)];
   +    List<FolderNode> folders = [.. entries.OfType<ExplorerFolder>().DistinctBy(folder => folder.Id).Select(GetNode)];
   ```

2. In `src/AppTemplate.Core/ViewModels/ExplorerViewModel.cs`, in `Open(ExplorerEntry entry)`:

   ```diff
    else if (entry is ExplorerItem item)
    {
   -    Open(new(place.Folder, item, IsPageOpen: true), item.Open);
   +    // The shell opens a row a moment after the click. By then, another folder may be open, or the item gone.
   +    if (place.Folder.Entries.Exists(other => other.Id == item.Id))
   +    {
   +        Open(new(place.Folder, item, IsPageOpen: true), item.Open);
   +    }
    }
   ```

   If your app calls this method itself, pass only items of the open folder. It ignores all others now.

3. In `src/AppTemplate/Shells/ExplorerShell.xaml.cs`, at the end of `List_ContainerContentChanging`, add:

   ```csharp
   #if HAS_UNO
           ForgetTextColor(args.ItemContainer);
   #endif
   ```

   Below that method, add:

   ```csharp
   #if HAS_UNO
       // A row, or a button from code, remembers the text color it was made with. After a change between light and dark, nobody
       // could read it: https://github.com/unoplatform/uno/issues/24868
       private void ForgetTextColor(FrameworkElement element)
       {
           element.RequestedTheme = ActualTheme;
           element.RequestedTheme = ElementTheme.Default;
       }
   #endif
   ```

   And in `CreateButton`, above `return button;`:

   ```csharp
   #if HAS_UNO
           button.Loaded += (_, _) => ForgetTextColor(button);
   #endif
   ```

4. In the same file, at the end of `FinishOpening`:

   ```diff
   -    if (_focusToMove != FocusState.Unfocused)
   +    // The page may have focused something itself. On Uno it already has, in WinUI it does so after this.
   +    var isPageFocused = PageFrame.Content is FrameworkElement page && GetFocusState(page) != FocusState.Unfocused;
   +    if (_focusToMove != FocusState.Unfocused && !isPageFocused)
   ```

5. In the same file, in `UpdateTreeNode`:

   ```diff
   -    // Folders that are only new leave the rows of the others alone, and focus with them.
   -    var isOnlyNew = children.Intersect(node.Children).SequenceEqual(node.Children);
        var focusState = GetFocusState(Tree);
   -    var focused = !isOnlyNew && GetFocusedElement() is TreeViewItem row ? Tree.NodeFromContainer(row) : null;
   +    var focused = GetFocusedElement() is TreeViewItem row ? Tree.NodeFromContainer(row) : null;
   ```

   ```diff
   -    // The row of a folder that moved is a new one, and focus went elsewhere.
   +    // The row of a folder that moved is a new one, and focus went elsewhere. When rows come or go above the open
   +    // folder, the tree moves focus to that one.
        Tree.UpdateLayout();
   +    if (Tree.ContainerFromNode(focused) is null)
   +    {
   +        // Or it's out of view, because many rows came above it.
   +        Tree.FindDescendant<TreeViewList>()?.ScrollIntoView(focused);
   +        Tree.UpdateLayout();
   +    }
   +
        (Tree.ContainerFromNode(focused) as Control ?? Tree).Focus(focusState);
   +#if HAS_UNO
   +    RepairArrowKeys();
   +#endif
   ```

   Below `UpdateTreeNode`, add:

   ```csharp
   #if HAS_UNO
       // Uno's arrow keys go on from where the row was when it got the focus, so it gets it again after rows came or went above.
       // This can go once https://github.com/unoplatform/uno/pull/26867 is in the app's Uno version.
       private void RepairArrowKeys()
       {
           if (GetFocusedElement() is TreeViewItem { FocusState: var focusState } row)
           {
               // The same state again would do nothing.
               row.Focus(focusState == FocusState.Pointer ? FocusState.Keyboard : FocusState.Pointer);
               row.Focus(focusState);
           }
       }
   #endif
   ```

   And in the constructor, below the line `List.LostFocus += List_FocusChanged;`:

   ```csharp
   #if HAS_UNO
           Tree.Expanding += (_, _) => RepairArrowKeys();
           Tree.Collapsed += (_, _) => RepairArrowKeys();
   #endif
   ```

6. Copy the tests from
   [FolderNodeTests.cs](https://github.com/MartinZikmund/uno-app-template/blob/main/tests/AppTemplate.Core.Tests/Explorer/FolderNodeTests.cs)
   and
   [ExplorerViewModelTests.cs](https://github.com/MartinZikmund/uno-app-template/blob/main/tests/AppTemplate.Core.Tests/Explorer/ExplorerViewModelTests.cs)
   in `tests/AppTemplate.Core.Tests/Explorer/`. If you keep your own, `Open_ItemFailsToOpen_TheNextPageIsNotTakenForIt` has to
   open an item that's in a folder.

## Verify

```bash
dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj
```

Run the app on desktop, open a folder, and change the theme in the settings. When you come back, you can read every row. In the
tree, click a folder that has another one above it with folders inside, close that one with its arrow, and press Down: the next
folder gets the focus.
