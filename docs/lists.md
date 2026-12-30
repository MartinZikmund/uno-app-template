# A list and a reading pane

With `--shell mail`, a section can have a list, with the open item next to it, as in Outlook. Phones show either the list or
the item. It fits one kind of thing that people read one after the other: messages, notes, recipes.

A new app starts with a few made-up notes from `src/AppTemplate.Core/Lists/SampleNotes.cs`. The shell needs two things from
you in their place: what's in the list, and a page for an item.

## Show your own list

1. Implement `IListSource` for the section. It returns what's in the list, in the order to show it:

   ```csharp
   using AppTemplate.Core.Navigation;
   using AppTemplate.Core.ViewModels;

   namespace AppTemplate.Core.Lists;

   public sealed class RecipeList(IRecipesApi api) : IListSource
   {
       public NavigationSection Section => NavigationSection.Recipes;

       public async Task<List<ListEntry>> GetEntriesAsync(CancellationToken cancellationToken)
       {
           var recipes = await api.GetRecipesAsync(cancellationToken);
           return
           [
               .. recipes.Select(recipe => new ListEntry(
                   recipe.Id, recipe.Name, recipe.Summary, navigation => navigation.Navigate<RecipeViewModel>(recipe.Id))),
           ];
       }
   }
   ```

2. Register it in `App.xaml.cs`, in place of `SampleNotes`:

   ```csharp
   services.AddScoped<IListSource, RecipeList>();
   ```

3. Rename the section, in `NavigationSection` and `AppSections`, and the two sample pages, which are `SampleNotesView` for
   the section and `SampleNoteView` for an item. Each has a view model of the same name, and they're ordinary pages, as in
   [views.md](./views.md#adding-a-view).
4. Delete `SampleNotes.cs`, `SampleNotesTests.cs`, and the texts that start with `Sample` from every `Resources.resw`.

`IRecipesApi`, `RecipeViewModel` and `NavigationSection.Recipes` are only examples, they aren't in the app.

The shell calls your source when somebody opens the section for the first time, and remembers the result. You don't have to
handle errors: if the source throws or an entry has no `id`, the shell says that the list couldn't be loaded and offers to try
again. The log says why.

| What the source passes | What it's for |
|---|---|
| `id` | Tells the entries of a list apart, also after loading again. If two have the same, only the first one shows. UI tests find the row by it. |
| `title` | The first line, in the user's language |
| `text` | The second line, such as the first words of a message. Leave it empty for a row with only a title. |
| `open` | Opens the item's page |

For several sections with a list, register a source for each one. Sections without a source, such as Settings, use the whole
width.

## The pages

**The section's own page** is next to the list as long as no item is open. The sample says "Select an item to see it here",
but it can show anything, such as a summary. Its view has to implement `IEmptyDetails`, which has no members:

```csharp
[NavigationInfo(NavigationSection.Recipes, NavigationTransition.Suppress)]
public sealed partial class RecipesView : RecipesViewBase, IEmptyDetails
```

That's how the shell knows that a phone has to show the list then. Without it, a phone shows this page, and nobody gets to the
list. Phones never show this page, so don't put anything there that people need.

**The page of an item** needs `[NavigationInfo]` with the same section, or the list next to it goes away. This also goes for
pages that open from there, such as an editor.

If a page focuses something itself when it loads, the focus stays there. Do that only in an editor or the like: arrow keys in the
list open one item after the other, and that ends at the first page that takes the focus.

## Show more in a row

Derive from `ListEntry`:

```csharp
public sealed class Message(string id, string sender, string subject, string time, Action<INavigationService> open)
    : ListEntry(id, sender, subject, open)
{
    public string Time => time;
}
```

Then change the `DataTemplate` in `MailShell.xaml`. `Entry` is the entry from your source:

```xml
<TextBlock Text="{x:Bind ((lists:Message)Entry).Time, Mode=OneWay}" />
```

Keep `Mode=OneWay`, because a row stays the same one after a reload and only gets another `Entry`. Give texts no color of their
own, or they may be hard to read in the open row in high contrast. A screen reader says the title and the text, which
`ListRow.ToString` puts together.

## After a change

When your app adds, changes or removes something, load the list again:

```csharp
await lists.ReloadAsync();
```

`lists` is the `ListsViewModel`, which a page's view model gets in its constructor. Without a section, it's the list that shows
now. Pass one for another list: `lists.ReloadAsync(NavigationSection.Recipes)`.

The list stays scrolled to the same place, unless more than 50 rows change at once. The open item stays open, even if it's no
longer in the list. That's on purpose: a list of unread messages leaves out the one that somebody is reading. If your app
deleted the open item, close it yourself:

```csharp
if (navigation.GoBack())
{
    await lists.ReloadAsync();
}
```

Call `ReloadAsync` as often as you like. While a list is loading, all further calls lead to one more load, half a second after
the first one, so the list ends up with the newest result.

## Back, and the width of the list

| | From 640 | Phone, below 640 |
|---|---|---|
| Shows | The list, and the open item next to it | The list with the bottom bar, or the open item |
| Back | Closes the item, then goes to the section from before | The same |
| Arrow keys in the list | Open the next item | Only move, and Enter opens |

If people open one item after the other, Back closes the last one and doesn't go through all of them. No item is open when the
app starts. The open item and its page survive a resize.

On a phone, an item that has nothing to go back to, for example because the app started with it, keeps the bottom bar. The button
of its section then closes the item and shows the list.

While a dialog is open, shortcuts do nothing. Otherwise, Alt+Left is Back, except here:

- On macOS, it's ⌘+[, because ⌥ with an arrow moves the caret in a text box there. It goes by the key's place on a US keyboard,
  which is the key right of P.
- If `KeyboardTests` fails after an update of Uno, `Keyboard.GetModifiers` can't find a property of Uno's any more. Enter its new
  name there.
<!--#if (hasWasm)-->
- In a browser on a Mac, it's the same as on macOS.
<!--#endif-->
<!--#if (hasIos)-->
- On iOS, shortcuts do nothing: Uno doesn't pass on the keys of a hardware keyboard there yet
  ([unoplatform/uno#24751](https://github.com/unoplatform/uno/issues/24751)).
<!--#endif-->

The list is 320 wide, or 280 in a medium window, until somebody drags its edge or moves it with the arrow keys. From then on it
keeps that width in every window and after a restart, in `IAppPreferences.ListWidth`. A narrower window makes it smaller for as
long as the page needs the room, which is `MinPageWidth` in `MailShell.xaml.cs`.

## What it can't do

- **Notice a change on its own.** It only looks at your data again after `ReloadAsync`.
- **Know which item is open** if its page wasn't opened from the list, for example from a notification. The page opens next to
  the list, but no row is selected.
- **Leave out a deleted item in the way back.** If somebody went from an item to another section and it's deleted there, Back
  still leads to its page.
- **Select several items, search, sort or group.** The list only opens things.
- **Load a list in parts.** Thousands of entries are fine for the list, but the source has to return all of them at once.
