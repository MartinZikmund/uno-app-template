---
title: Keep the certificate owner's name out of the build log, and sign without a team id
impact: recommended
features: []
platforms: [ios, tvos, desktop]
---

## Why

**Signed Apple builds wrote your name into the log.** The build prints
`Code Signing Key: "Apple Distribution: Example Person (TEAMID1234)"` and the name of the provisioning profile, and the Mac App
Store build lists its certificates the same way. GitHub only hides the exact text of a secret, and these names are inside the
files. Anyone can read the logs of a public repository. The step that checks the signing files now also hides the owner, the
team id and the profile's name from the rest of the job.

**`APPLE_TEAM_ID` was required, but nothing used it.** The build takes the team from the provisioning profile. Without the
secret, an app that could sign got a simulator build instead.

## Who is affected

Apps that sign iOS, tvOS or Mac App Store builds on CI. Skip this if the app has none of `.github/workflows/_build-ios.yml`,
`_build-tvos.yml` and `_build-macos.yml`.

This builds on
[2026-12-28-apple-signing-check-and-simulator-start](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-28-apple-signing-check-and-simulator-start.md)
and
[2026-12-29-apple-signing-names](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-29-apple-signing-names.md),
so do those first.

Signed builds keep working with the secrets you have.

## Steps

1. Copy
   [`signing_check.py`](https://github.com/MartinZikmund/uno-app-template/blob/main/.github/scripts/signing_check.py) and
   [`test_signing_check.py`](https://github.com/MartinZikmund/uno-app-template/blob/main/.github/scripts/test_signing_check.py)
   into `.github/scripts/`.

2. In `_build-ios.yml`, `_build-tvos.yml` and `_build-macos.yml`, make sure that `Check the signing files` comes before the step
   that imports the certificate, as it does in the template. GitHub only hides a name in the lines that follow.

   If your app signs in another job too, for example a Mac app that people download from your website, add this step there,
   before the certificate is imported. The full check would reject a Developer ID certificate's profile, so this only hides
   the names:

   ```yaml
         - name: Hide the names in the signing files
           env:
             P12_BASE64: ${{ secrets.YOUR_P12_BASE64 }}
             P12_PASSWORD: ${{ secrets.YOUR_P12_PASSWORD }}
           run: python3 .github/scripts/signing_check.py --only-hide-names --bundle-id dev.example.app
   ```

   With your bundle id, a profile that's called like the app stays readable. That matters because GitHub empties a job output
   with a hidden name in it, such as `Example.dmg`. If the certificate's owner is called like the app, use an artifact instead.

   Add `PROFILE_BASE64` if the app has a provisioning profile, and `INSTALLER_P12_BASE64` if a second `.p12` with the same
   password signs an installer. A file that's empty or can't be read stops the job. So if the job also runs without the
   secrets, give the step the same `if:` as the import.

   If that job calls `security set-key-partition-list`, end the line with `> /dev/null`: it prints the names of your keys, and
   a letter such as `ž` as a code that GitHub doesn't recognise.

3. Take the team id out of all four workflows **in the same commit**. A workflow that still passes the secret to one that no
   longer knows it doesn't start at all.

   In `_build-ios.yml` and `_build-tvos.yml`:

   ```diff
          APPLE_CODESIGN_KEY:                { required: false }
   -      APPLE_TEAM_ID:                     { required: false }
   ```

   ```diff
   -      HAS_SIGNING: ${{ ... && secrets.APPLE_CODESIGN_KEY != '' && secrets.APPLE_TEAM_ID != '' }}
   +      HAS_SIGNING: ${{ ... && secrets.APPLE_CODESIGN_KEY != '' }}
   ```

   ```diff
              CodesignKey: ${{ secrets.APPLE_CODESIGN_KEY }}
   -          CodesignTeamId: ${{ secrets.APPLE_TEAM_ID }}
   ```

   In `build-main.yml` and `release.yml`, for iOS and for tvOS:

   ```diff
          APPLE_CODESIGN_KEY:                ${{ secrets.APPLE_CODESIGN_KEY }}
   -      APPLE_TEAM_ID:                     ${{ secrets.APPLE_TEAM_ID }}
   ```

   Also take it out of the `::notice::` in `_build-ios.yml`. If `git grep CodesignTeamId` finds the property in a target of your
   own, keep the secret and pass it on as before.

4. **A patch can't do this,** because it's on GitHub and not in the code:

   - The logs of earlier signed builds still show the name. If the repository is public and you mind, delete the logs of those
     runs. Each run's page has *Delete all logs* in its menu.
   - `APPLE_TEAM_ID` can stay or go. Keep it as long as you release patches from a `release/v*` branch that still has the old
     workflows. Without it, those only build for the simulator, and nothing reaches TestFlight.

     ```bash
     gh secret delete APPLE_TEAM_ID
     ```
   - If `APPLE_TEAM_ID` was the only signing secret you hadn't set, the next release is signed, and goes to TestFlight if the
     App Store Connect key is set too.

## Verify

- `python3 -m unittest discover -s .github/scripts` passes.
- `git grep -nE "APPLE_TEAM_ID|CodesignTeamId" .github` finds nothing.
- Run **Package (main)** with `only: ios` or `only: tvos`. In the log of the signed build, `Code Signing Key:`,
  `Provisioning Profile:` and `App Id:` show `***` instead of the names. For the Mac App Store, look at the next release: the
  lines with `3rd Party Mac Developer Installer:` do too.
