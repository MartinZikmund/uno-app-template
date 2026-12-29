# Privacy policy link

The stores want your privacy policy to be easy to find, and two of them want it inside the app too. Set its address, and
Settings shows a **Privacy policy** card under **About** that opens it in the browser.

## Set the address

One setting, `AppConfig:PrivacyPolicyUrl` in `src/AppTemplate/appsettings.json`:

```json
"AppConfig": {
  "PrivacyPolicyUrl": "https://contoso.com/privacy"
}
```

It's empty in a new app. While it's empty, or isn't a full http(s) address, the card is hidden.

**Enter the same address in the store's listing.** The app and the listing are separate, and neither fills in the other.

## What the stores ask for

| Store | Who needs a policy | In the listing | In the app |
|---|---|---|---|
| [App Store](https://developer.apple.com/app-store/review/guidelines/#5.1.1) (5.1.1) | Every app | Yes | Yes |
| [Google Play](https://support.google.com/googleplay/android-developer/answer/10144311) | Every app, even one that touches no personal data | Yes | Yes |
| [Microsoft Store](https://learn.microsoft.com/windows/apps/publish/store-policies#105-personal-information) (10.5.1) | Apps that touch personal data, and always Win32 and Desktop Bridge apps | Yes | Optional |

Google Play also says what the page has to be like: public in every country, without a login, and
[not a PDF](https://support.google.com/googleplay/android-developer/answer/9859455).

In Apple's [Kids category](https://developer.apple.com/app-store/review/guidelines/#kids-category), every link out of the
app has to sit behind a parental gate, and this card is one. The template has no gate.

## A page for each language

The setting holds one address, so the simplest way is one page that has all your languages or picks one. If you need an
address per language, add a text called `PrivacyPolicyUrl` to each `Resources.resw` and return it in `App.xaml.cs` instead
of the setting:

```csharp
using AppTemplate.Services.Localization;

public string? PrivacyPolicyUrl => Localizer.Instance["PrivacyPolicyUrl"];
```

## Where it lives

- `AppConfig.PrivacyPolicyUrl` holds the setting, and `IApplication.PrivacyPolicyUrl` hands it to the view model.
- `WebAddress` (Core) checks the address. The [GitHub links](./github-links.md) use the same check.
- `SettingsViewModel.HasPrivacyPolicy` shows or hides the card, which is `PrivacyPolicyCard` in `SettingsView.xaml`. The
  strings are in every `Resources.resw`.
- If the page doesn't open, the app does the same as for [the other links](./github-links.md#when-a-link-doesnt-open).
