namespace AppTemplate.Core.Services.Localization;

/// <summary>Picks the text that goes with a number, such as "1 week" or "3 weeks". See docs/localization.md.</summary>
public static class PluralText
{
    /// <param name="localizer">Where the texts come from.</param>
    /// <param name="key">The key without its form: <c>Weeks</c> for <c>Weeks_One</c> and <c>Weeks_Other</c>.</param>
    /// <param name="count">The number as the user sees it. Round it here, not in the text: "1" and "1.0" need different forms.</param>
    public static string Plural(this IStringLocalizer localizer, string key, decimal count)
    {
        // The texts name their own language. CurrentUICulture may be another one, such as a device language the app doesn't have.
        PluralForm form = FormOf(localizer["ResourceLanguage"], count);
        LocalizedString text = localizer[$"{key}_{form}", count];

        return text.ResourceNotFound ? localizer[$"{key}_{PluralForm.Other}", count] : text;
    }

    /// <summary>The rules from https://www.unicode.org/cldr/charts/latest/supplemental/language_plural_rules.html.</summary>
    public static PluralForm FormOf(string language, decimal count)
    {
        bool isWhole = count.Scale == 0;
        return (language, Math.Abs(count)) switch
        {
            ("en", 1) when isWhole => PluralForm.One,
            ("en", _) => PluralForm.Other,
            //#if (czech)
            ("cs", _) when !isWhole => PluralForm.Many,
            ("cs", 1) => PluralForm.One,
            ("cs", >= 2 and <= 4) => PluralForm.Few,
            ("cs", _) => PluralForm.Other,
            //#endif
            _ => throw new NotSupportedException($"There is no plural rule for the language '{language}'. Add it to {nameof(PluralText)}."),
        };
    }
}
