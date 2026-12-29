---
title: Another shell, with a tab for each open page
impact: optional
features: []
platforms: []
---

## Why

An app can now keep several documents, records or pages open at once, each in a tab with its own way back. On Windows and
desktop, the tabs are in the title bar. Phones show one tab at a time, and a list of the others.

For that, a shell can now have more than one frame, show the page's name in the title bar itself, and give the title bar its
own color. Nothing changes in an app that keeps its shell.

## Who is affected

Only apps that want the tabs. Skip this if your app has another shell and should keep it, or if it doesn't have
`src/AppTemplate/Shells/` yet. That comes with
[Move the navigation into a shell](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-28-app-shells.md).

## Steps

1. Create a new app with the same name, somewhere outside your repository, to copy files from:

   ```bash
   dotnet new install MZikmund.UnoApp.Templates
   dotnet new mzuno-app -n AppTemplate --shell tabs -o ../fresh-app
   ```

   Create it with the same options as your app, because they change these files. For example, an app without the rating prompt
   needs `--rating false`, otherwise it doesn't compile afterwards. Your options are under `options` in `.template-state.json`.

   Copy these into your app, then delete it:

   - `src/AppTemplate/Shells/TabsShell.xaml`, `TabsShell.xaml.cs`, `TabsShell.Mac.cs` if your app runs on desktop, and
     `IShell.cs`
   - `src/AppTemplate.Core/Infrastructure/Keyboard.cs` and
     `tests/AppTemplate.Core.Tests/Infrastructure/KeyboardTests.cs`
   - `src/AppTemplate.Core/ViewModels/DocumentTab.cs`, `TabsViewModel.cs` and `WindowShellViewModel.cs`. If you've changed the
     last one, add only `CurrentPage`, which replaces the `_currentPage` field, and with the rating prompt `SkipNextRating`,
     `_pagesShown` and the check at the start of `ShowPage`.
   - `src/AppTemplate.Core/ViewModels/SectionsViewModel.cs`. If you've changed it, add only `First`, and let `OpenFirst` check
     `!_navigationService.HasPage` instead of `CurrentSection`. Without that, the first section covers an open document when
     the shell is loaded again.
   - `tests/AppTemplate.Core.Tests/ViewModels/TabsViewModelTests.cs`, `SectionsViewModelTests.cs` and
     `tests/AppTemplate.Core.Tests/Fakes/FakeNavigationService.cs`
   - `docs/document-tabs.md` and `docs/shells.md`

2. In `src/AppTemplate.Core/Services/INavigationService.cs`, add this, unless it's there already:

   ```csharp
   /// <summary>Whether the open frame shows a page. That page may have no section.</summary>
   bool HasPage { get; }
   ```

   In `src/AppTemplate/Services/Navigation/NavigationService.cs`, add it too, and let `Initialize` be called again for another
   frame. Add the field and the method, and replace the line `Frame.Navigated += OnFrameNavigated;`:

   ```csharp
   #if HAS_UNO
       private Frame? _openFrame;
   #endif

   public bool HasPage => Frame.Content is not null;
   ```

   ```csharp
   public void Initialize()
   {
       _initialized = true;
       CurrentSection = GetOpenSection();
   #if HAS_UNO
       if (_openFrame is not null)
       {
           _openFrame.Navigated -= OnFrameNavigated;
       }

       _openFrame = Frame;
       _openFrame.Navigated += OnFrameNavigated;
       UpdateBackRequestedSubscription();
   #endif
   }

   // A page without a section belongs to the one that was open before it.
   private NavigationSection? GetOpenSection() =>
       Frame.BackStack.Select(entry => entry.SourcePageType).Append(Frame.CurrentSourcePageType).OfType<Type>()
           .Select(GetNavigationInfo).LastOrDefault(info => info is not null)?.Section;
   ```

3. In `src/AppTemplate/WindowShell.xaml.cs`, with `using Microsoft.UI.Xaml.Data;`:

   - Keep the navigation service and the open frame in fields, and use them in the constructor:

     ```csharp
     private readonly INavigationService _navigationService;
     private Frame _openFrame;
     ```

     ```csharp
     _navigationService = ServiceProvider.GetRequiredService<INavigationService>();
     _navigationService.Initialize();
     ```

     ```csharp
     _openFrame = RootFrame;
     _openFrame.Navigated += RootFrame_Navigated;
     _shell.RootFrameChanged += Shell_RootFrameChanged;
     ```

   - Replace the `Navigated` handler with:

     ```csharp
     private void RootFrame_Navigated(object sender, Microsoft.UI.Xaml.Navigation.NavigationEventArgs e) => UpdateNavigation();

     private void Shell_RootFrameChanged(object? sender, EventArgs e)
     {
         _openFrame.Navigated -= RootFrame_Navigated;
         _openFrame = RootFrame;
         _openFrame.Navigated += RootFrame_Navigated;

         _navigationService.Initialize();
         UpdateNavigation();
     }

     private void UpdateNavigation()
     {
         ViewModel.NotifyCanGoBackChanged();
         _sections.UpdateSelection();
     }
     ```

   - In `OnWindowClosed`, replace `RootFrame.Navigated -= RootFrame_Navigated;` with:

     ```csharp
     _shell.RootFrameChanged -= Shell_RootFrameChanged;
     _openFrame.Navigated -= RootFrame_Navigated;
     ```

   - In `UpdateSubtitle`, leave the text empty when `!_shell.ShowsTitle`. In `CustomizeWindow`, do the same with the title,
     after `AppTitleBar.Content = titleBarContent;`:

     ```csharp
     if (!_shell.ShowsTitle)
     {
         AppTitleBar.Title = "";
     }
     ```

   - Further down in `CustomizeWindow`, put this in front of the `if` that sets `MicaBackdrop`, and make that one an `else if`:

     ```csharp
     if (_shell is Control { Background: not null })
     {
         SetBinding(BackgroundProperty, new Binding { Source = _shell, Path = new("Background") });
     }
     ```

4. In `RegisterServices` in `src/AppTemplate/App.xaml.cs`, replace the line with your shell:

   ```csharp
   services.AddScoped<IShell, TabsShell>();
   services.AddScoped<TabsViewModel>();
   ```

5. In `src/AppTemplate/Resources/Styles.xaml`, add how narrow a tab can get. `TabView` doesn't find it anywhere else:

   ```xml
   <x:Double x:Key="TabViewItemMinWidth">140</x:Double>
   ```

6. Add these texts to every `Resources.resw`: `NewTab` ("New tab", "Nová karta"), `CloseTab` ("Close tab", "Zavřít kartu") and
   `OpenTabsFormat` ("Open tabs: {0}", "Otevřené karty: {0}").
7. Delete your old shell's two files, and `PageHost`, `BottomBar`, `SectionButton` and `NavigationViewSections` if nothing else
   uses them. In `.template-state.json`, set `"shell": "tabs"`.
8. Open your own documents with `TabsViewModel.Open`, as described in `docs/document-tabs.md`.

## Verify

```bash
dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj
```

Then run the app. Press Ctrl+T twice, open Settings in one of the tabs, and switch between them with Ctrl+Tab. Each tab keeps its
page. Make the window narrower than 640: the tabs turn into a button with their number, and the same page stays open.
