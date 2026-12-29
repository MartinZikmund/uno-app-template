---
title: Start the Windows app once on every pull request
impact: recommended
features: [ci]
platforms: [windows]
---

## Why

A missing service, a XAML resource that isn't there or an exception on the first page doesn't fail a build. It shows when
the app starts, and no check on a pull request started it. So an app that didn't start could be merged with every check
green.

`ci.yml` now starts the Windows app it has just built, waits for the first page, opens Settings and closes the app again. It
fails when the app ends early, hangs, shows the message that it can't start, logs an error, or crashes while it closes.

## Who is affected

Apps with the Windows head and `.github/workflows/ci.yml`. It adds 20 to 30 seconds to the Windows build.

In a private repository `ci.yml` runs only when you start it by hand, so there it costs nothing until you do.

## Steps

`mzuno-app upgrade --patch` delivers steps 1 and 2, except where you've changed the same lines.

1. Copy
   [`smoke_windows.ps1`](https://github.com/MartinZikmund/uno-app-template/blob/main/.github/scripts/smoke_windows.ps1)
   to `.github/scripts`, also if your app has an older one. The new one knows `-StartOnly`, prints the end of the app's log
   when something fails, and fails when the app logs an error. The smoke test in `_build-windows.yml` does that from now on
   too.

2. In `.github/workflows/ci.yml`, add these steps at the end of the `build` job, after **Build ${{ matrix.name }}**:

   ```yaml
         - uses: microsoft/setup-WinAppCli@v0.3
           if: matrix.name == 'windows'
           with:
             # Pinned, because winapp is a preview.
             version: 'v0.8.0'

         - name: Start the app
           if: matrix.name == 'windows'
           shell: pwsh
           timeout-minutes: 5
           run: |
             $build = 'src/AppTemplate/bin/Release/${{ matrix.tfm }}'
             ./.github/scripts/smoke_windows.ps1 -StartOnly -Layout $build -Manifest "$build/AppxManifest.xml" -Output "$env:RUNNER_TEMP/smoke"

         # A screenshot, the elements on the screen and the app's log.
         - uses: actions/upload-artifact@v7
           if: failure() && matrix.name == 'windows'
           with:
             name: start-failure
             path: ${{ runner.temp }}/smoke
             retention-days: 14
             if-no-files-found: ignore
   ```

3. Fit it to your app. These go at the end of the line that runs the script:

   - No theme setting with the id `ThemeComboBox`: add `-ThemeBox ''`.
   - Settings opens another way: add `-SettingsItem` with the `AutomationId` of what opens it, or `''` to skip Settings.
   - More pages to open: add `-Open 'ItemsItem', 'HistoryItem'` with the ids of their navigation items.
   - The app logs an error that's fine in CI, such as one about a service it can't reach there: add
     `-IgnoreErrors 'part of the message'`. Add it in `_build-windows.yml` as well.

The end of the app's log is now in the job's output, and the whole file is in an artifact. In a public repository everybody
can see both, so make sure the app logs no secrets.

[windows-packaging.md](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/windows-packaging.md#starting-the-app-on-every-pull-request)
says what the check finds and what it doesn't.

## Verify

Run it on your machine. It opens the app's window, and removes the app with its settings at the end:

```powershell
dotnet build src/AppTemplate/AppTemplate.csproj -c Release -f net11.0-windows10.0.26100 -p:AppChannel=Dev
$build = 'src/AppTemplate/bin/Release/net11.0-windows10.0.26100'
./.github/scripts/smoke_windows.ps1 -StartOnly -Layout $build -Manifest "$build/AppxManifest.xml" -Output "$env:TEMP/smoke"
```

It ends with `Done`. To see it fail, delete a service's line from `RegisterServices`, build and run it again. The error then
names the service.
