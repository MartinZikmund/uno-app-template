# App rating

You want more ratings in the stores. The app has two ways to get them, and they aren't interchangeable:

- **The store's own prompt.** The app asks once at a quiet moment. The store decides whether anything appears.
- **Rate this app** in Settings. It opens the app's page in the store, so it always does something.

## Set the store ids

Both are in `src/AppTemplate/appsettings.json`:

```json
"AppConfig": {
  "AppStoreId": "1234567890",
  "MicrosoftStoreId": "9ABCDEFGH123"
}
```

| Setting | Where to find it |
|---|---|
| `AppStoreId` | App Store Connect → your app → **App Information** → **Apple ID**. Digits only. |
| `MicrosoftStoreId` | Partner Center → your app → **Product identity** → **Store ID**. 12 characters. |

Google Play needs no id: the package name is enough. While an id is empty or isn't valid, **Rate this app** stays hidden
on that platform. The prompt doesn't use the ids.

## What each platform shows

| Platform | Prompt | Rate this app |
|---|---|---|
| Windows (WinAppSDK) | Copies installed from the Microsoft Store | With `MicrosoftStoreId` |
| Android | Copies installed from Google Play | Copies installed from Google Play |
| iOS | Copies from the App Store, and debug builds | With `AppStoreId` |
| macOS (Desktop) | No | Copies from the Mac App Store, with `AppStoreId` |
| Windows and Linux (Desktop), web, tvOS | No | No |

The Desktop head has no prompt on the Mac App Store because Uno doesn't offer one there.

On Android the prompt comes from Google's review library, which sends the rating to Google Play. Google explains
[what that means for the Data safety form](https://developer.android.com/guide/playcore/in-app-review#data-safety).

## When the app asks

`AppRatingService` asks when all of this is true:

- it's at least the fifth launch,
- the app hasn't asked before, and the user hasn't opened the review page from Settings,
- the store can show a prompt in this copy,
- the window is visible. If the user has just minimized the app, or left it on a phone, it asks another time.

If Google Play or the Microsoft Store reports an error, for example because the device is offline, the app asks again
the next time it runs. Apple doesn't report anything.

The template can't know what counts as success in your app, so it uses a moment every app has: the user comes back to
the main page from another page and stays there for two seconds. That's never during startup.
<!--#if (tabsShell)-->
Going back to a [tab](./document-tabs.md) with the main page counts too, but a new tab and the next one after closing a tab don't.
<!--#endif-->

**Replace it with a better moment**, such as a finished workout, an exported file or a completed list. Call the service
there, and remove `AskForRatingOnReturnAsync` from `WindowShellViewModel`:

```csharp
await _rating.TryPromptForRatingAsync();
```

Call it on the UI thread, as often as that moment comes. It does nothing until it's time, asks at most once in each run
of the app, stops once the store accepted the request, and never throws.
<!--#if (explorerShell)-->

This app starts in the folders, so many people never open the main page. `AskForRatingAsync` in `ExplorerViewModel` therefore
does the same when the user comes back to the top folder. If you have a better moment, remove that too.
<!--#endif-->
<!--#if (mailShell)-->

This app starts in a list, so many people never open the main page. `AskForRatingAsync` in `ListsViewModel` therefore does the
same when the user comes back to a list, by closing an item or from another section. If you have a better moment, remove that
too.
<!--#endif-->
<!--#if (tilesShell)-->

In this app, the main page is the one with the tiles.
<!--#endif-->

## What the stores don't allow

- **No dialog of your own first.** Apple
  [disallows custom review prompts](https://developer.apple.com/app-store/review/guidelines/#5.6.1), and Google
  [doesn't want any question](https://developer.android.com/guide/playcore/in-app-review#when-to-request) before its
  card, not even "Do you like the app?".
- **No button that calls the prompt.** The stores limit how often it appears (Apple: three times a year), so the button
  would often do nothing. [Apple](https://developer.apple.com/documentation/storekit/requestreviewaction) and
  [Google](https://developer.android.com/guide/playcore/in-app-review#quotas) both say to open the store page instead.
- **No reading the answer.** Apple and Google don't tell the app whether the user rated, or whether they saw anything.

## Testing it

- **iOS**: a debug build always shows the prompt. TestFlight
  [never does](https://developer.apple.com/documentation/storekit/requestreviewaction), so the app doesn't ask there
  and testers still get the prompt in the App Store version.
- **Android**: install the app from an internal test track, with an account that hasn't reviewed it. A copy from your
  computer isn't from Google Play, so it gets neither the prompt nor the link.
- **Windows**: install the app from the Microsoft Store. A package you built or downloaded elsewhere is never asked.
- **Clear preferences** in Settings (debug builds) resets the launch count and lets the app ask again.

## Where it lives

- `AppRatingService` (Core) decides when to ask. `StoreReviewPage` (Core) builds the links and rejects bad ids.
- `StoreReview` (head) talks to the store. The Google Play part is in `StoreReview.Android.cs`.
- The card is `RateAppCard` in `SettingsView.xaml`. Strings are in both `Resources.resw` files.
