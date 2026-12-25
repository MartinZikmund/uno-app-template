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
    PageTitle = _localizer["ApplicationName"];
}
```

XAML markup extensions and converters can't use constructor injection. Use the static
[`Localizer`](../src/AppTemplate/Services/Localization/Localizer.cs) there: `Localizer.Instance["WelcomeTitle"]`. It
resolves the same `IStringLocalizer`, so both ways read the same strings.

## When a string is missing

`{markup:Localize}` and `Localizer` show `???WelcomeTitle???` for a key that doesn't exist, so a typo is easy to spot. An
injected `IStringLocalizer` returns the key itself, which is easier to miss.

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
