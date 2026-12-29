namespace AppTemplate.Services.Settings;

public interface IAppPreferences
{
    int DataVersion { get; set; }

    bool FirstStart { get; set; }

    int LaunchCount { get; set; }

    //#if (rating)
    bool OfferUserRating { get; set; }
    //#endif

    ElementTheme Theme { get; set; }
    //#if (languagePicker)

    /// <summary>Such as "cs", or empty for the system's language.</summary>
    string Language { get; set; }
    //#endif
}
