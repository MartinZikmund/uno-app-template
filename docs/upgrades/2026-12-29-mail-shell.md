---
title: Another shell, with a list and a reading pane
impact: optional
features: []
platforms: []
---

## Why

Some apps have one kind of thing that people read one after the other: messages, notes, recipes. For those, there's now a shell
like Outlook, with the sections as icons, the list of the open section, and the open item next to it. On phones, it shows either
the list or the item.

The app only says what's in the list, in `IListSource`. The shell loads it when somebody opens the section, and shows when it is
loading, empty or couldn't be loaded. People can make the list wider or narrower.

If your content is in levels, such as folders, `explorer` fits better.

## Who is affected

Only apps that want this shell. An app that keeps its shell, or has one of its own, doesn't have to do anything.

If your app doesn't have `src/AppTemplate/Shells/` yet, start with
[Move the navigation into a shell](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-28-app-shells.md).

## Steps

1. Create a new app with the same name, somewhere outside your repository, to copy files from:

   ```bash
   dotnet new install MZikmund.UnoApp.Templates
   dotnet new mzuno-app -n AppTemplate --shell mail -o ../fresh-app
   ```

   Copy these into your app, then delete it:

   - `MailShell.xaml`, `MailShell.xaml.cs` and `IEmptyDetails.cs` from `src/AppTemplate/Shells/`. Also `SectionButton` and
     `NavigationViewSections.cs`, if your app doesn't have them
   - `BottomBar.xaml` and `BottomBar.xaml.cs` from there, even if your app has them, because `BottomBar.Initialize` has a new
     parameter that `MailShell` needs. If you changed yours, only add the `choose` parameter
   - `src/AppTemplate/Views/SampleNotesView` and `SampleNoteView`, each `.xaml` and `.xaml.cs`
   - `src/AppTemplate.Core/Lists/`, the whole folder
   - `ListsViewModel.cs`, `SampleNotesViewModel.cs` and `SampleNoteViewModel.cs` from `src/AppTemplate.Core/ViewModels/`
   - `src/AppTemplate.Core/Infrastructure/Keyboard.cs`
   - `tests/AppTemplate.Core.Tests/Lists/`, the whole folder, and `Infrastructure/KeyboardTests.cs`
   - `docs/lists.md` and `docs/shells.md`

   If your app was created with other options, such as no rating prompt, create the new one with the same.

2. Add the package with the control that changes the width of the list. In `src/Directory.Packages.props`, next to the lines for
   `SettingsControls`, with the same version as those:

   ```xml
   <PackageVersion Include="CommunityToolkit.WinUI.Controls.Sizers" Version="9.0.261223-preview1" />
   ```

   ```xml
   <PackageVersion Include="CommunityToolkit.Uno.Controls.Sizers" Version="9.0.261223-preview1" />
   ```

   And in `src/AppTemplate/AppTemplate.csproj`, again next to `SettingsControls`, the first one for Windows and the second one
   for the other platforms:

   ```xml
   <PackageReference Include="CommunityToolkit.WinUI.Controls.Sizers" />
   ```

   ```xml
   <PackageReference Include="CommunityToolkit.Uno.Controls.Sizers" />
   ```

3. Remember the width. In `IAppPreferences.cs`:

   ```csharp
   /// <summary>How wide somebody made the list next to the pages. 0 as long as nobody has.</summary>
   double ListWidth { get; set; }
   ```

   In `AppPreferences.cs`:

   ```csharp
   private const string ListWidthKey = "ListWidth";
   public double ListWidth
   {
       get => _preferences.Get(ListWidthKey, 0.0);
       set => _preferences.Set(ListWidthKey, value);
   }
   ```

   If your tests have a `FakeAppPreferences`, it needs the property too:

   ```csharp
   public double ListWidth { get; set; }
   ```

4. Add the section. In `NavigationSection.cs`:

   ```csharp
   Notes,
   ```

   And as the first line in `AppSections.All`, or further down if your app shouldn't start there:

   ```csharp
   new(NavigationSection.Notes, "SampleNotes", "\uE70B", navigation => navigation.Navigate<SampleNotesViewModel>()),
   ```

5. In `RegisterServices` in `src/AppTemplate/App.xaml.cs`, replace the line with your shell. This needs
   `using AppTemplate.Core.Lists;`:

   ```csharp
   services.AddScoped<IShell, MailShell>();
   services.AddScoped<ListsViewModel>();
   services.AddScoped<IListSource, SampleNotes>();
   ```

   Register the two pages with the other ones:

   ```csharp
   service.RegisterView(typeof(Views.SampleNotesView), typeof(SampleNotesViewModel));
   service.RegisterView(typeof(Views.SampleNoteView), typeof(SampleNoteViewModel));
   ```

   ```csharp
   services.AddTransient<SampleNotesViewModel>();
   services.AddTransient<SampleNoteViewModel>();
   ```

6. Copy these texts from the new app to every `Resources.resw`: `ListLoading`, `ListEmpty`, `ListFailed`, `ListWidth`,
   `TryAgain`, `NothingOpen`, and those that start with `Sample`. If your app already has one of the names for something else,
   rename it in the new files.
7. Delete your old shell's two files, and `PageHost` if nothing else uses it. In `.template-state.json`, set
   `"shell": "mail"`.
8. Show your own list instead of the made-up notes, as described in `docs/lists.md`.

## Verify

Run the tests, then start the app at 1180, 800 and 390 wide. Open a few items, drag the edge of the list, and press Back until
you're where you started. On the narrow window, an item covers the list and the bottom bar, and Back shows them again. Settings
has to be reachable at each width.
