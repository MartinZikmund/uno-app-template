---
title: Check the Apple signing files before the build, and start the iOS app in a simulator
impact: recommended
features: []
platforms: [ios, tvos, desktop]
---

## Why

- **Bad signing files are found first, in plain words.** The build reports an expired certificate, a `.p12` without its private
  key or a mismatched profile as a key or a profile it can't find. It doesn't notice an ad hoc profile in a release at all, so
  App Store Connect rejects the upload at the end. A small script now checks the files before the build, lists everything that's
  wrong at once, and warns 30 days before a certificate or a profile expires.
- **The iOS app gets started.** The iOS build only compiled the app, so a crash at launch showed up on a device or in App Review.
  It now starts the app in a simulator, as the tvOS build does, and fails when the app quits or leaves a crash report.
- **`MD_APPLE_SDK_ROOT` is gone.** The .NET 11 SDK ignores it and warned about it on every iOS and tvOS build.

## Who is affected

Apps with the release workflows and an iOS or tvOS head, or the Mac App Store package. Skip this if the app has none of
`.github/workflows/_build-ios.yml`, `_build-tvos.yml` and `_build-macos.yml`.

An app without signing secrets keeps building as before, and only gains the simulator start on iOS.

## Steps

1. Copy
   [`signing_check.py`](https://github.com/MartinZikmund/uno-app-template/blob/main/.github/scripts/signing_check.py) and
   [`test_signing_check.py`](https://github.com/MartinZikmund/uno-app-template/blob/main/.github/scripts/test_signing_check.py)
   into `.github/scripts/`. For iOS and tvOS, also copy
   [`start-in-simulator/action.yml`](https://github.com/MartinZikmund/uno-app-template/blob/main/.github/actions/start-in-simulator/action.yml)
   into `.github/actions/start-in-simulator/`.

2. In `.github/workflows/_build-ios.yml`, add this step **before** `Import signing certificate`:

   ```yaml
         # The build reports most problems as a key or a profile it can't find. This says why, and warns before one expires.
         - name: Check the signing files
           if: env.HAS_SIGNING == 'true'
           env:
             P12_BASE64: ${{ secrets.APPLE_DISTRIBUTION_P12_BASE64 }}
             P12_PASSWORD: ${{ secrets.APPLE_P12_PASSWORD }}
             PROFILE_BASE64: ${{ secrets.APPLE_PROVISIONING_PROFILE_BASE64 }}
             PROFILE_NAME: ${{ vars.APPLE_PROVISIONING_PROFILE_NAME }}
             CODESIGN_KEY: ${{ secrets.APPLE_CODESIGN_KEY }}
           run: |
             set -euo pipefail
             bundle_id="$(dotnet msbuild "$PROJECT_FILE" -getProperty:ApplicationId -p:TargetFramework="$TFM" -p:AppChannel=${{ inputs.channel }})"
             python3 .github/scripts/signing_check.py --platform iOS --channel ${{ inputs.channel }} --bundle-id "$bundle_id"
   ```

   The script no longer reads `PROFILE_NAME`. Follow
   [2026-12-29-apple-signing-names](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-29-apple-signing-names.md)
   in the same go. It drops that line, and the build no longer needs the profile's name.

   **Does `Platforms/iOS/Info.plist` have a `CFBundleIdentifier`?** The build prefers it to `ApplicationId`, which is what the
   check compares the profile with. Before you delete the key, compare its value with what this prints:

   ```bash
   dotnet msbuild src/AppTemplate/AppTemplate.csproj -getProperty:ApplicationId -p:TargetFramework=net11.0-ios -p:AppChannel=Prod
   ```

   If they differ, for example because `ApplicationId` is the Android id, deleting the key alone gives the iOS app a new bundle
   id. To the App Store, that's another app, so your users would never get the update. First add this to the `.csproj`, below the
   groups that set `ApplicationId`, with the value from `Info.plist`:

   ```xml
   <PropertyGroup Condition="'$(AppChannel)' == 'Prod' and $(TargetFramework.Contains('-ios'))">
       <ApplicationId>com.example.myapp</ApplicationId>
   </PropertyGroup>
   ```

   Delete the key once the command prints the same value. Dev builds then get the Dev `ApplicationId`, so their ad hoc profile has
   to be for that one.

3. In the same file, build the simulator app for a signed release too, and start it:

   ```diff
   -      - name: Build simulator .app (signing not fully configured)
   -        if: env.HAS_SIGNING != 'true'
   +      # A signed .ipa only starts on a device. TestFlight gets a release right after this job, so a release is built a
   +      # second time, for the simulator. A signed Dev build isn't: main has one on every push, and publishes nothing.
   +      - name: Build simulator .app
   +        if: env.HAS_SIGNING != 'true' || inputs.channel == 'Prod'
            run: |
   -          echo "::notice::...
   +          [ "$HAS_SIGNING" = "true" ] || echo "::notice::...
              dotnet build "$PROJECT_FILE" -c Release -f "$TFM" \
                ...
   -            -p:ApplicationVersion=${{ inputs.version_simple }}
   +            -p:ApplicationVersion=${{ inputs.version_simple }} \
   +            -p:CodesignRequireProvisioningProfile=false
   ```

   Don't leave the last option out. Without it, the build fails as soon as `Platforms/iOS/Entitlements.plist` isn't empty, for
   example because the app gets push notifications, and the release never reaches TestFlight.

   ```diff
          - name: Verify the produced bundle
   +        id: bundle
            run: |
   ```

   ```diff
   +      - name: Start the app in an iPhone simulator
   +        if: env.HAS_SIGNING != 'true' || inputs.channel == 'Prod'
   +        timeout-minutes: 20
   +        uses: ./.github/actions/start-in-simulator
   +        with:
   +          platform: iOS
   +          app-folder: src/AppTemplate/bin/Release/${{ env.TFM }}/iossimulator-arm64
   +          output-folder: ${{ runner.temp }}/stage/launch
   +
   +      # Even when the app crashed: the screenshot, the logs and the app are what you'd debug it with.
          - uses: actions/upload-artifact@v7
   +        if: ${{ !cancelled() && steps.bundle.outcome != 'skipped' }}
   ```

   Together they cost a signed release 12 to 15 more minutes on a Mac. To save them, drop `|| inputs.channel == 'Prod'`
   from both conditions, and the release goes to TestFlight without having been started.

4. In `_build-tvos.yml`, add the step from step 2 with `--platform tvOS`, `APPLE_TVOS_PROVISIONING_PROFILE_BASE64` and
   `APPLE_TVOS_PROVISIONING_PROFILE_NAME`. Then replace `Download tvOS simulator runtime` and `Smoke test in an Apple TV simulator`
   with the `start-in-simulator` step: `platform: tvOS`, `tvossimulator-arm64` and `if: env.HAS_SIGNING != 'true'`. Add
   `-p:CodesignRequireProvisioningProfile=false` to the simulator build, and `-p:ValidateEntitlements=disable` to the unsigned
   device build. Without them, both fail once the app has entitlements.

5. In `_build-macos.yml`, add the
   [step of the same name](https://github.com/MartinZikmund/uno-app-template/blob/main/.github/workflows/_build-macos.yml)
   before `Import signing certificates`.

6. In `.github/actions/select-xcode/action.yml`, delete these lines. Keep them if the app still targets .NET 10:

   ```diff
   -            # The .NET iOS SDK reads MD_APPLE_SDK_ROOT before xcode-select, and runner images set it.
   -            echo "MD_APPLE_SDK_ROOT=$app" >> "$GITHUB_ENV"
   ```

## Verify

- `python3 -m unittest discover -s .github/scripts` passes. It needs `openssl`, but no Mac and no real certificate.
- Run **Package (main)** with `only: ios`. The job starts the app, and the artifact's `launch` folder has a screenshot that shows
  the app's first page.
- To check the files of a release before you make one, run the script on them yourself, as
  [release-pipeline.md](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/release-pipeline.md#apple-signing-files)
  shows. If it finds something, only new files from the Developer portal and updated secrets help, and a patch can't bring those.
