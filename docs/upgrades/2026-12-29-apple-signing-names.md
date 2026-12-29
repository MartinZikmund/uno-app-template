---
title: Allow a comma in signing names and passwords, and sign without the provisioning profile's name
impact: recommended
features: []
platforms: [android, ios, tvos, desktop]
---

## Why

**A comma broke a signed build and put a part of the secret into the log.** The certificate's name and the Android passwords
went to MSBuild as `-p:` options, and MSBuild cuts those at a comma or a semicolon. With
`Apple Distribution: Example, Inc. (TEAMID)`, the build stopped with `MSB1006: Property is not valid` and printed
` Inc. (TEAMID)`. GitHub only hides a secret when all of it shows up, and anyone can read the logs of a public repository.
MSBuild now gets them from the environment, where it leaves them alone.

**An app couldn't sign both `main` and its releases.** `main` uses the ad hoc profile for the Dev bundle id, and a release uses
the App Store one. The build looked both up by the name in one variable, so it never found the other one. Now it takes the
profile that the job has just installed, whatever its name is, and nobody has to keep a variable in step with it.

## Who is affected

Apps that sign Android, iOS, tvOS or Mac App Store builds on CI. Skip this if the app has none of
`.github/workflows/_build-android.yml`, `_build-ios.yml`, `_build-tvos.yml` and `build/macos/package-app-store.sh`.

Signed builds keep working with the secrets and variables you have. The one exception is an Android password in quotes, see
the last step.

An app that has every signing secret but not the variable with the profile's name got a simulator build so far. It now gets a
signed one, and its releases go to TestFlight if the App Store Connect key is set too.

## Steps

1. Look for these properties in the project. A `-p:` option won over them, but the environment doesn't, so the build would sign
   with the project's key, or stop with `No valid iOS code signing keys found in keychain`:

   ```bash
   git grep -nE "<(CodesignKey|CodesignTeamId|PackageSigningKey|AndroidSigning(KeyAlias|KeyPass|StorePass))[ >]" -- "*.csproj" "*.props" "*.targets"
   ```

   The template has none. Delete those you find, or let them only fill a gap:
   `<CodesignKey Condition="'$(CodesignKey)' == ''">Apple Development</CodesignKey>`.

2. In `_build-ios.yml` and `_build-tvos.yml`, move the key and the team id into the environment of the step:

   ```diff
   +      # MSBuild reads the environment as properties. It would cut a -p: option at the comma in "Example, Inc." and print
   +      # the rest into the log.
          - name: Build signed .ipa (device)
            if: env.HAS_SIGNING == 'true'
   +        env:
   +          CodesignKey: ${{ secrets.APPLE_CODESIGN_KEY }}
   +          CodesignTeamId: ${{ secrets.APPLE_TEAM_ID }}
            run: |
              dotnet publish "$PROJECT_FILE" -c Release -f "$TFM" -r ios-arm64 \
                ...
   -            -p:CodesignKey="${{ secrets.APPLE_CODESIGN_KEY }}" \
   -            -p:CodesignTeamId="${{ secrets.APPLE_TEAM_ID }}" \
   ```

   Only this step may have them, not the whole job, because the simulator build has to do without a certificate.

3. In the same two files, stop using the variable. The build finds a profile by its file name too, without the extension, so
   use the name that `Install provisioning profile` saves it as. If your app passes a UUID or an `Automatic` value, replace
   that as well:

   ```diff
   -      HAS_SIGNING: ${{ ... && secrets.APPLE_TEAM_ID != '' && vars.APPLE_PROVISIONING_PROFILE_NAME != '' }}
   +      HAS_SIGNING: ${{ ... && secrets.APPLE_TEAM_ID != '' }}
   ```

   ```diff
              PROFILE_BASE64: ${{ secrets.APPLE_PROVISIONING_PROFILE_BASE64 }}
   -          PROFILE_NAME: ${{ vars.APPLE_PROVISIONING_PROFILE_NAME }}
   ```

   ```diff
   -            -p:CodesignProvision="${{ vars.APPLE_PROVISIONING_PROFILE_NAME }}"
   +            -p:CodesignProvision=build
   ```

   In `_build-tvos.yml`, the variable is `APPLE_TVOS_PROVISIONING_PROFILE_NAME` and the file is `build-tvos`. Also take the
   variable out of the `::notice::` in `_build-ios.yml`.

