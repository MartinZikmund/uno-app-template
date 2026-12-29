using AppTemplate.Core.Infrastructure;
using AppTemplate.Core.Models;
//#if (languagePicker)
using AppTemplate.Core.Services.Localization;
//#endif
//#if (fileLogging)
using AppTemplate.Services;
using AppTemplate.Services.Dialogs;
using AppTemplate.Services.Logging;
//#endif
using AppTemplate.Services.Settings;
using AppTemplate.Services.Theming;
using Microsoft.Extensions.Logging;
using MZikmund.Toolkit.WinUI.Services;
//#if (rating)
using IAppRatingService = AppTemplate.Services.Rating.IAppRatingService; // The toolkit has one too.
//#endif

namespace AppTemplate.Core.ViewModels;

public partial class SettingsViewModel : ViewModelBase
{
    private readonly IStringLocalizer _localizer;
    private readonly IAppPreferences _appPreferences;
    private readonly IThemeManager _themeManager;
    private readonly IPreferences _preferences;
    private readonly IApplication _application;
    private readonly ILogger<SettingsViewModel> _logger;
    //#if (languagePicker)
    private readonly LanguageChoice _languageChoice;
    //#endif
    //#if (fileLogging)
    private readonly IFolderLauncher _folderLauncher;
    private readonly ILogFolderProvider _logFolder;
    private readonly IErrorDialogService _errorDialog;
    //#endif
    //#if (rating)
    private readonly IAppRatingService _rating;
    //#endif
    private bool _isInitializing;

    public SettingsViewModel(
        IStringLocalizer localizer,
        IAppPreferences appPreferences,
        IThemeManager themeManager,
        IPreferences preferences,
        IApplication application,
        ILogger<SettingsViewModel> logger,
        //#if (languagePicker)
        LanguageChoice languageChoice,
        //#endif
        //#if (fileLogging)
        IFolderLauncher folderLauncher,
        ILogFolderProvider logFolder,
        IErrorDialogService errorDialog,
        //#endif
        //#if (rating)
        IAppRatingService rating,
        //#endif
        RepositoryLinks repositoryLinks)
    {
        _localizer = localizer;
        _appPreferences = appPreferences;
        _themeManager = themeManager;
        _preferences = preferences;
        _application = application;
        _logger = logger;
        //#if (languagePicker)
        _languageChoice = languageChoice;
        //#endif
        //#if (fileLogging)
        _folderLauncher = folderLauncher;
        _logFolder = logFolder;
        _errorDialog = errorDialog;
        //#endif
        //#if (rating)
        _rating = rating;
        //#endif
        RepositoryLinks = repositoryLinks;
        PageTitle = _localizer["Settings"];
    }

    public override void OnNavigatedTo(object? parameter)
    {
        base.OnNavigatedTo(parameter);
        try
        {
            _isInitializing = true;
            Theme = _appPreferences.Theme;
            //#if (languagePicker)
            Language = _languageChoice.Selected;
            //#endif
        }
        finally
        {
            _isInitializing = false;
        }
    }

    public ElementTheme[] ThemeOptions { get; } = [ElementTheme.Default, ElementTheme.Light, ElementTheme.Dark];

    [ObservableProperty]
    public partial ElementTheme Theme { get; set; }

    partial void OnThemeChanged(ElementTheme value)
    {
        if (_isInitializing)
        {
            return;
        }

        _themeManager.SetTheme(value);
        _appPreferences.Theme = value;
    }

    //#if (languagePicker)
    public bool CanChooseLanguage => _languageChoice.IsAvailable;

    public IReadOnlyList<AppLanguage> LanguageOptions => _languageChoice.Languages;

    [ObservableProperty]
    public partial AppLanguage? Language { get; set; }

    partial void OnLanguageChanged(AppLanguage? value)
    {
        if (_isInitializing || value is null)
        {
            return;
        }

        _languageChoice.Selected = value;
        OnPropertyChanged(nameof(LanguageNeedsRestart));
    }

    public bool LanguageNeedsRestart => _languageChoice.NeedsRestart;

    //#endif
    public RepositoryLinks RepositoryLinks { get; }

    public bool HasRepositoryLinks => RepositoryLinks.IsAvailable;

    [RelayCommand]
    private Task ReportProblemAsync() => OpenLinkAsync(RepositoryLinks.ReportProblemUri);

    [RelayCommand]
    private Task OpenSourceCodeAsync() => OpenLinkAsync(RepositoryLinks.RepositoryUri);

    private async Task OpenLinkAsync(Uri? link)
    {
        if (link is null)
        {
            return;
        }

        try
        {
            if (await _application.OpenLinkAsync(link))
            {
                return;
            }

            _logger.LogWarning("Could not open {Link}", link);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not open {Link}", link);
        }
        //#if (fileLogging)

        // The address helps the user more than the exception does.
        await _errorDialog.ShowAsync(_localizer["OpenLinkFailed"], _localizer["OpenLinkFailedFormat", link]);
        //#endif
    }

    public string AppVersion => _application.AppVersion;

    private Uri? PrivacyPolicyUri => WebAddress.Parse(_application.PrivacyPolicyUrl);

    public bool HasPrivacyPolicy => PrivacyPolicyUri is not null;

    [RelayCommand]
    private Task OpenPrivacyPolicyAsync() => OpenLinkAsync(PrivacyPolicyUri);

    //#if (worktreeIdentity)
    /// <summary>
    /// Localized "Worktree: {name}" line shown under the version, or <see langword="null"/> when
    /// this build did not come from a git worktree. Composed here rather than in XAML because
    /// {markup:Localize} takes no format arguments.
    /// </summary>
    public string? WorktreeLabel =>
        _application.WorktreeName is { Length: > 0 } worktree
            ? _localizer["WorktreeFormat", worktree].Value
            : null;

    //#endif
    //#if (fileLogging)
    public bool CanOpenLogsFolder => _folderLauncher.IsSupported;

    [RelayCommand]
    private async Task OpenLogsFolderAsync()
    {
        if (!await _folderLauncher.OpenAsync(_logFolder.FolderPath))
        {
            await _errorDialog.ShowAsync(
                _localizer["OpenLogsFolder"],
                _localizer["OpenLogsFolderFailed"]);
        }
    }

    //#endif
    //#if (rating)
    public bool CanRateApp => _rating.HasReviewPage;

    [RelayCommand]
    private Task RateAppAsync() => _rating.OpenReviewPageAsync();

    //#endif
    public bool IsDebug =>
#if DEBUG
        true;
#else
        false;
#endif

    [RelayCommand]
    private void ClearPreferences()
    {
        _preferences.Clear();
    }
}
