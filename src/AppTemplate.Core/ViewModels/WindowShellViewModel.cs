using System.ComponentModel;
using AppTemplate.Core.Services;
//#if (rating)
using AppTemplate.Services.Rating;
//#endif

namespace AppTemplate.Core.ViewModels;

public partial class WindowShellViewModel : ObservableObject
{
    private readonly INavigationService _navigationService;
    //#if (rating)
    private readonly IAppRatingService _rating;
    //#endif
    private readonly IStringLocalizer _localizer;
    //#if (rating)
    private bool _mainPageShown;
    private bool _mainPageLeft;
    //#if (tilesShell)
    private bool _hasTiles;
    //#endif
    //#if (tabsShell)
    private int _pagesShown;
    //#endif
    //#endif

    public WindowShellViewModel(
        INavigationService navigationService,
        //#if (rating)
        IAppRatingService rating,
        //#endif
        IStringLocalizer localizer)
    {
        _navigationService = navigationService ?? throw new ArgumentNullException(nameof(navigationService));
        //#if (rating)
        _rating = rating ?? throw new ArgumentNullException(nameof(rating));
        //#endif
        _localizer = localizer ?? throw new ArgumentNullException(nameof(localizer));
    }

    /// <summary>
    /// View model of the page that's shown now, if any.
    /// </summary>
    [ObservableProperty]
    public partial ViewModelBase? CurrentPage { get; private set; }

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

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial string LoadingStatusMessage { get; set; } = "";

    public bool CanGoBack => _navigationService.CanGoBack;

    /// <summary>
    /// Shows the title of <paramref name="page"/> and follows its changes until the next call.
    /// <see langword="null"/> clears the title.
    /// </summary>
    public void ShowPage(ViewModelBase? page)
    {
        // Showing the same page again doesn't mean that people came back to it.
        if (page == CurrentPage)
        {
            return;
        }

        if (CurrentPage is not null)
        {
            CurrentPage.PropertyChanged -= OnPagePropertyChanged;
        }

        CurrentPage = page;

        if (CurrentPage is not null)
        {
            CurrentPage.PropertyChanged += OnPagePropertyChanged;
            //#if (rating)
            _ = AskForRatingOnReturnAsync(CurrentPage);
            //#endif
        }

        UpdateTitle();
    }

    /// <summary>
    /// Clears the title, unless another page is shown already.
    /// </summary>
    public void LeavePage(ViewModelBase page)
    {
        if (CurrentPage == page)
        {
            ShowPage(null);
        }
    }

    //#if (rating)
    /// <summary>How long the user has to stay on the main page before the store's rating prompt.</summary>
    public TimeSpan PauseBeforeRating { get; init; } = TimeSpan.FromSeconds(2);

    //#if (tabsShell)
    /// <summary>Set it before showing a page that nobody came back to, such as the next one after closing a tab.</summary>
    public bool SkipNextRating { get; set; }

    //#endif
    /// <summary>
    /// Coming back to the main page is a pause in any app. If yours has a better moment, call
    /// <see cref="IAppRatingService.TryPromptForRatingAsync"/> there and remove this. See docs/app-rating.md.
    /// </summary>
    private async Task AskForRatingOnReturnAsync(ViewModelBase page)
    {
        //#if (tabsShell)
        var skip = SkipNextRating;
        SkipNextRating = false;
        var shown = ++_pagesShown;
        //#endif
        var isMainPage =
            //#if (tilesShell)
            // People come back to the tiles, so the page behind the first one is like any other.
            (_hasTiles |= page is StartViewModel) ? page is StartViewModel :
            //#endif
            page is MainViewModel;
        if (!isMainPage)
        {
            _mainPageLeft = _mainPageShown;
            return;
        }

        _mainPageShown = true;
        if (!_mainPageLeft)
        {
            return;
        }

        await Task.Delay(PauseBeforeRating);
        if (CurrentPage == page)
        {
            //#if (tabsShell)
            // People may have been in another tab in the meantime, and be back on the same page.
            if (skip || shown != _pagesShown)
            {
                return;
            }

            //#endif
            await _rating.TryPromptForRatingAsync();
        }
    }

    //#endif
    public void NotifyCanGoBackChanged() => OnPropertyChanged(nameof(CanGoBack));

    [RelayCommand]
    public void GoBack()
    {
        _navigationService.GoBack();
        NotifyCanGoBackChanged();
    }

    private void OnPagePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModelBase.PageTitle))
        {
            UpdateTitle();
        }
    }

    private void UpdateTitle() => Title = CurrentPage?.PageTitle ?? "";
}
