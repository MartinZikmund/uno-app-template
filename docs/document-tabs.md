# Document tabs

With `--shell tabs`, every open page has a tab, like in a browser: a few notes, files or customers side by side. Each tab
has its own page and its own way back. They all stay as they were while another one is open.

## Open something in a tab

Say your app has notes, and its first page lists them. Get `TabsViewModel` injected into the list's view model, and open
each note with it:

```csharp
using AppTemplate.Core.ViewModels;

public partial class NotesViewModel(TabsViewModel tabs) : ViewModelBase
{
    [RelayCommand]
    private void OpenNote(Guid id) =>
        tabs.Open(navigation => navigation.Navigate<NoteViewModel>(id), key: id);
}
```

`key` says what the tab shows, so that each note gets only one. If a tab with an equal key is open already, `Open` switches to
it. If that tab has moved on to another page by now, the note opens there again, and Back leads to the page it replaced. Leave
the key out to always get a new tab.

If the page can't be opened, `Open` removes the new tab, goes back to the one before it, and throws the exception. Catch it to
tell people what went wrong. When your code doesn't navigate at all, no new tab stays either.

A page can refuse to be left with `e.Cancel` in `OnNavigatingFrom`, for example because of unsaved changes. If the note's tab
shows such a page, `Open` switches to it and the page stays. The next `Open` tries again.

The tab's title is the page's `PageTitle`, and follows it. So in `NoteViewModel`, set it once you know the note's name:

```csharp
public override void OnNavigatedTo(object? parameter) => PageTitle = _notes.GetName((Guid)parameter!);
```

A page without a title shows its section's name.

`INavigationService` works as everywhere else, in the tab that's open. Use it for a page that belongs to the same tab, such as
a note's history. `NotesViewModel` and `NoteViewModel` are only examples, they aren't in the app.

### Navigate before you wait

`INavigationService` always means the tab that's open **now**. While your code waits for something, people can switch to
another tab, and the page would open there:

```csharp
// Wrong: may replace the page of another tab
var note = await _notes.CreateAsync();
_navigationService.Navigate<NoteViewModel>(note.Id);
```

Navigate first and load on the new page, or open the result in a tab of its own:

```csharp
// Right: the new page creates the note
_navigationService.Navigate<NoteViewModel>();
```

```csharp
// Right: a new tab, wherever the user is by now
var note = await _notes.CreateAsync();
_tabs.Open(navigation => navigation.Navigate<NoteViewModel>(note.Id), key: note.Id);
```

## Sections

The new tab button opens the first section in [`AppSections`](./shells.md#add-a-section), so put the page there that people
start from. The footer sections, such as Settings, have a button at the end of the row. With more than one section above
them, a menu next to the new tab button lists every section. All sections except the first one open only once.

On phones, the sections are at the end of the list of open tabs.

## Closing

Every way to close a tab ends up in `TabsViewModel.Close`. The tab to the right opens next, or the last one. The page gets
`ViewUnloaded`, as when the window closes. If a page can have unsaved changes, `Close` is the place to ask.
<!--#if (hasWindows || hasDesktop)-->
For the whole window, that's [`Window.Closed`](./window.md#closing).
<!--#endif-->

Closing the last tab closes the window on Windows and desktop. A phone or a browser doesn't let an app do that, so there a new
tab takes its place.

Pages in the background stay in memory until their tab is closed.

## Keys

| Keys | On macOS | What they do |
|---|---|---|
| Ctrl+T | ⌘T | New tab |
| Ctrl+W | ⌘W | Close the tab |
| Ctrl+1 to Ctrl+8 | ⌘1 to ⌘8 | That tab |
| Ctrl+9 | ⌘9 | The last tab |
| Ctrl+Tab, Ctrl+Shift+Tab | The same | Next and previous tab |

They're in `AddShortcuts` in `TabsShell.xaml.cs`, and work in a text box too. While a dialog or the list of open tabs is
open, they do nothing.

With ⌘, letters go by what the key types, so ⌘W is where the W is on any keyboard. Digits go by their place, so on a French or
Czech keyboard, they need no Shift.

If `KeyboardTests` fails after an update of Uno, `Keyboard.cs` can't find a property of Uno's any more. The comments there say
what each is for.
<!--#if (hasDesktop)-->

On macOS, ⇧⌘W closes the window. Uno's own menu has ⌘W for that, which would close all tabs at once, so `TabsShell.Mac.cs`
changes it.
<!--#endif-->
<!--#if (hasIos)-->

On iOS, they do nothing yet. Uno doesn't pass on the keys of a hardware keyboard there
([unoplatform/uno#24751](https://github.com/unoplatform/uno/issues/24751)).
<!--#endif-->
<!--#if (hasWasm)-->

### In a browser

On a Mac, the keys are those of macOS here too. But a browser has tabs of its own and keeps some keys for them, so not all of
them reach your app:

| Where | New tab, close the tab | A tab by its number |
|---|---|---|
| A tab in Chrome, Edge or Firefox | The browser's | Your app's |
| A tab in Safari | The browser's | The browser's |
| Installed with Chrome or Edge, in its own window | Your app's | Your app's |

Ctrl+Tab switches the browser's tabs, and does nothing in an installed app. So don't tell people on the web about shortcuts for
your tabs, unless they've installed the app.
<!--#endif-->

## What it can't do

- **Move a tab to another window.** A page and its services belong to their window, so they can't just change places.
- **Open the same tabs again** after a restart. The app would have to save what's open, and open it again with `Open`.