4. In `_build-android.yml`, move the alias and the passwords into the environment too. The line above the removed ones must
   no longer end in a backslash:

   ```diff
          - name: Publish AAB (signed)
            if: env.HAS_KEYSTORE == 'true'
   +        env:
   +          AndroidSigningKeyAlias: ${{ secrets.ANDROID_KEY_ALIAS }}
   +          AndroidSigningKeyPass: ${{ secrets.ANDROID_KEY_PASSWORD }}
   +          AndroidSigningStorePass: ${{ secrets.ANDROID_STORE_PASSWORD }}
            run: |
              dotnet publish "$PROJECT_FILE" -c Release -f "$TFM" \
                ...
   -            -p:AndroidSigningKeyStore="$RUNNER_TEMP/upload.keystore" \
   -            -p:AndroidSigningKeyAlias='${{ secrets.ANDROID_KEY_ALIAS }}' \
   -            -p:AndroidSigningKeyPass='${{ secrets.ANDROID_KEY_PASSWORD }}' \
   -            -p:AndroidSigningStorePass='${{ secrets.ANDROID_STORE_PASSWORD }}'
   +            -p:AndroidSigningKeyStore="$RUNNER_TEMP/upload.keystore"
   ```

5. In `build/macos/package-app-store.sh`:

   ```diff
   -dotnet msbuild "$PROJECT" -t:UnoSignAppBundle "${UNO_TARGET[@]}" \
   -  "-p:AppBundlePath=$APP" "-p:CodesignKey=$CODESIGN_KEY" "-p:UnoMacOSEntitlements=$ENTITLEMENTS"
   +CodesignKey="$CODESIGN_KEY" dotnet msbuild "$PROJECT" -t:UnoSignAppBundle "${UNO_TARGET[@]}" \
   +  "-p:AppBundlePath=$APP" "-p:UnoMacOSEntitlements=$ENTITLEMENTS"

   -dotnet msbuild "$PROJECT" -t:UnoPackageAppBundle "${UNO_TARGET[@]}" \
   -  "-p:AppBundlePath=$APP" "-p:PackageSigningKey=$INSTALLER_KEY"
   +PackageSigningKey="$INSTALLER_KEY" dotnet msbuild "$PROJECT" -t:UnoPackageAppBundle "${UNO_TARGET[@]}" \
   +  "-p:AppBundlePath=$APP"
   ```

6. Copy
   [`signing_check.py`](https://github.com/MartinZikmund/uno-app-template/blob/main/.github/scripts/signing_check.py) and
   [`test_signing_check.py`](https://github.com/MartinZikmund/uno-app-template/blob/main/.github/scripts/test_signing_check.py)
   into `.github/scripts/`. The check no longer rejects a comma in the key, and no longer asks for the profile's name.

7. **A patch can't do this,** because it's in the settings of your repository. Nothing here is urgent except the first point:

   - A build that failed with `MSB1006` has a part of a secret in its log. Delete the logs of that run. If it was an Android
     password, change it too.
   - `%2C` instead of a comma still works. But the build prints the name with a comma, and GitHub doesn't recognise the secret
     in that. Set `APPLE_CODESIGN_KEY` again with the comma, and the log hides it.
   - An Android password or alias that you put into quotes for its comma, as in `"pass,word"`, has to be set again without
     them. MSBuild used to remove them.
   - Two variables aren't used anymore and can be deleted:

     ```bash
     gh variable delete APPLE_PROVISIONING_PROFILE_NAME
     gh variable delete APPLE_TVOS_PROVISIONING_PROFILE_NAME
     ```

     Keep them as long as you release patches from a `release/v*` branch that still has the old workflows. Without the
     variable, those only build for the simulator, and nothing reaches TestFlight.
   - No secret can be deleted. If you left out `APPLE_ADHOC_PROVISIONING_PROFILE_BASE64` because it broke the release, you can
     set it now, and `main` gets signed builds for your test devices.

## Verify

- `python3 -m unittest discover -s .github/scripts` passes.
- `git grep -nE -- "-p:[A-Za-z]+=.*(secrets|vars)\." .github/workflows` finds nothing.
- Run **Package (main)** with `only: android,ios`, or the platforms your app has. The signed builds pass. For iOS and tvOS,
  the log says `Provisioning Profile:` with the name of the ad hoc profile.
