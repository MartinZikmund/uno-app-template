---
title: Link the privacy policy in Settings
impact: recommended
features: []
platforms: []
---

## Why

Apple ([guideline 5.1.1](https://developer.apple.com/app-store/review/guidelines/#5.1.1)) and
[Google Play](https://support.google.com/googleplay/android-developer/answer/10144311) want every app to link its privacy
policy inside the app, not only in the store's listing. The app had no place for it.

Settings now has a **Privacy policy** card under **About**. It appears once you set `AppConfig:PrivacyPolicyUrl`.

## Who is affected

Apps in the App Store or on Google Play. For the Microsoft Store, the link inside the app is optional. Skip this if your
app already links its policy.

## Steps

`mzuno-app upgrade --patch` delivers steps 1 to 5, except where you've changed the same lines.

1. Add `src/AppTemplate.Core/Models/WebAddress.cs`:

   ```csharp
   namespace AppTemplate.Core.Models;

   /// <summary>Reads the web addresses people type into <c>appsettings.json</c>.</summary>
   public static class WebAddress
   {
       /// <summary>Returns <see langword="null"/> when the text is empty or not an http(s) address.</summary>
       public static Uri? Parse(string? text) =>
           Uri.TryCreate(text?.Trim(), UriKind.Absolute, out var uri) &&
           (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
               ? uri
               : null;
   }
   ```

   If you have `RepositoryLinks.cs` in the same folder, let it use the same check:

   ```diff
   -if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
   -    (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
   +if (WebAddress.Parse(trimmed) is { } uri)
   ```

2. Add the setting to `src/AppTemplate/Models/AppConfig.cs`, and `"PrivacyPolicyUrl": "",` to `AppConfig` in
   `src/AppTemplate/appsettings.json`:

   ```csharp
   /// <summary>Address of the privacy policy, shown under Settings. Leave empty to hide it.</summary>
   public string? PrivacyPolicyUrl { get; init; }
   ```

3. Pass it on. In `src/AppTemplate.Core/Infrastructure/IApplication.cs`:

   ```csharp
   /// <summary>Address of the privacy policy as configured, so it can be empty or invalid.</summary>
   string? PrivacyPolicyUrl { get; }
   ```

   In `src/AppTemplate/App.xaml.cs`:

   ```csharp
   public string? PrivacyPolicyUrl => Services.GetRequiredService<IOptions<AppConfig>>().Value.PrivacyPolicyUrl;
   ```

   A class of yours that implements `IApplication`, such as a fake for tests, needs the property as well.

4. Add this to `src/AppTemplate.Core/ViewModels/SettingsViewModel.cs`. If it has no `OpenLinkAsync` method yet, first do
   steps 1 and 2 of
   [Handle a link in Settings that doesn't open](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-28-settings-links-that-fail.md).

   ```csharp
   private Uri? PrivacyPolicyUri => WebAddress.Parse(_application.PrivacyPolicyUrl);

   public bool HasPrivacyPolicy => PrivacyPolicyUri is not null;

   [RelayCommand]
   private Task OpenPrivacyPolicyAsync() => OpenLinkAsync(PrivacyPolicyUri);
   ```

5. Add the card to `src/AppTemplate/Views/SettingsView.xaml`, right after the card with the app's version:

   ```xml
   <!--  Hidden unless AppConfig:PrivacyPolicyUrl is set  -->
   <toolkit:SettingsCard
       AutomationProperties.AutomationId="PrivacyPolicyCard"
       Command="{x:Bind ViewModel.OpenPrivacyPolicyCommand}"
       Description="{markup:Localize Key=PrivacyPolicyDescription}"
       Header="{markup:Localize Key=PrivacyPolicy}"
       IsClickEnabled="True"
       Visibility="{x:Bind ViewModel.HasPrivacyPolicy}">
       <toolkit:SettingsCard.HeaderIcon>
           <FontIcon Glyph="&#xEA18;" />
       </toolkit:SettingsCard.HeaderIcon>
       <toolkit:SettingsCard.ActionIcon>
           <FontIcon Glyph="&#xE8A7;" />
       </toolkit:SettingsCard.ActionIcon>
   </toolkit:SettingsCard>
   ```

   Its texts go into every `Resources.resw` you ship. The template's
   [Czech file](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate/Strings/cs/Resources.resw) has
   them too.

   ```xml
   <data name="PrivacyPolicy" xml:space="preserve">
     <value>Privacy policy</value>
   </data>
   <data name="PrivacyPolicyDescription" xml:space="preserve">
     <value>How the app handles your data</value>
   </data>
   ```

6. A patch can't do this one: put the address of your policy into `PrivacyPolicyUrl`, and the same address into each
   store's listing. If you have no policy yet, write one first, because Apple and Google Play ask for it even when the app
   collects nothing. See
   [docs/privacy-policy.md](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/privacy-policy.md).

## Verify

With the address set, open Settings: the card is under **About** and opens your policy. Set it to `""`, and the card is
gone.
