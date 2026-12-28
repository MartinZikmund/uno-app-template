---
title: Make the first download of the web app 2.3 MB smaller
impact: recommended
features: []
platforms: [wasm]
---

## Why

On a first visit, the web app shows its loading screen until everything has arrived. Two things made that longer than needed:

- Uno waits for every font in the default font's list. For Open Sans that's 36 files, and 24 of them are condensed faces
  that hardly any app uses: 1.9 MB.
- Cloudflare doesn't compress .NET's culture data (`icudt_*.dat`), because it has no content type for it. It sent 0.6 MB instead
  of 0.2 MB to English visitors, and 1.2 MB instead of 0.3 MB to Czech ones.

An app fresh from the template went from 17.9 to 15.6 MB for English visitors, and from 18.5 to 15.8 MB for Czech ones.

## Who is affected

Apps with the WebAssembly head. Skip steps 1 to 3 if your app sets its own default font, or uses `FontStretch` on the web. Skip
step 4 if you don't host on Cloudflare, or if the project has no `_headers` file.

## Steps

1. Copy
   [`OpenSansWeb.ttf.manifest`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate/Platforms/WebAssembly/Fonts/OpenSansWeb.ttf.manifest)
   to `src/AppTemplate/Platforms/WebAssembly/Fonts/`.

2. In `src/AppTemplate/AppTemplate.csproj`, add inside `<Project>`:

   ```xml
   <!-- The web app loads Open Sans without its condensed faces. See docs/web-first-load.md. -->
   <ItemGroup Condition="'$(IsBrowserWasm)' == 'true'">
       <Content Include="Platforms\WebAssembly\Fonts\OpenSansWeb.ttf.manifest" Link="Assets\Fonts\OpenSansWeb.ttf.manifest" />
   </ItemGroup>

   <!-- What the service worker shouldn't fetch in the background either: those faces, and OpenSans.ttf, which holds all
        faces in one file that Uno never reads. -->
   <PropertyGroup Condition="'$(IsBrowserWasm)' == 'true'">
       <WasmShellPWAPrecacheExclude>$(WasmShellPWAPrecacheExclude);OpenSans_*.ttf;OpenSans.ttf</WasmShellPWAPrecacheExclude>
   </PropertyGroup>
   ```

3. In `src/AppTemplate/Platforms/WebAssembly/Program.cs`, add `using Uno.UI;` and replace

   ```csharp
   .App(() => new AppTemplate.App())
   ```

   with

   ```csharp
   .App(() =>
   {
       var app = new AppTemplate.App();

       // Uno shows the app once every font in the default font's list has arrived. Two thirds of Open Sans' list are
       // condensed faces, which this one leaves out. See docs/web-first-load.md.
       if (FeatureConfiguration.Font.DefaultTextFontFamily == "ms-appx:///Uno.Fonts.OpenSans/Fonts/OpenSans.ttf")
       {
           FeatureConfiguration.Font.DefaultTextFontFamily = "ms-appx:///Assets/Fonts/OpenSansWeb.ttf";
       }

       return app;
   })
   ```

   Keep the order: the app's own libraries can set the default font while `App` is created.

4. In `src/AppTemplate/Platforms/WebAssembly/wwwroot/_headers`, add at the end:

   ```text
   # .NET's culture data: names, date and number formats. Cloudflare compresses by content
   # type and gives .dat files none, so this borrows one it compresses.
   /_framework/*.dat
     Content-Type: application/x-protobuf
   ```

   If the app is in a subfolder, start the path with it, as in your other rules.

5. Copy [`docs/web-first-load.md`](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/web-first-load.md), which says
   how to add or remove fonts.

## Verify

Open the deployed app in a private window with the developer tools on **Network**. No `OpenSans_Condensed-*.ttf` or
`OpenSans_SemiCondensed-*.ttf` may be in the list, and the `icudt_*.dat` file has to have a `Content-Encoding` response header.
Light, bold and italic texts have to look as before.
