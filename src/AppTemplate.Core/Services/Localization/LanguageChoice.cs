using System.Globalization;
using AppTemplate.Services.Settings;
using Uno.Extensions.Localization;

namespace AppTemplate.Core.Services.Localization;

/// <summary>The language the user chose for the app, which it starts with the next time. See docs/language-picker.md.</summary>
public sealed class LanguageChoice
{
    private readonly IAppPreferences _preferences;
    private readonly string _languageAtStart;

    public LanguageChoice(IAppPreferences preferences, ILocalizationService localization, IStringLocalizer localizer)
    {
        _preferences = preferences;
        _languageAtStart = preferences.Language;
        List<AppLanguage> languages =
        [
            new("", localizer["SystemLanguage"]),
            .. localization.SupportedCultures
                .Select(culture => new AppLanguage(culture.Name, NameOf(culture)))
                .OrderBy(language => language.Name, StringComparer.CurrentCulture),
        ];
        Languages = languages;

        if (languages.All(language => language.Tag != _languageAtStart))
        {
            // An update dropped it. The app has started with it once more, and uses the system's language from the next start.
            preferences.Language = "";
        }
    }

    /// <summary>The system's language, then the ones in <c>LocalizationConfiguration:Cultures</c>.</summary>
    public IReadOnlyList<AppLanguage> Languages { get; }

    /// <summary>With a single language there's nothing to choose.</summary>
    public bool IsAvailable => Languages.Count > 2;

    public AppLanguage Selected
    {
        get => Languages.FirstOrDefault(language => language.Tag == _preferences.Language) ?? Languages[0];
        set => _preferences.Language = value.Tag;
    }

    public bool NeedsRestart => _preferences.Language != _languageAtStart;

    // Many languages write their own name in lower case, which looks out of place in a list.
    private static string NameOf(CultureInfo culture) => culture.TextInfo.ToUpper(culture.NativeName[0]) + culture.NativeName[1..];
}
