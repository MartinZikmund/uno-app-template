# Folders, a list and details

With `--shell explorer`, the app shows its content in levels, as File Explorer does: a tree of folders, what's in the open
folder as a list, and the page of an item next to it. Phones show one of them at a time.

A new app starts with a few made-up folders from `src/AppTemplate.Core/Explorer/SampleFolders.cs`. The shell needs only one
thing from you in their place: what's in a folder.

## Show your own folders

1. Implement `IExplorerSource`. It gets a folder and returns what's in it, in the order to show it. At the top level, the
   folder is `null`:

   ```csharp
   using AppTemplate.Core.ViewModels;

   namespace AppTemplate.Core.Explorer;

   public sealed class NoteFolders(INotesApi api) : IExplorerSource
   {
       public async Task<List<ExplorerEntry>> GetEntriesAsync(ExplorerFolder? folder, CancellationToken cancellationToken)
       {
           var content = await api.GetFolderAsync(folder?.Id, cancellationToken);
           return
           [
               .. content.Folders.Select(inner => new ExplorerFolder(inner.Id, inner.Name)),
               .. content.Notes.Select(note => new ExplorerItem(
                   note.Id, note.Title, "\uE8A5", navigation => navigation.Navigate<NoteViewModel>(note.Id))),
           ];
       }
   }
   ```

2. Register it in `App.xaml.cs`, in place of `SampleFolders`:

   ```csharp
   services.AddScoped<IExplorerSource, NoteFolders>();
   ```

3. Delete `SampleFolders.cs`, `SampleFoldersTests.cs`, `SampleItemViewModel.cs`, `SampleItemView` and its two lines in
   `App.xaml.cs`, and the texts that start with `Sample` from every `Resources.resw`.
4. Give the top level a name of your own. It's the title of the `Folders` section in `AppSections`, which said
   `SampleFolders` until now.

`INotesApi` and `NoteViewModel` are only examples, they aren't in the app.

The shell calls your source when somebody opens a folder or expands it in the tree for the first time, and remembers the
result. You don't have to handle errors: if the source throws, or an entry has no id, the shell says that the folder couldn't
be loaded and offers to try again.

| What the source passes | What it's for |
|---|---|
| `id` | Tells entries apart, also after loading again. No two entries of the app may have the same. UI tests find the row by it. |
| `title` | The name, in the user's language |
| `glyph` | An icon from [Segoe Fluent Icons](https://learn.microsoft.com/windows/apps/design/style/segoe-fluent-icons-font). Folders have one already. |
| `hasFolders` | Pass `false` if you know that a folder has no others inside. It then has no arrow in the tree. Otherwise the arrow goes away once somebody has tried it. |
| `open` | Opens the item's page |

## Choose the page of an item

An item opens an ordinary page, with a view model, a view and a registration as in [views.md](./views.md#adding-a-view). The
item itself says which one, so different kinds of items can have different pages:

```csharp
new ExplorerItem(photo.Id, photo.Name, "\uE91B", navigation => navigation.Navigate<PhotoViewModel>(photo.Id))
```

Put `[NavigationInfo(NavigationSection.Folders)]` on the view. That's how the shell knows that the page belongs to the
folders, and keeps the tree and the list next to it. This also goes for pages that open from there, such as an editor.

As long as no item is open, `FolderView` is in that place. Change it if you have something to say about a folder.

## After a change

When your app adds, renames or deletes something, tell the shell to load that folder again:

```csharp
await explorer.ReloadAsync(folderId);
```

`explorer` is the `ExplorerViewModel`, which a page's view model gets in its constructor. Without an id, it loads the open
folder again. The open item, its page and the tree stay as they are.

If the open folder itself is gone, the one it was in opens. A page that doesn't let go, for example because of unsaved
changes, is asked only once. It then stays open until somebody goes somewhere else. Back leaves out the folders that are
gone, and the pages that opened from them.

Call it as often as you like, for example for each note of an import. While a folder is loading, all further calls lead to
one more load, half a second after the first one. The list shows each result. Only the last one decides which folders are
gone, so a folder that's missing just for a moment stays open. While changes keep coming, a deleted folder stays in the tree
and in the way back, and open if it was.

## Back and up

Back returns to what was open before, as in File Explorer. After a jump through the path or the tree, that's the folder the
jump started in, not the one above. Up is the path.

While a dialog is open, shortcuts do nothing. Otherwise, Alt+Left is Back and Alt+Up goes up, except here:

- On macOS, Back is ⌘+[ and nothing goes up, because ⌥ with an arrow moves the caret in a text box there.
- On macOS, a shortcut goes by the key's place on a US keyboard, not by what the key types. ⌘+[ is the key right of P,
  which types ú on a Czech keyboard and ü on a German one.
- If `KeyboardTests` fails after an update of Uno, `Keyboard.GetModifiers` can't find a property of Uno's any more. Enter its new
  name there.
<!--#if (hasWasm)-->
- In a browser on a Mac, it's the same as on macOS. The browser's own Back button works too, see
  [browser-back.md](./browser-back.md).
<!--#endif-->
<!--#if (hasIos)-->
- On iOS, shortcuts do nothing: Uno doesn't pass on the keys of a hardware keyboard there yet
  ([unoplatform/uno#24751](https://github.com/unoplatform/uno/issues/24751)).
<!--#endif-->

If people look at one item after the other in the same folder, Back closes the open one and doesn't go through all of them.

## What it can't do

- **Notice a change on its own.** It only looks at your data again after `ReloadAsync`, also for folders that are gone.
- **Always leave out a deleted folder after an error.** If `ReloadAsync` couldn't load a folder, and it loads later because
  somebody opens it again, Back can still lead to a deleted folder in it once. A click on something in there opens the
  folder above.
- **Take a `ReloadAsync` from the source itself.** If `GetEntriesAsync` reports a change each time, the folder loads again and
  again, with half a second in between, and deleted folders stay in the tree.
- **Stay scrolled down after `ReloadAsync` on Windows.** WinUI's list goes back to the top, or to the row that has focus.
- **Select several items, drag them, or rename them in the list.** The list only opens things.
- **Start in a folder**, such as from a link or a notification. It knows only the folders it has loaded, so it starts at the
  top.
- **Load a folder in parts.** Thousands of entries are fine for the list, but the source has to return all of them at once.
