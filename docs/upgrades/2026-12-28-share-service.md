---
title: Make sharing work in the Windows Release app, share text, and copy where there's no share sheet
impact: recommended
features: [share]
platforms: []
---

## Why

Four things about `IShareService` were wrong or missing:

- **It didn't work in the Windows Release app.** The service declared the share sheet's COM interface itself, and trimming
  switches off what that needs. Every share threw `NotSupportedException`, and no share sheet opened. Debug builds aren't
  trimmed, so sharing worked there.
- **It could do nothing, silently.** The desktop app, Apple TV and some browsers have no share sheet. Now the link is
  copied to the clipboard where there is one, and the service returns `Opened`, `Copied` or `Failed`, so you can tell the
  user.
- **It only took links.** `ShareTextAsync` shares plain text.
- **A link was sent twice on Android, iOS and the web.** The service sets the address both as text and as a link. Windows
  treats those as alternatives, but Uno sends both. Now the text is left out there when it's only the link's own address.

The interface also moved to `AppTemplate.Core`, so view models there can use it and its decisions have tests.

## Who is affected

Apps with `src/AppTemplate/Services/ShareService.cs`. If your app ships for Windows and shares anything, don't skip this.
If you already added text sharing or a clipboard fallback of your own, compare before you replace it: step 5 is about that.

## Steps

`mzuno-app upgrade --patch` delivers steps 1 to 3, except where you've changed the same lines. Steps 4 and 5 are yours.

1. Delete `IShareService.cs` and `ShareService.cs` from `src/AppTemplate/Services/`. The new ones have the same names, so the
   app doesn't compile with both.

2. Copy these files from the template, and replace `AppTemplate` with your app's name:

   - [`src/AppTemplate.Core/Services/IShareService.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Services/IShareService.cs)
   - [`src/AppTemplate.Core/Services/ShareResult.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Services/ShareResult.cs)
   - [`src/AppTemplate.Core/Services/ShareService.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Services/ShareService.cs)
   - [`src/AppTemplate.Core/Services/ISharePlatform.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Services/ISharePlatform.cs)
   - [`src/AppTemplate.Core/Services/ShareContent.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Services/ShareContent.cs)
   - [`src/AppTemplate/Services/SharePlatform.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate/Services/SharePlatform.cs)
   - [`tests/AppTemplate.Core.Tests/Services/ShareServiceTests.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/tests/AppTemplate.Core.Tests/Services/ShareServiceTests.cs)
     and [`ShareContentTests.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/tests/AppTemplate.Core.Tests/Services/ShareContentTests.cs),
     if you have the tests project
   - [`docs/sharing.md`](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/sharing.md), and its line in
     `docs/README.md`

3. In `src/AppTemplate/App.xaml.cs`, register the platform part:

   ```diff
   +        services.AddScoped<ISharePlatform, SharePlatform>();
            services.AddScoped<IShareService, ShareService>();
   ```

   If a file doesn't find `IShareService` any more, its namespace is now `AppTemplate.Core.Services`:

   ```diff
   -using AppTemplate.Services;
   +using AppTemplate.Core.Services;
   ```

4. Tell the user when there was no share sheet. `ShareAsync(title, uri)` still takes the same arguments, so your calls
   compile unchanged, but they now return a result. Before:

   ```csharp
   await _shareService.ShareAsync(Title, Url);
   ```

   After, with your own strings and your own way to show a message, such as an `InfoBar`:

   ```csharp
   ShareMessage = await _shareService.ShareAsync(Title, Url) switch
   {
       ShareResult.Copied => _localizer["ShareCopied"],
       ShareResult.Failed => _localizer["ShareFailed"],
       _ => null,
   };
   ```

   Fakes of `IShareService` in your tests need the new return type and `ShareTextAsync`.

5. If your service shares anything else, such as a file or an image, keep that code and change only how it opens the share
   sheet on Windows. Delete `IDataTransferManagerInterop`, `_dtmIid` and every `[ComImport]` interface like them. Before:

   ```csharp
   var interop = DataTransferManager.As<IDataTransferManagerInterop>();
   var result = interop.GetForWindow(hwnd, _dtmIid);
   var dtm = WinRT.MarshalInterface<DataTransferManager>.FromAbi(result);
   // ...
   interop.ShowShareUIForWindow(hwnd);
   ```

   After:

   ```csharp
   var dtm = DataTransferManagerInterop.GetForWindow(hwnd);
   // ...
   DataTransferManagerInterop.ShowShareUIForWindow(hwnd);
   ```

   Where your code calls both `SetText` and `SetWebLink`, take over the `#if HAS_UNO` condition from `SharePlatform.cs`.

## Verify

```bash
dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj
dotnet build src/AppTemplate/AppTemplate.csproj -f net11.0-desktop
```

Share something in the desktop app: the text is on the clipboard and the app says so. For Windows, publish a Release build,
because Debug never had the problem, and share from it: the share sheet opens.
