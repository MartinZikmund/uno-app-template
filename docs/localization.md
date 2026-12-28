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
- **Plural forms** differ between languages, so if a key ending in `_Other` exists, its `_Zero`, `_One`, `_Two`, `_Few` and
  `_Many` forms may be missing in some of them. `_Other` itself has to be in all.
<!--#endif-->

## Adding a language

Using German (`de`) as the example:

1. Copy `src/AppTemplate/Strings/en/` to `src/AppTemplate/Strings/de/` and translate the values.
2. Add `"de"` to `LocalizationConfiguration:Cultures` in `src/AppTemplate/appsettings.json`.
<!--#if (hasAndroid)-->
3. Android: add `Platforms/Android/Resources/values-de/Strings.xml` with the translated app name.
<!--#endif-->
<!--#if (hasIos || hasTvos)-->
4. Apple: add `Resources/de.lproj/InfoPlist.strings` under the platform's folder, and `de` to `CFBundleLocalizations` in
   its `Info.plist`.
<!--#endif-->

Then switch the device or system language and check that the app follows.
