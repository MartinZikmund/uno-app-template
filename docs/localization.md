# Localization

Add every user-facing string to the `.resw` file of each language under `src/AppTemplate/Strings/`, then read it by key.

## In XAML

```xml
<TextBlock Text="{markup:Localize Key=WelcomeTitle}" />
```

## In code

Inject `IStringLocalizer` wherever constructor injection works, as `MainViewModel` does:

```csharp
public MainViewModel(IStringLocalizer localizer)
{
    _localizer = localizer;
    PageTitle = _localizer["Home"];
}
```

XAML markup extensions and converters can't use constructor injection. Use the static
[`Localizer`](../src/AppTemplate/Services/Localization/Localizer.cs) there: `Localizer.Instance["WelcomeTitle"]`. It
resolves the same `IStringLocalizer`, so both ways read the same strings.

## Texts with a number

It's "1 week", but "3 weeks". Give each form its own key, ending in the name that the
[Unicode CLDR](https://www.unicode.org/cldr/charts/latest/supplemental/language_plural_rules.html) uses for it. `Weeks`
is only an example here, the app has no such text:

- `Weeks_One`: `{0} week`
- `Weeks_Other`: `{0} weeks`

<!--#if (czech)-->
Czech needs four:

- `Weeks_One`: `{0} týden`, for 1
- `Weeks_Few`: `{0} týdny`, for 2 to 4
- `Weeks_Many`: `{0} týdne`, for decimals, such as 1,5
- `Weeks_Other`: `{0} týdnů`, for the rest

<!--#endif-->
Then let [`PluralText`](../src/AppTemplate.Core/Services/Localization/PluralText.cs) pick one:

```csharp
using AppTemplate.Core.Services.Localization;

WeeksText = _localizer.Plural("Weeks", weeks);
```

- **Round the number before you pass it**, not in the text, because "1 week" and "1.0 weeks" need different forms. A
  `double` needs a cast to `decimal`. `{0:N0}` is fine for thousands separators in whole numbers.
- **`ResourceLanguage` decides which rule applies.** Every `Resources.resw` names its own language there. The language of
  the device doesn't count, because the app may not have texts for it.
- **A missing form** shows the `_Other` text, so the user reads "1 weeks" and not a key.

## When a string is missing

`{markup:Localize}` and `Localizer` show `???WelcomeTitle???` for a key that doesn't exist, so a typo is easy to spot. An
injected `IStringLocalizer` returns the key itself, which is easier to miss.

<!--#if (tests)-->
Usually a test tells you first.
[`ResourceFileTests`](../tests/AppTemplate.Core.Tests/Localization/ResourceFileTests.cs) fails when:

- a language lacks a key that another language has, contains a key twice, or leaves a text empty;
- a translation has other placeholders than the rest. Only the number counts, because `{0:MMM d}` in English may well be
  `{0:d. M.}` in Czech;
- `{markup:Localize}`, `Localizer` or a variable called `localizer` or `_localizer` asks for a key that doesn't exist.

The tests find your languages themselves. Two things need your attention:

- **Keys put together at runtime** aren't checked, such as `_localizer[$"Day_{day}"]`. `EnumLocalizationConverter` works
  that way too: it turns `ElementTheme.Dark` into `ElementTheme_Dark`. Add a `[DataRow]` to `Keys_OfEnumValues_Exist` for
  each enum you show with it.
- **Plural forms** differ between languages. Each language needs the forms that its rule in `PluralText` can pick, and may
  leave out the rest. The tests in `ResourceFileTests.Plurals.cs` check every key you pass to `Plural`, and every key that
  has `_Other` and another form.
<!--#endif-->

## Adding a language

Using German (`de`) as the example:

1. Copy `src/AppTemplate/Strings/en/` to `src/AppTemplate/Strings/de/`, set `ResourceLanguage` to `de` and translate the
   other values.
2. Add `"de"` to `LocalizationConfiguration:Cultures` in `src/AppTemplate/appsettings.json`.
<!--#if (hasAndroid)-->
3. Android: add `Platforms/Android/Resources/values-de/Strings.xml` with the translated app name.
<!--#endif-->
<!--#if (hasIos || hasTvos)-->
4. Apple: add `Resources/de.lproj/InfoPlist.strings` under the platform's folder, and `de` to `CFBundleLocalizations` in
   its `Info.plist`.
<!--#endif-->

If the app has [texts with a number](#texts-with-a-number), also add the language's rule to `FormOf` in `PluralText`.
Until then, `Plural` throws an exception that names the language. German works like English, so
`("en" or "de", 1) when isWhole` and `("en" or "de", _)` cover both. Don't guess the others: Polish uses `_Few` for 22,
and `_Other` only for decimals.

<!--#if (languagePicker)-->
The [language picker](./language-picker.md) in Settings offers the new language on its own.

<!--#endif-->
Then switch the device or system language and check that the app follows.
