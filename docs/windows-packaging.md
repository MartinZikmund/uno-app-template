# Windows packaging

How the WinAppSDK head becomes an MSIX, and how that MSIX reaches the Microsoft Store.

## The tool: `winapp` CLI

Packaging uses the [**Windows App CLI**](https://learn.microsoft.com/en-us/windows/apps/dev-tools/winapp-cli/)
(`winapp`), Microsoft's current first-party tool for Windows app packaging, signing and
Store submission. It replaces the older arrangement of
`msbuild /p:GenerateAppxPackageOnBuild=true` in a three-architecture matrix plus a
third-party bundler action.

WinAppSDK 2.x itself ships no bundling targets. Since Uno.Sdk 7 the standalone
`Microsoft.Windows.SDK.BuildTools.MSIX` package is restored transitively, so `_CreateBundle` and
`_CreateAppStoreContainerForUAP` are imported, but this pipeline has not been moved onto them: `winapp`
already produces the bundle from the per-architecture publish layouts, and it needs no MSBuild
packaging pass per architecture.

Pin the CLI version (`microsoft/setup-WinAppCli@v0.2` with `version: 'v0.8.0'`): winapp is
a 0.x preview and bundling only appeared in 0.3.2.

```powershell
winapp package ./publish/x64 ./publish/arm64 `
  --manifest <final AppxManifest.xml> `
  --exe AppTemplate.exe `
  --output AppTemplate_<version>.msixbundle
```

One command consumes the per-architecture publish layouts and emits a multi-architecture
`.msixbundle`. `winapp` detects each folder's architecture from its executable's PE header,
generates the PRI and block map, and — for Dev builds — can create and apply a self-signed
certificate in the same call.

Other `winapp` commands the pipeline uses:

| Command | Used for |
|---|---|
| `winapp package` | build the multi-architecture `.msixbundle` |
| `winapp cert generate` | Dev signing certificate, publisher auto-inferred from the manifest |
| `winapp sign` | apply that certificate to the Dev bundle |
| `winapp run`, `winapp ui`, `winapp unregister` | the [smoke test](#the-smoke-test) on `main` builds |

Store submission does **not** go through `winapp store`. It uses
`microsoft/microsoft-store-apppublisher@v1.4` plus the `msstore` CLI directly, so the action
version is pinned and Dependabot can see it. `winapp store` is a passthrough that downloads
the same CLI, and `winapp tool <sdk-tool>` is available if you ever need `makeappx` /
`signtool` / `makepri` with auto-provisioned Build Tools.

### What `winapp package` does not do

It emits no `.appxsym` symbol archive and no `.msixupload` — and neither is needed. The
Store submits the **bare unsigned `.msixbundle`**:

- Partner Center's accepted-format list includes `.msixbundle`. The "always upload a
  `.msixupload`" advice on that page is scoped to *UWP* apps.
- Microsoft's own WinUI Gallery Store pipeline submits a bare `.msixbundle`.
- The Store Developer CLI accepts it: its `PackageFilesExtensionInclude` is
  `[".msix", ".msixbundle", ".msixupload"]`.

MakeAppx's own documentation states it "does not create an app package upload file". The MSBuild target
that does (`_CreateAppStoreContainerForUAP`) lives in `Microsoft.Windows.SDK.BuildTools.MSIX`; this
pipeline does not call it.

The one thing given up is Partner Center crash symbolication. If you want it back,
If you want it back, produce a per-architecture `.appxsym` and zip it together with the bundle into
a `.msixupload`. That has not been tried on WinAppSDK 2.x.

### What the workflow checks in the bundle

A green build does not mean an installable package, or a small one. `.github/scripts/check_windows_bundle.py` opens
every `.msix` in the finished bundle, on every channel, and fails when:

- it isn't trimmed. Trimming can stop without any error, for example when a restore runs without `-p:Platform` and never
  picks up the publish profile. The app still works, at three times the size. The check looks at
  `Microsoft.Windows.SDK.NET.dll`, which has about 1 MB in a trimmed package and 60 MB in an untrimmed one.
- a library that `PrunePackageReference` should keep out is back, such as `libSkiaSharp.dll` or `onnxruntime.dll`. If your
  app starts to use one, remove its `PrunePackageReference` lines and take the file out of `PRUNED_FILES` in the script.
- it has no `Microsoft.WindowsAppRuntime` dependency. Such a package installs and then dies at startup with
  `REGDB_E_CLASSNOTREG`. `winapp package` adds the dependency only when it runs from the project folder, which is
  why the workflow hands it MSBuild's final `AppxManifest.xml` instead.
- its manifest names an image the package does not hold. Partner Center rejects that on upload. This happened with
  the splash screen: Uno.Resizetizer gives the splash images to MSBuild's MSIX packaging only, so a publish folder
  has none ([uno.resizetizer#433](https://github.com/unoplatform/uno.resizetizer/issues/433)).
  `IncludeUnoSplashScreenInPublish` in `src/Directory.Build.targets` adds them until that fix ships.

It also prints each package's installed size, and checks the bundle's version. To run it on a bundle you have:

```powershell
python .github/scripts/check_windows_bundle.py AppTemplate_1.2.3.msixbundle --version 1.2.3.0
```

### The smoke test

[Trimming](#what-trimming-needs-from-your-code) can leave an app that starts fine and breaks on the first list it shows or
the first setting it saves. So on `main`, after packaging, `.github/scripts/smoke_windows.ps1` runs the x64 folder that
went into the bundle. It opens Settings, picks another theme, restarts the app and checks that the theme was kept. After
each step it checks that the app is still running and has logged no error.

Then it leaves one file out of a copy of the app and checks that this copy [says it can't start](./startup-failure.md) and
ends when the message is closed.

When it fails, the error names the step, and the end of the app's log is below it. The run's `dev-windows-smoke` artifact
has a screenshot, the elements on the screen with their ids and, if the app writes one, its whole log file. On a public
repository anyone with a GitHub account can see them, so don't log secrets.

The test finds things by `AutomationId`, never by their text. **When your app's pages change**, tell the script in the
"Smoke test the packaged app" step of `_build-windows.yml`:

| Parameter | Default | Use it when |
|---|---|---|
| `-Open 'ItemsItem', 'HistoryItem'` | nothing | your app has pages with lists. They are opened before Settings, in this order. The names here are examples |
| `-ThemeBox` | `ThemeComboBox` | the theme setting has another id. `''` skips the theme and the restart |
| `-SettingsItem` | `SettingsItem` | the app opens Settings another way. `''` skips Settings and the theme |
| `-BreakStart` | `Uno.Extensions.Hosting.WinUI.dll` | your app starts without that file. Pass another one it needs. `''` skips the failed start |
| `-IgnoreErrors 'Loading prices failed'` | nothing | your app logs an error that's fine here, such as one about a service that CI can't reach. It's a regular expression |

Every section in the navigation has an id like that: its name in `NavigationSection`, followed by `Item`.

Release builds (`release/v*`) don't run the smoke test: `release.yml` passes `smoke_launch: false`, so that a UI test can't
hold up a release. Most of that code was tested on `main`, but a hotfix made on the release branch was not. Set it to
`true` if you want to test those as well.

To run it on your machine, publish as shown below and then:

```powershell
$bin = 'src/AppTemplate/bin'
$manifest = (Get-ChildItem $bin -Recurse -Filter AppxManifest.xml |
  Where-Object FullName -match 'Release\\net11.0-windows10.0.26100\\win-x64\\AppxManifest.xml$')[0].FullName
./.github/scripts/smoke_windows.ps1 -Layout "$bin/Release/net11.0-windows10.0.26100/win-x64/publish" `
  -Manifest $manifest -Output "$env:TEMP/smoke"
```

It opens the app's window, and removes the app with its settings at the end.
<!--#if (ci)-->

### Starting the app on every pull request

A missing service or XAML resource doesn't fail the build, only the start. So `ci.yml` starts every Release build it makes of
the Windows app, using the same script with `-StartOnly`. That opens the first page and Settings and stops there, because the
rest of the smoke test is about trimming. It adds 20 to 30 seconds.

| It finds | It doesn't find |
|---|---|
| A service that isn't registered | Mistakes on other pages, until you add them with `-Open` |
| A XAML resource or a file that's missing in `App.xaml`, the shell, the first page or Settings | A page that opens but looks wrong |
| An exception while the app starts or opens those pages, also in an `async void` method | What only breaks in the trimmed app, which the smoke test on `main` finds |
| An app that hangs for a minute or ends early | What only breaks on another platform |
| An error in the app's log, if it writes one, until three seconds after Settings opened and while the app closes | An error that's logged later than that, such as after a slow download |
| A crash while the app closes | An exception in the window's `Closed` event, if the app writes no log. The app still ends with code 0 then |

An app that doesn't end after it was asked to close, or has no window to close, gets a warning and doesn't fail the check,
because it may ask whether to save, or stay in the tray.

WinUI ends an app when a page throws while it opens. So when the app still runs and shows its navigation, the first page is
there. It runs on Windows because on the other platforms Uno leaves out a missing resource without saying so.

The parameters above work here too, in the "Start the app" step of `ci.yml`. If it fails, the reason is in the job's output,
and the screenshot and the log are in the run's `start-failure` artifact. An app without a log file often shows only an exit
code such as `0xC000027B`, WinUI's code for an exception that nobody caught. Then start the app from your IDE to see it.

To run it on your machine, for example because `ci.yml` skips pull requests in a private repository:

```powershell
dotnet build src/AppTemplate/AppTemplate.csproj -c Release -f net11.0-windows10.0.26100
$build = 'src/AppTemplate/bin/Release/net11.0-windows10.0.26100'
./.github/scripts/smoke_windows.ps1 -StartOnly -Layout $build -Manifest "$build/AppxManifest.xml" -Output "$env:TEMP/smoke"
```
<!--#endif-->

## Per-architecture publish

```powershell
dotnet publish src/AppTemplate/AppTemplate.csproj `
  -c Release -f net11.0-windows10.0.26100 `
  -r win-arm64 -p:Platform=ARM64 `
  -p:TargetFrameworks=net11.0-windows10.0.26100 `
  -p:GenerateAppxPackageOnBuild=false
```

Two flags are load-bearing and easy to get wrong:

- **`-p:Platform=<x64|ARM64|x86>` is required alongside `-r`.** Without it the build fails
  with `NETSDK1032: The RuntimeIdentifier platform 'win-arm64' and the PlatformTarget 'x64'
  must be compatible`.
- **`-p:TargetFrameworks=<tfm>`** is required alongside `-r` on a multi-targeted Uno project.

Output paths — note that the publish layout does **not** pick up the platform folder, while
`obj/` does:

```
src/AppTemplate/bin/Release/<tfm>/<rid>/publish/                     the layout
src/AppTemplate/bin/[<Platform>/]Release/<tfm>/<rid>/AppxManifest.xml   the final manifest
```

The workflow locates the manifest with a `find` rather than assuming, because the
`<Platform>` segment appears only for some architectures.

That second path is MSBuild's **final** manifest. It carries the real identity and version,
and it is the only one that declares the `Microsoft.WindowsAppRuntime` framework dependency
the package needs (see [Package size](#package-size)). `winapp` does not add that dependency
itself, and it still sets each package's architecture from its executable. Don't pass Uno's
intermediate `obj/…/unoresizetizer/m/Package.appxmanifest`, which lacks it, or the checked-in
`src/AppTemplate/Package.appxmanifest`, a template pinned to `Version="0.0.0.0"`.

## Package size

The x64 publish layout is 47.1 MB (a Release publish with the flags the workflow uses, measured on
Uno.Sdk 7.0.0-dev.179). The same publish with none of the settings below is 405.2 MB.

| Step | Layout |
|---|---|
| Nothing below | 405.2 MB |
| Prune the Windows ML packages (`onnxruntime.dll`, `DirectML.dll`) | 364.7 MB |
| Also prune the SkiaSharp native assets | 121.7 MB |
| Also `WindowsAppSDKSelfContained=false` | 47.0 MB (crashes at launch without the descriptor) |
| Also the `TrimmerRoots.xml` descriptor | 47.1 MB |

- **Framework-dependent Windows App SDK.** Uno.Sdk 7.0.22 still defaults
  `WindowsAppSDKSelfContained` to `true`, which bundles the whole runtime into every architecture's
  package. The app sets it to `false`; the Store installs `Microsoft.WindowsAppRuntime.2` itself. A later
  Uno.Sdk defaults it to `false` for MSIX heads, and the setting can then go.
- **Pruned natives.** `PrunePackageReference` drops packages the app does not use, with no code change:
  the Windows ML packages (an app that adopts Windows ML must remove those two lines), and
  `SkiaSharp.NativeAssets.Win32` / `.WinUI`, whose libraries and PDBs are about 230 MB. Nothing draws with Skia
  on Windows; `MZikmund.Toolkit.WinUI` references `SkiaSharp.Views.WinUI` for its Windows target, which is
  what brings them in.
- **Partial trimming.** The publish profiles turn trimming on; `TrimMode=partial` trims the
  framework but not the app, because full trimming strips what XAML reaches through WinRT
  (markup extensions, converters, `{Binding}` sources). Full trimming still crashes at startup on Uno 7
  (`0xc000027b` in `Microsoft.UI.Xaml.dll`). Reflection-based JSON is still off in
  a trimmed build, so serialize through source-generated metadata
  ([json-aot-serialization.md](./json-aot-serialization.md)).
- **`TrimmerRoots.xml` keeps the `Microsoft.UI.Xaml.Markup` types.** Without it, `TrimMode=partial` removes
  types WinUI needs for markup extensions, and the app crashes at launch (`0xc000027b`,
  `Markup extension could not provide value`). That still happens with the CommunityToolkit 9.0 packages. The
  descriptor costs 0.1 MB. Before you delete it, check that a trimmed Release publish still launches.
- **Drop the Skia prunes** once `MZikmund.Toolkit.WinUI` stops depending on `SkiaSharp.Views.WinUI`; an Uno
  change will not remove those natives.

The workarounds that earlier versions of this repo carried for Uno.WinUI 6 (`DropUnusedSkiaNative`,
`Save/RestoreNuGetUnoWinUIReferences`) are gone: Uno.WinUI 7.1 keeps NuGet's own Windows assemblies, and the
Skia natives are pruned in the project instead.

### What trimming needs from your code

WinUI reaches some of the app's classes and lists through WinRT, where the trimmer can't see them. Debug builds
aren't trimmed, so these mistakes only show in Release:

- **Make converters, markup extensions and template selectors `partial`.** The same goes for any other class that
  implements a WinUI interface. Without it the app can crash as soon as WinUI calls the class. The build fails with
  `CsWinRT1028` when you forget. `src/Directory.Build.targets` turns that check on.
  An incremental build right after the error can pass, because the file isn't compiled again. A clean build, like the
  one in CI, always reports it.
- **`ObservableCollection` needs the second entry in `TrimmerRoots.xml`.** Without it, a list bound with `{x:Bind}`
  crashes the app (`0xc000027b`) and one bound with `{Binding}` stays empty.
- **`AllowUnsafeBlocks` is for generated code.** CsWinRT uses it to prepare the lists you bind with `{x:Bind}` at build
  time instead of through reflection. Without it the build warns with `CsWinRT1030`.

You can ignore `CsWinRT1032`, the warning about collection expressions typed as `IReadOnlyList<T>`. `TrimMode=partial`
leaves the app's own assemblies untouched, so those lists work. With full trimming they can come out empty.

## Signing

| Channel | Signing | Why |
|---|---|---|
| **Prod** (`release/v*`) | **unsigned** | The Microsoft Store re-signs every package with a Microsoft certificate and replaces any existing signature. Signing first is wasted work, and signing with the wrong cert is a rejection. |
| **Dev** (`main`) | self-signed, generated in the job | A fork gets a sideloadable package with **zero secrets**. The `.cer` is published alongside so a tester can trust it once. |

`winapp cert generate` infers the certificate subject from the manifest, so it always
matches `Identity/@Publisher` — the mismatch that otherwise fails signing with
`0x8007000B / publisher name does not match`.

Both `BASE64_ENCODED_WINDOWS_PFX` and `BASE64_ENCODED_WINDOWS_PFX_DEV` are retired.

## Store identity — the part that silently fails

Partner Center requires **three** manifest values to match *Product identity* exactly,
case- and punctuation-sensitively:

| Manifest | Repo variable |
|---|---|
| `Package/Identity/Name` | `WINDOWS_STORE_IDENTITY_NAME` |
| `Package/Identity/Publisher` | `WINDOWS_STORE_PUBLISHER` |
| `Package/Properties/PublisherDisplayName` | `WINDOWS_STORE_PUBLISHER_DISPLAY_NAME` |

These are **not** set through `$(ApplicationId)` / `$(ApplicationPublisher)`, and that is
deliberate:

- `ApplicationId` is shared with the Android `applicationId` and the iOS bundle id.
  Rewriting it to a Store identity name would orphan the Play listing.
- Uno.Resizetizer writes the publisher as `O=$(ApplicationPublisher)` — verified against a
  real build, which produced `Publisher="O=Martin Zikmund"`. There is **no** value of that
  property yielding a bare `CN=…`, so a Store publisher routed through it would arrive as
  `O=CN=<GUID>` and be rejected.
- `PublisherDisplayName` comes from the same property, so overriding it would corrupt the
  display name too.

Instead, `src/Directory.Build.targets` post-processes the *generated* manifest with
`XmlPoke` in the `StampWindowsStoreIdentity` target, after
`UnoGeneratePackageAppxManifest`. Leave all three variables unset and the manifest is
untouched, so a fork builds green with its own identity. Set only some of them and a Prod
build fails, naming the values it got.

Getting a value wrong produces a **green build** and a Partner Center rejection —
*"The name found in the package is not one of your reserved app names"* — on the one
artifact that is expensive to retry. `_build-windows.yml` therefore asserts all three
values in the generated manifest before packaging.

## Versions

`Identity/@Version` is `X.Y.Z.0`. The Store reserves the fourth section and requires it to
be `0`. See [versioning.md](./versioning.md) for how `X.Y.Z` is derived and why it is
monotonic across patches.

## Store submission

`publish-msstore-draft` (automatic) uploads with `--noCommit`, which stages a draft
**without starting certification** — the Microsoft Store equivalent of Play's internal
track. `commit-msstore` (gated on a required reviewer) then commits it at a 10 % rollout.

One-time setup, which the API cannot do for you:

1. Reserve the app name in Partner Center and complete **one** submission by hand,
   end to end, including the age-ratings questionnaire.
2. Register a **Microsoft Entra ID** application, create a client secret, then Partner
   Center → *Account settings → User management → Microsoft Entra applications* → add it
   with the **Manager** role. Missing this step makes every call return 401. A personal
   Microsoft account will not work.
3. Copy the three *Product identity* values into the repo variables above, and the
   12-character Store id into `MS_STORE_PRODUCT_ID`.

The Store Developer CLI currently supports **free products only**. If the app becomes paid,
swap the Store jobs for raw REST against `manage.devcenter.microsoft.com/v1.0`, or
StoreBroker — both drive the identical API.

## Related

<!--#if (packaging)-->
- [release-pipeline.md](./release-pipeline.md) — the workflow map and environments.
- [release-runbook.md](./release-runbook.md) — rollouts, halting, stuck submissions.
<!--#endif-->
- [versioning.md](./versioning.md) — where the version number comes from.
