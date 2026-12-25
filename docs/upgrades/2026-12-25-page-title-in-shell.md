---
title: Show the page's title in the title bar and window title
impact: recommended
features: []
platforms: [windows, desktop, wasm]
---

## Why

The shell looked for the page's view model in `Frame.Navigated`, but `ViewBase` only creates it after that event. So
the window title never showed the page's title, and the Windows title bar showed the app name twice on every page.

`ViewBase` now tells `WindowShellViewModel` which page is shown. The title bar shows the page's title and follows it
when it changes, the window title is `{page} - {app}`, and a page without a title shows only the app name.

## Who is affected

Apps whose `WindowShell.xaml.cs` still reads `DataContext` in `InnerFrame_Navigated`. If you already fixed this
another way, keep your version.

## Steps

1. Replace the title code in `src/AppTemplate.Core/ViewModels/WindowShellViewModel.cs`. The constructor also takes an
   `IStringLocalizer`, and `Title` can only be set by `ShowPage`:

   ```csharp
   private readonly IStringLocalizer _localizer;
   private ViewModelBase? _currentPage;

   public WindowShellViewModel(INavigationService navigationService, IStringLocalizer localizer)
   {
       _navigationService = navigationService ?? throw new ArgumentNullException(nameof(navigationService));
       _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
   }

   /// <summary>
   /// Title of the current page, empty when the page has none.
   /// </summary>
   [ObservableProperty]
   [NotifyPropertyChangedFor(nameof(WindowTitle))]
   public partial string Title { get; private set; } = "";

   public string WindowTitle
   {
       get
       {
           string appName = _localizer["ApplicationName"];
           return Title.Length > 0 ? $"{Title} - {appName}" : appName;
       }
   }

   /// <summary>
   /// Shows the title of <paramref name="page"/> and follows its changes until the next call.
   /// <see langword="null"/> clears the title.
   /// </summary>
   public void ShowPage(ViewModelBase? page)
   {
       if (_currentPage is not null)
       {
           _currentPage.PropertyChanged -= OnPagePropertyChanged;
       }

       _currentPage = page;

       if (_currentPage is not null)
       {
           _currentPage.PropertyChanged += OnPagePropertyChanged;
       }

       UpdateTitle();
   }

   /// <summary>
   /// Clears the title, unless another page is shown already.
   /// </summary>
   public void LeavePage(ViewModelBase page)
   {
       if (_currentPage == page)
       {
           ShowPage(null);
       }
   }

   private void OnPagePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
   {
       if (e.PropertyName == nameof(ViewModelBase.PageTitle))
       {
           UpdateTitle();
       }
   }

   private void UpdateTitle() => Title = _currentPage?.PageTitle ?? "";
   ```

2. In `src/AppTemplate/Views/ViewBase.cs`, add:

   ```csharp
   private void ShowInShell()
   {
       // A view in a nested frame must not replace the title of the page around it.
       if (ViewModel is not null
           && FindWindowShell(Frame?.XamlRoot?.Content) is { } windowShell
           && ReferenceEquals(windowShell.RootFrame.Content, this))
       {
           windowShell.ViewModel.ShowPage(ViewModel);
       }
   }
   ```

   Call it right after both calls to the view model's `OnNavigatedTo`: `ViewModel.OnNavigatedTo(_pendingParameter)` in
   `OnPageLoading` and `ViewModel!.OnNavigatedTo(e.Parameter)` in the page's own `OnNavigatedTo`. Then clear the title
   when the page is left:

   ```csharp
   // Before
   ViewModel?.OnNavigatedFrom();

   // After
   if (ViewModel is not null)
   {
       ViewModel.OnNavigatedFrom();
       FindWindowShell(Frame?.XamlRoot?.Content)?.ViewModel.LeavePage(ViewModel);
   }
   ```

3. In `src/AppTemplate/WindowShell.xaml.cs`:
   - Delete the `_currentPageViewModel` field, `PageViewModel_PropertyChanged` and `UpdatePageTitle`.
   - In `InnerFrame_Navigated`, delete the code that uses them and the `else` branch that sets `ViewModel.Title`. Keep
     the last two lines, `ViewModel.NotifyCanGoBackChanged();` and `UpdateNavigationViewSelection();`.
   - In `ViewModel_PropertyChanged`, compare with `nameof(WindowShellViewModel.WindowTitle)` instead of `Title`.
   - In `UpdateWindowTitle`, use `ViewModel.WindowTitle` instead of `ViewModel.Title`, and drop the null check.
   - In `OnWindowClosed`, replace the `_currentPageViewModel` block with `ViewModel.ShowPage(null);`.

4. Give your first page a title of its own, or none. In `MainViewModel`, the app name would show up twice again:

   ```csharp
   // Before
   PageTitle = _localizer["ApplicationName"];

   // After
   PageTitle = _localizer["Home"];
   ```

   `Home` is already in the template's `Resources.resw` files, as the text of the menu item.

5. Set `PageTitle` in any other view model that should show a title. Until now it had no effect on the shell, so check
   what your existing pages set.

## Verify

Run the app on Windows or desktop. The window title reads `Home - <your app>`, changes to `Settings - <your app>` on
Settings, and changes back when you go back. On Windows, the title bar shows the app name once, followed by the
page's title.
