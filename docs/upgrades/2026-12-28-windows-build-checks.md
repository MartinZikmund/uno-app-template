---
title: Catch a broken or bloated Windows app before it ships
impact: recommended
features: [packaging]
platforms: [windows]
---

## Why

`_build-windows.yml` could stay green while the Windows app was broken or far too big:

- The smoke test started the app and looked at its first page only. Trimmed Release builds that crashed on opening
  Settings, or forgot the chosen theme after a restart, passed it.
- Nothing noticed when trimming stopped, or when a library that `PrunePackageReference` keeps out came back. Either one
  makes the package two to four times larger.

Now the smoke test opens Settings, changes the theme and restarts the app. A second check fails the build when a package
isn't trimmed or holds a pruned library.

## Who is affected

Apps with the Windows head that package it with `.github/workflows/_build-windows.yml`. Do
[the package size note](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-11-09-windows-package-size.md)
first if your app doesn't have `PrunePackageReference` and `TrimMode` yet. Without it these checks fail, and they're right.

## Steps

`mzuno-app upgrade --patch` delivers these, except where you've changed the same lines.

1. Copy these files from the template into your app's `.github/scripts`:
   [`check_windows_bundle.py`](https://github.com/MartinZikmund/uno-app-template/blob/main/.github/scripts/check_windows_bundle.py),
   [`test_check_windows_bundle.py`](https://github.com/MartinZikmund/uno-app-template/blob/main/.github/scripts/test_check_windows_bundle.py) and
   [`smoke_windows.ps1`](https://github.com/MartinZikmund/uno-app-template/blob/main/.github/scripts/smoke_windows.ps1).

2. In `src/AppTemplate/Views/SettingsView.xaml`, give the theme setting an id:

   ```diff
   -<ComboBox ItemsSource="{x:Bind ViewModel.ThemeOptions}" SelectedItem="{x:Bind ViewModel.Theme, Mode=TwoWay}">
   +<ComboBox
   +    AutomationProperties.AutomationId="ThemeComboBox"
   +    ItemsSource="{x:Bind ViewModel.ThemeOptions}"
   +    SelectedItem="{x:Bind ViewModel.Theme, Mode=TwoWay}">
   ```

3. In `.github/workflows/_build-windows.yml`, replace the steps **Verify the produced bundle** and **Smoke launch the
   packaged app** with these three:

   ```yaml
         - name: Verify the produced bundle
           run: python .github/scripts/check_windows_bundle.py "${{ steps.pack.outputs.bundle }}" --version "${{ inputs.version_store4 }}"

         - name: Smoke test the packaged app
           if: inputs.smoke_launch
           shell: pwsh
           timeout-minutes: 10
           run: |
             $manifest = (Get-ChildItem src/AppTemplate/bin -Recurse -Filter AppxManifest.xml |
               Where-Object FullName -match "Release[\\/]$env:TFM[\\/]win-x64[\\/]AppxManifest\.xml$" |
               Select-Object -First 1).FullName
             if (-not $manifest) { throw 'no AppxManifest.xml for win-x64' }
             ./.github/scripts/smoke_windows.ps1 `
               -Layout "src/AppTemplate/bin/Release/$env:TFM/win-x64/publish" `
               -Manifest $manifest `
               -Output "$env:RUNNER_TEMP/smoke"

         - uses: actions/upload-artifact@v7
           if: ${{ !cancelled() && inputs.smoke_launch }}
           with:
             name: ${{ inputs.artifact_name }}-smoke
             path: ${{ runner.temp }}/smoke
             retention-days: 14
             if-no-files-found: ignore
   ```

4. Fit the checks to your app:

   - Pages with lists are where trimmed apps break most often. Give their navigation items an
     `AutomationProperties.AutomationId`, and add them to the smoke test: `-Open 'ItemsNavItem', 'HistoryNavItem'`.
   - No theme setting: add `-ThemeBox ''`. Another way into Settings: add `-SettingsItem` with its id.
   - Your app uses SkiaSharp or Windows ML on Windows: remove those files from `PRUNED_FILES` in
     `check_windows_bundle.py`.

The app's log file is uploaded when the smoke test fails. In a public repository, make sure the app logs no secrets.

## Verify

Run the **Package (main)** workflow by hand with `only: windows`. It publishes nothing. **Verify the produced bundle**
prints a line such as `..._x64.msix: 55.2 MB installed, Microsoft.Windows.SDK.NET.dll 0.8 MB, 7 manifest images` for each
package, and **Smoke test the packaged app** ends with `Done`.

To see it fail, add `-p:PublishTrimmed=false` to the `dotnet publish` command and run it again.
