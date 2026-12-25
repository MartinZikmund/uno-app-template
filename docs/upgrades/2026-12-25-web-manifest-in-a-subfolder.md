---
title: Let the installed web app work in a subfolder
impact: optional
features: []
platforms: [wasm]
---

## Why

`manifest.webmanifest` told browsers to open `/index.html` at the root of the domain. When the app is published in a
subfolder, such as `https://<user>.github.io/<repository>/`, the app works in the browser, but once installed it opens
a page outside the app, usually a 404. The addresses are now relative to the manifest, which suits both places.

## Who is affected

Apps with the WebAssembly head that are published in a subfolder. At the root of a domain the browser reads the same
addresses as before, so nothing changes for people who already installed the app, and you can take this at any time.

Skip this if your `start_url` isn't `/index.html`. Browsers recognise an installed app by that address, so changing one
that works turns the next version into a second app.

## Steps

1. In `src/AppTemplate/Platforms/WebAssembly/manifest.webmanifest`, change these two values:

   ```json
   "start_url": "/index.html",
   "scope": "/"
   ```

   to:

   ```json
   "start_url": "./index.html",
   "scope": "./"
   ```

   Use `./index.html`, not just `./`. For an app at the root, `./` is a different address, and so a second app. Don't add
   an `id` either: it ignores the folder, so two apps in different folders of one domain would count as the same app.

2. If the app is published in a subfolder, check that the publish command sets the base path:

   ```bash
   dotnet publish src/AppTemplate/AppTemplate.csproj -c Release -f net11.0-browserwasm -p:WasmShellWebAppBasePath=./
   ```

   See [Hosting in a subfolder](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/deployment.md#hosting-in-a-subfolder).

No patch can repair a copy that somebody already installed from a subfolder. It has to be removed and installed again.

## Verify

Open the published site in Chrome or Edge, then DevTools > Application > Manifest. **Start URL** has to be your app's own
address followed by `index.html`, and opening it has to start the app.
