# Web: the first load

Whoever opens the web app for the first time waits for the whole download. The template leaves out of it what hardly any
app needs, and this page says where to change that.

## Fonts

Uno shows the app once every font in the default font's list has arrived, even if no text uses it. The list of Open Sans has
36 files, and 24 of them are condensed faces. The web app uses its own list without those, with every weight from Light to
ExtraBold, upright and italic:
[`OpenSansWeb.ttf.manifest`](../src/AppTemplate/Platforms/WebAssembly/Fonts/OpenSansWeb.ttf.manifest). `Program.cs` in
`Platforms/WebAssembly` tells Uno to use it.

- **To use condensed text on the web**, add its entries to the list. Copy them from `OpenSans.ttf.manifest` in the
  `Uno.Fonts.OpenSans` package. Without them, `FontStretch="Condensed"` looks like normal text there. If the text has to work
  offline too, remove `OpenSans_*.ttf` from `WasmShellPWAPrecacheExclude` in `AppTemplate.csproj`.
- **To download less**, remove the entries your app doesn't use, at about 80 KB each. A text that asks for a missing weight or
  style gets the closest one in the list, so italic text can turn upright. Check every page afterwards.
- **If your app sets its own default font**, `Program.cs` leaves it alone, and Uno waits for your font instead.

There's a [pull request](https://github.com/unoplatform/uno/pull/24080) for Uno to wait only for the common faces. Once your Uno
version has it, the list isn't needed any more.

## Culture data

.NET downloads culture data for the visitor's language: names, sorting, and date and number formats. It's one `icudt_*.dat` file
of 0.6 to 1.2 MB, about a third of that when compressed, and not every host compresses it.
<!--#if (languagePicker)-->
With the [language picker](./language-picker.md#on-the-web), it's a single `icudt.dat` of 1.6 MB with all languages instead.
<!--#endif-->

<!--#if (packaging)-->
- **Cloudflare** does it only because of the last rule in `_headers`, see [deployment.md](./deployment.md).
<!--#endif-->
- **GitHub Pages** does it on its own.
- **For any other host**, open the browser's developer tools, tick **Disable cache** under **Network**, and reload. If the
  **Size** of the `.dat` file is as large as its **Resource size**, it isn't compressed. The publish output has a `.br` and a
  `.gz` file next to each file, for servers that can send those instead.
