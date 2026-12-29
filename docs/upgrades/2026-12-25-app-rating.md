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

Now the app shows the store's own prompt on Windows, Android and iOS, once, from the fifth launch on. Settings gets a
**Rate this app** link that opens the store page, and hides it when there's no store or no store id.

## Who is affected

Apps with `src/AppTemplate/Services/Rating`. To see whether yours still has the placeholder:

```bash
grep -rn REPLACE_WITH_STORE_ID src
```

If you call `StoreContext.RequestRateAndReviewAppAsync` from a button, replace that call with step 5: the stores limit
how often the prompt appears, so the button often does nothing.

Skip this if your app isn't in a store, and turn the feature off instead: delete the `Rating` folder, its registration
and `using` in `App.xaml.cs`, `OfferUserRating` and the `RateApp…` strings, and set `"rating": "False"` in
`.template-state.json`. Without that last part, `mzuno-app upgrade --patch` brings the feature back. To leave it out
after a patch, also delete the files listed in step 1 and undo the changes from steps 2 to 6.

## Steps

`mzuno-app upgrade --patch` delivers steps 1 to 6, except where you've changed the same lines. Step 7 is always yours.

1. Delete `src/AppTemplate/Services/Rating/AppRatingService.cs` and `IAppRatingService.cs`. Copy these from the template:

   - [`src/AppTemplate.Core/Services/Rating/`](https://github.com/MartinZikmund/uno-app-template/tree/main/src/AppTemplate.Core/Services/Rating):
     when to ask, and the store links
   - [`src/AppTemplate/Services/Rating/`](https://github.com/MartinZikmund/uno-app-template/tree/main/src/AppTemplate/Services/Rating):
     the store on each platform. Leave out `StoreReview.Android.cs` without an Android head
   - [`docs/app-rating.md`](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/app-rating.md)
   - with the tests feature,
     [`tests/AppTemplate.Core.Tests/Services/Rating/`](https://github.com/MartinZikmund/uno-app-template/tree/main/tests/AppTemplate.Core.Tests/Services/Rating),
     and `FakeStringLocalizer.cs` and `FakeNavigationService.cs` from
     [`Fakes/`](https://github.com/MartinZikmund/uno-app-template/tree/main/tests/AppTemplate.Core.Tests/Fakes) if you
     don't have them. Leave out `WindowShellRatingTests.cs` if you pick your own moment in step 4. Without
     `Services/Logging` in the Core project, delete what's between `//#if (fileLogging)` and `//#endif` in
     `SettingsViewModelRatingTests.cs`. Also delete its line `NullLogger<SettingsViewModel>.Instance,`, unless you've done
     [Handle a link in Settings that doesn't open](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-28-settings-links-that-fail.md)
     already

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

   Call it on the UI thread, but not during startup or from a button. It does nothing until the fifth launch, and asks
   only once. After an error, for example without a connection, it asks again in the next run of the app.

   To take the template's moment, copy everything between `//#if (rating)` and `//#endif` in its `WindowShellViewModel`,
   without those two comments. It needs the `ShowPage` method. If yours doesn't have one, apply
   [the page title note](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-25-page-title-in-shell.md)
   first.

5. Add **Rate this app** to Settings:

   - In `AppConfig.cs`, two settings:

     ```csharp
     public string? AppStoreId { get; init; }

     public string? MicrosoftStoreId { get; init; }
     ```

   - In `SettingsViewModel`, inject `IAppRatingService rating` right before `RepositoryLinks repositoryLinks`, where the
     copied tests expect it, and add the lines below. The toolkit has an interface with the same name, so the file also
     needs `using IAppRatingService = AppTemplate.Services.Rating.IAppRatingService;`.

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

   - In each `Resources.resw`, replace `RateAppTitle`, `RateAppMessage` and, if it's there, `RateAppConfirm` with
     `RateApp` ("Rate this app", "Ohodnotit aplikaci") and `RateAppDescription` ("Write a review in the store",
     "Napište recenzi v obchodě").

6. With the tests feature, give the view models their new parameter in the tests you already have. They don't compile
   without it.

   - `tests/AppTemplate.Core.Tests/ViewModels/WindowShellViewModelTests.cs`, if you took the template's moment. Before:

     ```csharp
     public WindowShellViewModelTests() => _shell = new(new FakeNavigationService(), _localizer);
     ```

     After, with `using AppTemplate.Services.Rating;` and `using Moq;`:

     ```csharp
     public WindowShellViewModelTests() => _shell = new(new FakeNavigationService(), Mock.Of<IAppRatingService>(), _localizer);
     ```

   - `SettingsViewModelLogsTests.cs` in the same folder, and any other test that creates a `SettingsViewModel`. Before:

     ```csharp
     new RepositoryLinks(null));
     ```

     After, with `using IAppRatingService = AppTemplate.Services.Rating.IAppRatingService;`:

     ```csharp
     Mock.Of<IAppRatingService>(),
     new RepositoryLinks(null));
     ```

7. Put your store ids into `src/AppTemplate/appsettings.json`. A patch can't know them:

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
