---
title: Let the browser's Back button go back a page in the app
impact: recommended
features: []
platforms: [wasm]
---

## Why

In the web app, the browser's own Back button, Alt+Left and a swipe back on a phone left the app, no matter how many pages there
were to go back to. People lost what they were doing.

Now they go back a page, and leave the app only from its first one. An open dialog or menu closes first, and a page that
refuses to be left stays open.
[browser-back.md](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/browser-back.md) has the details, and what
can't work.

## Who is affected

Every app with the WebAssembly head. If yours sets `AppViewBackButtonVisibility`, Back already works once, but pressing it twice in
a row still leaves the app. Remove that line in step 4.

## Steps

`mzuno-app upgrade --patch` delivers steps 1 to 3, except where you've changed the same lines.

1. Copy these files from the template, and replace `AppTemplate` with your app's name:

   - [`src/AppTemplate.Core/Navigation/BrowserBack.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Navigation/BrowserBack.cs)
   - [`src/AppTemplate/Platforms/WebAssembly/BrowserHistory.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate/Platforms/WebAssembly/BrowserHistory.cs)
   - with the tests feature,
     [`tests/AppTemplate.Core.Tests/Navigation/BrowserBackTests.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/tests/AppTemplate.Core.Tests/Navigation/BrowserBackTests.cs)
   - [`docs/browser-back.md`](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/browser-back.md), and its line in
     `docs/README.md`

2. In `src/AppTemplate/Services/Navigation/NavigationService.cs`, connect the two when the service is created:

   ```diff
   +#if __WASM__
   +    private readonly BrowserBack? _browserBack;
   +#endif

        public NavigationService(IFrameProvider frameProvider)
        {
            _frameProvider = frameProvider;
   +#if __WASM__
   +        if (OperatingSystem.IsBrowser())
   +        {
   +            _browserBack = BrowserHistory.Connect();
   +        }
   +#endif
        }
   ```

   Then add this at the end of `UpdateBackRequestedSubscription`:

   ```csharp
   #if __WASM__

           _browserBack?.Update(Frame.BackStackDepth);
   #endif
   ```

   If your service has no such method, call it after every navigation, after `GoBack`, and after clearing `BackStack`. It also
   needs a handler of `SystemNavigationManager.BackRequested` that goes back, as the template's has.

3. `BrowserHistory` calls JavaScript, which needs this in `src/AppTemplate/AppTemplate.csproj`. An app with the file picker has it
   already:

   ```xml
   <PropertyGroup Condition="'$(IsBrowserWasm)' == 'true'">
       <!-- For [JSImport]. -->
       <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
   </PropertyGroup>
   ```

4. Look for code of your own that uses the browser's history, and remove it, or the two get in each other's way:

   ```bash
   grep -rnE "AppViewBackButtonVisibility|pushState|replaceState|popstate" src --include=*.cs --include=*.js
   ```

   If you removed pages from a frame's `BackStack` yourself, nothing has to change. The browser catches up with the next
   navigation.

## Verify

```bash
dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj
```

Then run the web app, open three pages by clicking, and press the browser's Back button three times without clicking anything in
between. Each press goes back one page, and the fourth one leaves the app.
