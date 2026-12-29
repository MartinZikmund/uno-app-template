---
title: Allow a comma in signing names and passwords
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

## Who is affected

Apps that sign Android, iOS, tvOS or Mac App Store builds on CI. Skip this if the app has none of
`.github/workflows/_build-android.yml`, `_build-ios.yml`, `_build-tvos.yml` and `build/macos/package-app-store.sh`.

Your secrets can stay as they are, with one exception in the last step.

## Steps

1. Look for these properties in the project. A `-p:` option won over them, but the environment doesn't:

   ```bash
   git grep -nE "<(CodesignKey|CodesignTeamId|PackageSigningKey|AndroidSigning(KeyAlias|KeyPass|StorePass))>" -- "*.csproj" "*.props" "*.targets"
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

3. In `_build-android.yml`, do the same. The line above the removed ones must no longer end in a backslash:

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

4. In `build/macos/package-app-store.sh`:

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

5. Copy
   [`signing_check.py`](https://github.com/MartinZikmund/uno-app-template/blob/main/.github/scripts/signing_check.py) and
   [`test_signing_check.py`](https://github.com/MartinZikmund/uno-app-template/blob/main/.github/scripts/test_signing_check.py)
   into `.github/scripts/`. The check no longer rejects a comma in the key.

6. **A patch can't do this,** because it's about your repository's secrets. Most apps have nothing to do here:

   - A build that failed with `MSB1006` has a part of a secret in its log. Delete the logs of that run. If it was an Android
     password, change it too.
   - `%2C` instead of a comma still works. But the build prints the name with a comma, and GitHub doesn't recognise the secret
     in that. Set `APPLE_CODESIGN_KEY` again with the comma, and the log hides it.
   - An Android password or alias that you put into quotes for its comma, as in `"pass,word"`, has to be set again without
     them. MSBuild used to remove them.

## Verify

- `python3 -m unittest discover -s .github/scripts` passes.
- `git grep -nE -- "-p:[A-Za-z]+=.*secrets\." .github/workflows` finds nothing.
- Run **Package (main)** with `only: android,ios`, or the platforms your app has. The signed builds pass.
