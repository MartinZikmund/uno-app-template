using MZikmund.Toolkit.WinUI.Services;

namespace AppTemplate.Services.Settings;

public sealed class AppPreferences : IAppPreferences
{
    private readonly IPreferences _preferences;

    public AppPreferences(IPreferences preferences)
    {
        _preferences = preferences ?? throw new ArgumentNullException(nameof(preferences));
    }

    private const string DataVersionKey = "AppDataVersion";
    public int DataVersion
    {
        get => _preferences.Get(DataVersionKey, 0);
        set => _preferences.Set(DataVersionKey, value);
    }

    private const string FirstStartKey = "AppFirstStart";
    public bool FirstStart
    {
        get => _preferences.Get(FirstStartKey, true);
        set => _preferences.Set(FirstStartKey, value);
    }

    private const string LaunchCountKey = "AppLaunchCount";
    public int LaunchCount
    {
        get => _preferences.Get(LaunchCountKey, 0);
        set => _preferences.Set(LaunchCountKey, value);
    }

    //#if (rating)
    private const string OfferUserRatingKey = "OfferUserRating";
    public bool OfferUserRating
    {
        get => _preferences.Get(OfferUserRatingKey, true);
        set => _preferences.Set(OfferUserRatingKey, value);
    }

    //#endif
    private const string ThemeKey = "AppTheme";
    public ElementTheme Theme
    {
        get => _preferences.GetComplex(ThemeKey, ElementTheme.Default);
        set => _preferences.SetComplex(ThemeKey, value);
    }
    //#if (languagePicker)

    private const string LanguageKey = "AppLanguage";
    public string Language
    {
        get => _preferences.Get(LanguageKey, "");
        set => _preferences.Set(LanguageKey, value);
    }
    //#endif
    //#if (mailShell)

    private const string ListWidthKey = "ListWidth";
    public double ListWidth
    {
        get => _preferences.Get(ListWidthKey, 0.0);
        set => _preferences.Set(ListWidthKey, value);
    }
    //#endif
}
