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

A key leaked just now? Start with step 3.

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
   google-play-key-*.json
   .env*
   !.env.example
   .dev.vars*
   !.dev.vars.example
   ```

   `*.pfx` was already covered. Add it if your `.gitignore` doesn't have it.

2. **Look for keys that are already in git.** `.gitignore` does nothing for those, and a deleted file is still in the
   history. In a full clone, fetch everything, pull requests included, and search it:

   ```bash
   cd "$(git rev-parse --show-toplevel)"
   git fetch --all --tags
   git fetch origin '+refs/pull/*/head:refs/remotes/origin/pr/*'
   git --icase-pathspecs log --all --full-history -c --format='%h %as %s' --name-only -- '*.keystore' '*.jks' '*.p12' '*.pfx' '*.p8' '*.key' '*.pem' '*.env' '*.env.*' '*.dev.vars*'
   git --icase-pathspecs log --all --full-history -c --format='%h %as %s' --name-only -G private_key_id -- '*.json'
   ```

   Don't leave out the `cd`: in a subfolder, git searches only that folder. The first search goes by file name, the second
   finds Google service account keys by what's in them. Afterwards, `git fetch --prune origin` removes the pull request
   refs again.

   No output means that no commit of a branch, tag or pull request has such a file. That leaves out keys under other
   names, forks, and commits that only a force push or a deleted branch had. GitHub can still show those.

3. **Replace every key that was ever public,** even one with a password. A patch can't do this. Deleting the file or
   rewriting the history isn't enough, because
   [clones, forks and GitHub's cached pages keep it](https://docs.github.com/en/authentication/keeping-your-account-and-data-secure/removing-sensitive-data-from-a-repository).

   Create the new key, put it everywhere the old one is used, and only then delete the old one. **If the key is public
   right now, delete the old one first:** failing builds or purchases for a while are better than a stranger with your
   key.

   Everywhere means the GitHub secrets of every app that shares the key, and RevenueCat if you use it. There, each app has
   a Google service account key or an In-App Purchase key, and purchases fail without it. A new Google key can take
   [up to 36 hours](https://www.revenuecat.com/docs/service-credentials/creating-play-service-credentials) to work there.

   - **Android upload key:** [request a reset](https://support.google.com/googleplay/android-developer/answer/9842756) in
     Play Console, for every app that uses the key.
   - **Apple certificate (`.p12`):** [revoke it](https://developer.apple.com/help/account/certificates/revoke-a-certificate).
     Its provisioning profiles stop working, so make them again with the new one. Apps in the App Store
     [aren't affected](https://developer.apple.com/support/certificates/).
   - **Apple key (`.p8`):** revoke it in App Store Connect, as an
     [App Store Connect key](https://developer.apple.com/help/app-store-connect/get-started/app-store-connect-api/) or an
     [In-App Purchase key](https://developer.apple.com/help/app-store-connect/configure-in-app-purchase-settings/generate-keys-for-in-app-purchases/).
   - **Google service account key:** [delete it](https://docs.cloud.google.com/iam/docs/keys-create-delete), not the account.
   - **Windows certificate (`.pfx`):** a self-signed one can't be revoked. Stop using it, and remove it from every PC that
     trusts it. The template's current workflow makes a new one for each Dev build and keeps none.
   - **Anything else,** such as a token in `.env`: revoke it where you created it.

4. If a key is still in the repository, take it out with `git rm --cached <file>` and commit. That leaves your own copy
   in the folder.

## Verify

This prints a line for each of the six names. The files don't have to exist:

```bash
git check-ignore -v upload.keystore dist.p12 AuthKey_X.p8 AppStore.provisionprofile google-play-key-revenuecat.json .env.local
```

`git ls-files -ci --exclude-standard :/` lists files that are in git although a rule ignores them. It should print nothing.
