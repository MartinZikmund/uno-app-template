# Language picker

People can choose the app's language in Settings, under **Theme**. The list starts with "System default", then come the
languages from `LocalizationConfiguration:Cultures` in `appsettings.json`, each written in its own language, so that
somebody who can't read the current one still finds theirs.

To offer another language, [add it](./localization.md#adding-a-language). The picker needs nothing more. In an app with a
single language there's nothing to choose, so it stays hidden until you add a second one.

## The app has to restart

The choice counts from the next start, and Settings says so as soon as somebody picks another language. Pick the old one
again, and the message goes away.

The app could switch at once, but only halfway: new pages would come in the new language, inside a window that still has the
old one, with the old dates and numbers.

## How it works

- [`LanguageChoice`](../src/AppTemplate.Core/Services/Localization/LanguageChoice.cs) has the list, saves the choice in
  `IAppPreferences.Language` and knows whether a restart is needed. An empty value means the system's language.
- [`App.Language.cs`](../src/AppTemplate/App.Language.cs) applies it when the app starts, before it loads any text. It sets
  `ApplicationLanguages.PrimaryLanguageOverride`, which decides about your texts and about those inside WinUI's controls,
  such as "Copy" in a text box's menu.

If an update drops a language that somebody has chosen, their app goes back to "System default". The first start after the
update still uses the old choice, because the list of languages isn't read yet when the app applies it.

`LanguageChoice` is a singleton you can use elsewhere, such as in a first-run page. To send the chosen language to a server,
read `CultureInfo.CurrentUICulture`, which is right for "System default" as well.

<!--#if (hasWasm)-->
## On the web

.NET normally downloads only the [culture data](./web-first-load.md#culture-data) for the browser's language. Czech texts in
an English browser would then have English dates and numbers. So with the picker, `BlazorWebAssemblyLoadAllGlobalizationData`
in `AppTemplate.csproj` downloads the data for all languages. Compressed with Brotli, that's 350 KB. Without the picker it's
150 KB for English, French, Italian, German and Spanish, and 240 KB for most others.

If your web app has only one language, delete that property, and put it back when you add a second one.

<!--#endif-->
## Why the app doesn't open the system's setting instead

iOS, macOS and Android 13 and later have a language setting for each app, but Android lists only apps that
[declare their languages](https://developer.android.com/guide/topics/resources/app-languages), and yours doesn't yet.
Windows, Linux and the web have none, so the app needs its own choice there anyway. With one picker everywhere, people find
it in the same place, and you explain it once.

The two don't get in each other's way: "System default" follows the system's setting for your app where there is one, and
any other choice in the app wins over it.
