using System.Globalization;
using AppTemplate.Services.Settings;
using Windows.Globalization;

namespace AppTemplate;

/// <summary>Starts the app in the language chosen in Settings. See docs/language-picker.md.</summary>
public partial class App
{
    // Only at the start. Set while the app runs, new pages would be in the new language and the rest still in the old one.
    private static void ApplyChosenLanguage()
    {
        var language = new AppPreferences(new Preferences()).Language;
        if ((ApplicationLanguages.PrimaryLanguageOverride ?? "") == language)
        {
            return; // The system remembers it.
        }

        ApplicationLanguages.PrimaryLanguageOverride = language;

#if !WINDOWS
        // Uno has set the culture by now, from the language before.
        var culture = CultureInfo.GetCultureInfo(language.Length > 0 ? language : ApplicationLanguages.Languages[0]);
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
#endif
    }
}
