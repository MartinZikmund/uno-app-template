# Menu commands

With `--shell menu`, everything people can do in the app is listed once, in `src/AppTemplate.Core/Commands/AppCommands.cs`.
The menus, the row of commands and the shortcuts all come from there. On phones, so do the menu button and the bottom bar.

A new app starts with the few commands every app has: its sections, Back, Settings and Exit.
<!--#if (useDialogs)-->
There's also About, which shows the version.
<!--#endif-->

## Add a command

Say people can refresh something from everywhere in the app. All of this goes into `AppCommands`, except the text:

1. Write what it does:

   ```csharp
   [RelayCommand]
   private Task RefreshAsync() => _news.RefreshAsync();
   ```

2. Describe it in the constructor:

   ```csharp
   AppCommand refresh = new("Refresh", localizer["Refresh"], RefreshCommand, "\uE72C", new(VirtualKey.F5));
   ```

   That's a name for UI tests, the title, the command, its icon from
   [Segoe Fluent Icons](https://learn.microsoft.com/windows/apps/design/style/segoe-fluent-icons-font) and its shortcut. The
   last two are optional, but in a bar it needs an icon.

3. Put it into a menu. Each list is a group, with a line between them:

   ```csharp
   new("File", localizer["FileMenu"], [refresh], footerSections, exit),
   ```

4. If people need it often, add it to `Bar` too. The order there is also the order in which commands move under "More", from
   the end. The bottom bar on phones has room for the first four, next to Settings.
5. Add the title to every `Resources.resw`.

`_news` and `RefreshAsync` are only examples, they aren't in the app.

UI tests find a command by its name: `RefreshMenuItem` in the menus, and `RefreshItem` in the row and the bottom bar.

## Commands of a page

Most commands only make sense on one page, such as Save in an editor. The page's view model has the command as usual:

```csharp
public partial class NoteViewModel : ViewModelBase
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool HasChanges { get; set; }

    [RelayCommand(CanExecute = nameof(HasChanges))]
    private Task SaveAsync() => _notes.SaveAsync(_note);
}
```

In `AppCommands`, describe it with `ForPage`, and use it in the menus and in `Bar` like any other:

```csharp
var save = AppCommand.ForPage<NoteViewModel>(
    "Save", localizer["Save"], page => page.SaveCommand, "\uE74E", Shortcut.Ctrl(VirtualKey.S));
```

It shows only while that page is open. A group or a menu with nothing left in it disappears too, so there's no gap. While
`CanExecute` is false, the command stays where it is, but gray.

If several pages can save, give their view models an interface with a `SaveCommand`, and use that in place of
`NoteViewModel`. There's then one Save, and it always belongs to the open page. `NoteViewModel` is only an example, too.

## Shortcuts

- `Shortcut.Ctrl(VirtualKey.S)` is Ctrl+S, and ⌘S on macOS. For other keys, write `new(VirtualKey.F5)`.
- Letters, digits, F1 to F24, the number pad, the arrows and keys such as Delete, Enter or Page Up work, and so does the
  comma, `Shortcut.Comma`. The period, + and - work too, but give them a name in `Shortcut.ToString`, or the menus show a
  number.
- `[`, `]`, `\` and `'` don't work: a `KeyboardAccelerator` ignores them without a word, on Windows too. `AppCommandsTests`
  fails for them. ⌘+[ works because the shell listens for shortcuts with ⌘ itself.
- Back is Alt+Left, and ⌘+[ on macOS, because ⌥+Left goes back one word in a text box there.
- On macOS, a shortcut goes by the key's place on a US keyboard, not by what the key types. ⌘+[ is the key right of P,
  which types ú on a Czech keyboard and ü on a German one. So Back works with that key, but the menu doesn't show it
  ([unoplatform/uno#28125](https://github.com/unoplatform/uno/issues/28125)).
- Letters go by their place too, but the menus do show them. On Czech and German keyboards, Y and Z are swapped. On French
  ones, A, Q, W, Z, M and the comma are elsewhere, so ⌘+comma for Settings is on another key there.
- They work in the whole window and at every width, also while someone types in a text box. While a dialog is open, they do
  nothing.
- A text box keeps its own: Ctrl+Z, Y, A, X, C and V, or the same with ⌘, and Insert with Ctrl or Shift. There, your Cut runs
  from the menu, but not with Ctrl+X. Alt+Left moves the cursor, and on Windows, Ctrl+comma starts a letter such as ç.
- If `KeyboardTests` fails after an update of Uno, `Keyboard.GetModifiers` can't find a property of Uno's any more. Enter its new
  name there, or once [unoplatform/uno#28126](https://github.com/unoplatform/uno/issues/28126) is fixed, ask
  `InputKeyboardSource` which modifiers are down.
- Two pages can have the same shortcut for different things. Two commands that are there at the same time can't, and
  `AppCommandsTests` checks that.
<!--#if (hasWasm)-->
- A browser keeps some for itself, such as Ctrl+N, Ctrl+T and Ctrl+W, or the same with ⌘.
- In a browser on a Mac or an iPad, they are the same as on macOS. The menus write "Cmd+S" in place of ⌘S, and "Alt+Left" on
  Windows, because Uno would download a font of 16 MB for ⌘ or an arrow.
- In every browser, letters go by their place on a US keyboard, as on macOS.
<!--#endif-->
<!--#if (hasIos)-->
- On iOS, shortcuts do nothing, and the menus don't show them: Uno doesn't pass on the keys of a hardware keyboard there yet
  ([unoplatform/uno#24751](https://github.com/unoplatform/uno/issues/24751)).
<!--#endif-->
<!--#if (hasWindows)-->
- On Windows, Alt shows a letter on each menu and each command in it. The shell picks the first letter of the title that's
  still free. Other platforms don't have this yet.
<!--#endif-->

## What it can't do

- **Use the menu bar of macOS.** The menus are in the window there too.
- **Show a shortcut in the words of the user's language.** It's "Ctrl" everywhere, also where keyboards say "Strg".
