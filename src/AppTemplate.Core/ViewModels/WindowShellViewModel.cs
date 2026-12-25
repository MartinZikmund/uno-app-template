using System.ComponentModel;
using AppTemplate.Core.Services;

namespace AppTemplate.Core.ViewModels;

public partial class WindowShellViewModel : ObservableObject
{
    private readonly INavigationService _navigationService;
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

    private void UpdateTitle() => Title = _currentPage?.PageTitle ?? "";
}
