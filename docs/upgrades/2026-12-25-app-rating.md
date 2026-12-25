---
title: Ratings go through each store's own prompt, and nothing opens a placeholder link
impact: recommended
features: [rating]
platforms: []
---

## Why

The rating feature couldn't work as shipped:

- It opened `ms-windows-store://review/?ProductId=REPLACE_WITH_STORE_ID` on every platform, Android and iOS included.
- Nothing called it, so nobody was ever asked.
- It showed its own "Enjoying the app?" dialog first. Apple
  [disallows custom review prompts](https://developer.apple.com/app-store/review/guidelines/#5.6.1), and Google
  [doesn't want a question](https://developer.android.com/guide/playcore/in-app-review#when-to-request) before its card.

Now the app shows the store's own prompt on Windows, Android and iOS, once, after the fifth launch. Settings gets a
**Rate this app** link that opens the store page, and hides it when there's no store or no store id.

## Who is affected

Apps with `src/AppTemplate/Services/Rating`. To see whether yours still has the placeholder:

```bash
grep -rn REPLACE_WITH_STORE_ID src
```

If you call `StoreContext.RequestRateAndReviewAppAsync` from a button, replace that call with step 5: the stores limit
how often the prompt appears, so the button often does nothing.

Skip this if your app isn't in a store. Turn the feature off instead: delete the `Rating` folder, its registration in
`App.xaml.cs`, `OfferUserRating` and the `RateApp…` strings.

## Steps

`mzuno-app upgrade --patch` delivers steps 1 to 5, except where you've changed the same lines. Step 6 is always yours.

1. Delete `src/AppTemplate/Services/Rating/AppRatingService.cs` and `IAppRatingService.cs`. Copy these from the template:

   - [`src/AppTemplate.Core/Services/Rating/`](https://github.com/MartinZikmund/uno-app-template/tree/main/src/AppTemplate.Core/Services/Rating):
     when to ask, and the store links
   - [`src/AppTemplate/Services/Rating/`](https://github.com/MartinZikmund/uno-app-template/tree/main/src/AppTemplate/Services/Rating):
     the store on each platform. Leave out `StoreReview.Android.cs` without an Android head
   - [`docs/app-rating.md`](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/app-rating.md)
   - with the tests feature,
     [`tests/AppTemplate.Core.Tests/Services/Rating/`](https://github.com/MartinZikmund/uno-app-template/tree/main/tests/AppTemplate.Core.Tests/Services/Rating)

   `TryPromptForRatingAsync()` keeps its name and namespace, so existing calls still compile. Take them off buttons.

2. In `App.xaml.cs`, register the store next to the service:

   ```csharp
   services.AddScoped<IStoreReview, StoreReview>();
   services.AddScoped<IAppRatingService, AppRatingService>();
   ```

3. With an Android head, add Google's review library. In `src/Directory.Packages.props`:

   ```xml
   <PackageVersion Include="Xamarin.Google.Android.Play.Review" Version="2.0.2.10" />
   ```

   In `AppTemplate.csproj`:

   ```xml
   <ItemGroup Condition="'$(IsAndroid)' == 'true'">
       <PackageReference Include="Xamarin.Google.Android.Play.Review" />
   </ItemGroup>
   ```

   Don't use Uno's `GooglePlay` feature for this on Uno 7.0. It brings Play Core 1.10.3, which Play Console
   [flags as incompatible](https://github.com/unoplatform/uno/issues/24948).

4. Pick the moment to ask. The template asks when the user comes back to the main page, in
   [`WindowShellViewModel`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/ViewModels/WindowShellViewModel.cs)
   (`AskForRatingOnReturnAsync`). A moment when the user has just finished something in your app is better: inject
   `IAppRatingService` there and call

   ```csharp
   await _rating.TryPromptForRatingAsync();
   ```

   Don't call it during startup or from a button. It does nothing until the fifth launch, and asks only once.

5. Add **Rate this app** to Settings:

   - In `AppConfig.cs`, two settings:

     ```csharp
     public string? AppStoreId { get; init; }

     public string? MicrosoftStoreId { get; init; }
     ```

   - In `SettingsViewModel`, inject `IAppRatingService rating` and add the lines below. The toolkit has an interface with
     the same name, so the file also needs
     `using IAppRatingService = AppTemplate.Services.Rating.IAppRatingService;`.

     ```csharp
     public bool CanRateApp => _rating.HasReviewPage;

     [RelayCommand]
     private Task RateAppAsync() => _rating.OpenReviewPageAsync();
     ```

   - In `SettingsView.xaml`, after the card with the app's version:

     ```xml
     <toolkit:SettingsCard
         AutomationProperties.AutomationId="RateAppCard"
         Command="{x:Bind ViewModel.RateAppCommand}"
         Description="{markup:Localize Key=RateAppDescription}"
         Header="{markup:Localize Key=RateApp}"
         IsClickEnabled="True"
         Visibility="{x:Bind ViewModel.CanRateApp}">
         <toolkit:SettingsCard.HeaderIcon>
             <FontIcon Glyph="&#xE734;" />
         </toolkit:SettingsCard.HeaderIcon>
         <toolkit:SettingsCard.ActionIcon>
             <FontIcon Glyph="&#xE8A7;" />
         </toolkit:SettingsCard.ActionIcon>
     </toolkit:SettingsCard>
     ```

   - In each `Resources.resw`, replace `RateAppTitle`, `RateAppMessage` and `RateAppConfirm` with `RateApp`
     ("Rate this app", "Ohodnotit aplikaci") and `RateAppDescription` ("Write a review in the store",
     "Napište recenzi v obchodě").

6. Put your store ids into `src/AppTemplate/appsettings.json`. A patch can't know them:

   ```json
   "AppConfig": {
     "AppStoreId": "1234567890",
     "MicrosoftStoreId": "9ABCDEFGH123"
   }
   ```

   The first is the **Apple ID** under **App Information** in App Store Connect. The second is the **Store ID** under
   **Product identity** in Partner Center. Google Play needs none.

Rating no longer needs the dialog and launcher services. If `.template-state.json` has `rating` on, and `dialogs` or
`launcher` off, but your own code uses those services, set them to `"True"` before you upgrade, or the patch removes
them.

If the app is in the App Store's Kids category, **Rate this app** is a link out of the app, so put it behind your
parental gate.

## Verify

```bash
grep -rn REPLACE_WITH_STORE_ID src        # finds nothing
dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj
```

Then run the Windows or iOS head: **Settings** shows **Rate this app**, and it opens your app's page in the store. The
prompt itself only appears in a copy from the store, or in an iOS debug build. See
[Testing it](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/app-rating.md#testing-it).
