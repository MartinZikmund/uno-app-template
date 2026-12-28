---
title: Keep signing keys out of git
impact: recommended
features: []
platforms: []
---

## Why

Publishing an app means having keys at hand: `upload.keystore`, `dist.p12`, `AuthKey_*.p8` and others. `.gitignore`
missed most of them, so one `git add .` in the wrong moment is enough to publish a key with the next push.

## Who is affected

Every app, public ones most of all.

## Steps

1. Add this to `.gitignore`. It replaces `fastlane/.env`, `fastlane/google-play-key.json` and `fastlane/AuthKey_*.p8`, if
   you have those lines:

   ```gitignore
   # Signing keys and other secrets from publishing the app. Keep them in a password manager, not here.
   # If such a file is no secret and belongs here, add an exception below, such as: !debug.keystore
   *.keystore
   *.jks
   *.p12
   *.p8
   *.key
   *.pem
   *.mobileprovision
   *.provisionprofile
   google-play-key.json
   .env
   ```

   `*.pfx` was already covered. Add it if your `.gitignore` doesn't have it.

2. **Look for keys that are already in git.** `.gitignore` does nothing for those, and a file you deleted later is still
   in the history. Fetch first, then list every such file that any branch or tag ever had:

   ```bash
   git fetch --all --tags
   git log --all --format='%h %as %s' --name-only -- '*.keystore' '*.jks' '*.p12' '*.pfx' '*.p8' '*.key' '*.pem' '*.mobileprovision' '*.provisionprofile' '*google-play-key.json' '.env' '*/.env'
   ```

   The JSON key of a Google service account can have any name. This finds the commits that added or removed one:

   ```bash
   git log --all --format='%h %as %s' --name-only -G private_key_id -- '*.json'
   ```

   No output means there's nothing to do. A provisioning profile holds no key, and neither does a public certificate in a
   `.pem` file.

3. **Replace every key that was ever public,** even one with a password. A patch can't do this. Deleting the
   file or rewriting the history isn't enough, because [clones, forks and GitHub's cached pages keep it](https://docs.github.com/en/authentication/keeping-your-account-and-data-secure/removing-sensitive-data-from-a-repository).

   - **Android upload key:** [request an upload key reset](https://support.google.com/googleplay/android-developer/answer/9842756)
     in Play Console, for every app that uses the key.
   - **Apple certificate (`.p12`):** [revoke it](https://developer.apple.com/help/account/certificates/revoke-a-certificate)
     and create a new one. Apps in the App Store
     [aren't affected](https://developer.apple.com/support/certificates/), but the provisioning profiles made with it have
     to be made again.
   - **App Store Connect key (`.p8`):** [revoke it](https://developer.apple.com/help/app-store-connect/get-started/app-store-connect-api/)
     and generate a new one.
   - **Google service account key:** [create a new key and delete the old one](https://docs.cloud.google.com/iam/docs/keys-create-delete).
   - **Anything else,** such as a token in `.env`: revoke it where you created it.

   Then update the GitHub secrets that held the old key.

4. If a key is still in the repository, take it out with `git rm --cached <file>` and commit. That leaves your own copy
   in the folder.

## Verify

This prints a line for each of the six names. The files don't have to exist:

```bash
git check-ignore -v upload.keystore dist.p12 MacInstaller.p12 AuthKey_X.p8 AppStore.provisionprofile .env
```

`git ls-files -ci --exclude-standard` lists files that are in git although a rule ignores them. It should print nothing.
