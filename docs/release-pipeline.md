# Release pipeline

You want to know what CI does with your code, and where a package ends up. The short
version:

| Branch | What is built | What is published |
|---|---|---|
| PR to `main` | tests, guards, a Release build of four heads | nothing (plus a WASM preview site) |
| PR to `release/**` | tests, guards, a Release build of four heads | nothing |
| `main` | **all six heads, packaged, Dev channel** | **nothing** |
| `release/vX.Y` | all six heads, packaged, Prod channel | test tracks automatically, public stores after approval |

`main` never publishes. That is the whole point of the split: every push to `main`
produces installable artifacts you can download from the run, and no store ever hears
about them.

## The workflows

| File | Trigger | What it does |
|---|---|---|
| `ci.yml` | PR, push to `main` | Unit tests, the `Package.appxmanifest` pin guard, a version sanity check, and a Release build of desktop / wasm / android / windows, and a compile of tvOS. |
| `build-main.yml` | push to `main` | Packages all six heads in the **Dev** channel. Publishes nothing. |
| `release.yml` | push to `release/v**` | Builds all six heads in the **Prod** channel, publishes, tags, and drafts a GitHub Release. |
| `prepare-release.yml` | manual | Cuts `release/vX.Y` from `main` and moves `main` to the next minor. |
| `forward-merge.yml` | push to `release/v**` | Keeps one open `release/vX.Y → main` PR so a hotfix is never lost. |
| `store-ops.yml` | manual | Break-glass: halt or walk a rollout, pause a phased release, unblock a stuck submission, re-push an old run's bits. |
| `store-health.yml` | weekly | Catches asynchronous store failures and un-finalized rollouts. |
| `wasm-pr-preview.yml` | PR to `main` | Per-PR preview version on Cloudflare Workers, aliased `pr-<number>`, with no teardown job. |
| `_build-*.yml` | called | One reusable workflow per head. Never publishes; only ever produces an artifact. |

<!--#if (ci && hasWindows)-->
`ci.yml` also [starts the Windows app](./windows-packaging.md#starting-the-app-on-every-pull-request), because many mistakes
only show then.

<!--#endif-->
The five `_build-*.yml` workflows are the only place a head is *packaged*. `build-main.yml`
and `release.yml` both call them, so a Dev package and a Prod package are produced by
identical code paths — the channel is an input, not a different script. (`ci.yml` and
`wasm-pr-preview.yml` also compile heads, but only to check they build; they package
nothing.)

## Build once, publish many

A `release.yml` run builds each head exactly once and every publish job downloads the
artifact from that same run. A publish never recompiles, because a rebuild is a different
binary and — since the version is the git height — a different version number. Retrying a
store push must not change what you are shipping.

Each publish job `needs:` **only** the build job whose artifact it consumes. A red desktop
leg cannot block Play; a Play failure cannot block TestFlight.

The `vX.Y.Z` tag and the draft GitHub Release are stricter: they need **every** build and
every automatic publish that ran to have succeeded. A head switched off and a publish skipped
for missing secrets do not block them; a failure or a cancellation does, until *Re-run failed
jobs* clears it. A dispatch with `only` never tags, because it is not a whole release.

## What is automatic and what waits for you

Automatic on every `release/v*` push:

- **Google Play** → `internal` track
- **TestFlight** → uploaded and processed
<!--#if (useMacAppStore)-->
- **App Store Connect, macOS** → the `.pkg` uploaded and processed, the same way. See [mac-app-store.md](./mac-app-store.md)
<!--#endif-->
- **Microsoft Store** → draft submission, uploaded with `--noCommit` so certification has
  *not* started
- **Cloudflare Workers** → production
- the `vX.Y.Z` git tag and a **draft** GitHub Release carrying the desktop zips, the
  Windows `.msixbundle` and its `.cer`

Waiting for a one-click approval in the run's *Review deployments* prompt:

- `play-production` → production track at 10 %, `inProgress`
- `appstore-production` → submit for review, phased release, auto-release on approval
- `ms-store-production` → commit the submission at 10 % rollout

The rule is: **gate on "a member of the public sees this", not on "a store received a
file".** A store receiving a file is recoverable; a bad build reaching users is not.

To make everything fully automatic, remove the required reviewers from those three
environments — the workflow needs no edit.

## Environments

Environment secrets are unreachable until the environment's protection rules pass, which
is the larger half of the benefit — bigger than the approval prompt.

| Environment | Reviewers | Branch policy | Holds |
|---|---|---|---|
| `play-internal` | none | `release/v*` | Play service account |
| `testflight` | none | `release/v*` | ASC API key |
| `ms-store-draft` | none | `release/v*` | Partner Center credentials |
| `web-production` | none | `release/v*` | Cloudflare API token |
| `play-production` | **1 required** | `release/v*` | Play service account |
| `appstore-production` | **1 required** | `release/v*` | ASC API key |
| `ms-store-production` | **1 required** | `release/v*` | Partner Center credentials |
| `store-ops` | **none** | **none** | copies of all of the above |

`store-ops` is deliberately reviewer-free and branch-unrestricted. `gh workflow run`
dispatches on the default branch, so binding the break-glass levers to `play-production`
would make every emergency halt either refused (*"Branch main is not allowed to deploy
to…"*) or stuck waiting for approval — dead exactly in the situation they exist for.
Environment secrets do not inherit, so `store-ops` needs its own copies.

Do **not** enable *prevent self-review* on a solo-maintainer repo; you would deadlock
yourself.

## Forks and missing secrets

Every packaging job is gated on
`github.event.repository.private == false || github.event_name == 'workflow_dispatch'`,
so a private fork does not burn paid Actions minutes on every push.

**A missing secret is never a build failure.** Each publish job checks for its whole set of
credentials and skips green with a `::warning::` naming what it needs. A partial set counts
as missing, so a half-configured store skips rather than half-running. Concretely, a fresh
fork with no secrets at all gets:

- an **unsigned** Android AAB (and the Play jobs skip)
- an iOS **simulator** `.app.zip` instead of an `.ipa` — a device `.ipa` is by definition
  a signed, provisioned archive, so there is no unsigned equivalent
- a self-signed, sideloadable Windows package plus its `.cer`
- desktop zips and a WASM site
- green checkmarks throughout — a gated job runs only if its test track really received this
  commit, so with nothing uploaded it skips without asking for approval. If the test track did
  receive it and only the gated environment lacks the credential, the job asks for approval
  and then skips green with a warning.

A skip leaves no mark on the commit. `publish-once` records a publish as a commit status
(`publish-once/<environment>`) only after a real upload, so adding the missing secret and
re-running the job publishes for real.

<!--#if (hasIos || hasTvos || useMacAppStore)-->
## Apple signing files

A signed Apple build first checks its certificate and its provisioning profile, and stops before the build starts, with
every problem it found, when:

- the certificate or the profile of a release has expired
- the password is wrong, or the `.p12` has no private key or the key of another certificate
- the profile doesn't contain the certificate, or is for another bundle id or platform
- the profile of a release isn't an App Store profile
- `APPLE_CODESIGN_KEY` says something else than the certificate. `Apple Distribution` is enough
<!--#if (useMacAppStore)-->
- `APPLE_MAC_INSTALLER_P12_BASE64` has another kind of certificate than Mac Installer Distribution
<!--#endif-->

It only warns when the certificate or the profile expires within 30 days, and when a Dev build has an expired profile or an
App Store one, because it still builds, but nobody can install it.

Anyone can read the logs of a public repository, so the check shows dates and what to fix, never a name, a team id or a
password. The build and Apple's tools do print who signs, so the check also has GitHub replace the certificate's owner, the
team id and the profile's name with `***` in the rest of the job. The certificate's SHA-1 and the profile's UUID stay, and
tell you which files the build used.

GitHub hides them in that job only. If another job signs something, such as a Mac app that people download from your website,
hide the names there too, in a step before the one that imports the certificate. This one checks nothing else, so it takes a
Developer ID certificate as well:

```yaml
      - name: Hide the names in the signing files
        env:
          P12_BASE64: ${{ secrets.YOUR_P12_BASE64 }}
          P12_PASSWORD: ${{ secrets.YOUR_P12_PASSWORD }}
        run: python3 .github/scripts/signing_check.py --only-hide-names --bundle-id dev.example.app
```

With your bundle id, a profile that's called like the app stays readable. That matters because GitHub empties a job output
with a hidden name in it, such as `Example.dmg`. If the certificate's owner is called like the app, use an artifact instead.

Add `PROFILE_BASE64` if the app has a provisioning profile, and `INSTALLER_P12_BASE64` if a second `.p12` with the same password
signs an installer. A file that's empty or can't be read stops the job, because its names would show up in the log. So if the
job also runs without the secrets, give this step the same `if:` as the import.

<!--#if (hasTvos)-->
A tvOS release with an expired profile, or without an App Store one, only gets a warning too, because nothing uploads that
build. An ad hoc profile lets you install it on your own Apple TV.

<!--#endif-->
To check the files before you put them into secrets, on a Mac or in Git Bash:

```bash
export P12_BASE64="$(base64 < dist.p12)" PROFILE_BASE64="$(base64 < AppStore.mobileprovision)"
read -rs P12_PASSWORD && export P12_PASSWORD
python3 .github/scripts/signing_check.py --platform iOS --channel Prod --bundle-id dev.example.app
```

<!--#endif-->
<!--#if (hasIos || hasTvos)-->
## Starting the app in a simulator

An app can build and still crash at launch, so CI also starts it in a simulator. The job fails when the app quits within 30
seconds or leaves a crash report. The artifact's `launch` folder has a screenshot, what the app printed and the crash report,
if there is one: an unhandled .NET exception is only in what the app printed. Look at the screenshot now and then, because an
app that only shows an empty page passes.

A signed build runs on devices only, and a build that isn't signed is a simulator build already:

<!--#if (hasIos)-->
- **iOS, not signed:** started, which takes about 7 minutes.
- **iOS release, signed:** started before TestFlight gets it. That takes a second build, so 12 to 15 more minutes on a Mac.
- **iOS Dev build, signed:** not started. `main` makes one on every push and publishes nothing.
<!--#endif-->
<!--#if (hasTvos)-->
- **tvOS, not signed:** started, which takes about 2 minutes.
- **tvOS, signed:** not started, because it isn't published.
<!--#endif-->

The simulator build needs no certificate or profile, even when the app has entitlements such as push. They still apply in the
simulator.

<!--#endif-->
## Switching heads off

Repo variables, no YAML edit:

| Variable | Effect |
|---|---|
| `ENABLE_ANDROID`, `ENABLE_IOS`, `ENABLE_TVOS`, `ENABLE_WINDOWS`, `ENABLE_DESKTOP`, `ENABLE_WASM` | set any to `false` to skip that head's **packaging** in `build-main.yml` and `release.yml`. `ci.yml`'s PR build matrix is not affected — edit it directly to stop compiling a head altogether. |
| `ENABLE_DESKTOP_MACOS_ON_MAIN` | `true` adds `osx-arm64` to `main` builds (macOS runners bill at 10×; off by default, always on for releases) |
| `ENABLE_MACOS` | `false` skips the Mac App Store build (`_build-macos.yml`) on `main` and on releases |

`workflow_dispatch` on `build-main.yml` and `release.yml` also takes an `only` input
(`android,windows`) to build a single head while iterating. On `release.yml` that head still
publishes, and the run does not tag.

## The GitHub App, and why the fallback exists

A push made with `GITHUB_TOKEN` **does not trigger workflows**. That single rule decides
the shape of `prepare-release.yml`: if the bot pushes `release/v1.0` with `GITHUB_TOKEN`,
`release.yml` never starts.

Two supported paths:

- **Configured** — set `vars.RELEASE_APP_ID` and `secrets.RELEASE_APP_PRIVATE_KEY` for a
  GitHub App with `contents: write`. Its push triggers `release.yml` normally.
- **Not configured** (every fresh fork) — the workflow pushes with `GITHUB_TOKEN` and then
  starts the release with a single `gh workflow run`, which is the documented exception
  that always creates a run. A `::warning::` names the upgrade.

A **patch needs neither.** Pushing a commit to `release/vX.Y` yourself is an ordinary human
push and triggers `release.yml` the normal way.

## Secrets and variables

| Secret | Used by | Missing ⇒ |
|---|---|---|
| `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASSWORD`, `ANDROID_STORE_PASSWORD` | Android build | any one missing ⇒ unsigned AAB, job green, Play jobs skip |
| `GOOGLE_PLAY_SERVICE_ACCOUNT_JSON` | Play publish, with `vars.ANDROID_PACKAGE_NAME` | Play jobs skip green |
| `APPLE_DISTRIBUTION_P12_BASE64`, `APPLE_P12_PASSWORD`, `APPLE_PROVISIONING_PROFILE_BASE64`, `APPLE_CODESIGN_KEY` | iOS build | any one missing ⇒ simulator build; TestFlight and App Store jobs skip |
| `KEYCHAIN_PASSWORD` | iOS build | optional: a random one is generated |
| `APPLE_ADHOC_PROVISIONING_PROFILE_BASE64` | iOS build on `main` | `main` falls back to a simulator build |
| `APPLE_TVOS_PROVISIONING_PROFILE_BASE64`, `APPLE_TVOS_ADHOC_PROVISIONING_PROFILE_BASE64` | tvOS build | simulator build with a smoke test |
| `APPSTORE_ISSUER_ID`, `APPSTORE_API_KEY_ID`, `APPSTORE_API_PRIVATE_KEY` | TestFlight, and review submission with `vars.APPSTORE_APP_ID` | any one missing ⇒ those jobs skip green |
| `APPLE_MAC_INSTALLER_P12_BASE64`, `APPLE_MACOS_PROVISIONING_PROFILE_BASE64` | Mac App Store build, with `APPLE_DISTRIBUTION_P12_BASE64` and `APPLE_P12_PASSWORD` | any one missing ⇒ unsigned universal `.app` zip; the Mac App Store jobs skip |
| `MS_STORE_TENANT_ID`, `MS_STORE_SELLER_ID`, `MS_STORE_CLIENT_ID`, `MS_STORE_CLIENT_SECRET` | Microsoft Store, with `vars.MS_STORE_PRODUCT_ID` | any one missing ⇒ Store jobs skip; the `.msixbundle` artifact stays available for manual upload |
| `CLOUDFLARE_API_TOKEN`, `CLOUDFLARE_ACCOUNT_ID` | web deploy, PR previews | both skip green |
| `RELEASE_APP_PRIVATE_KEY` | release cut, tag | degrades to the `GITHUB_TOKEN` + dispatch path |

The Microsoft Store credential must be a **Microsoft Entra ID** application — a personal
Microsoft account will not authenticate.

| Variable | Purpose |
|---|---|
| `ANDROID_PACKAGE_NAME` | Play listing id, e.g. `dev.mzikmund.apptemplate`. Required by the Play jobs. |
| `APPSTORE_APP_ID` | numeric App Store Connect app id, used by every review-submission call |
| `MS_STORE_PRODUCT_ID` | 12-character Store id from Partner Center |
| `WINDOWS_STORE_IDENTITY_NAME`, `WINDOWS_STORE_PUBLISHER`, `WINDOWS_STORE_PUBLISHER_DISPLAY_NAME` | the three Partner Center → *Product identity* values, stamped into the manifest. All unset ⇒ the manifest is left alone; only some set ⇒ the Prod build fails. See `docs/windows-packaging.md`. |
| `VERSION_CODE_OFFSET` | only for an app already live on Play above the computed versionCode |
| `RELEASE_APP_ID` | GitHub App id; empty selects the fallback path |

## Related

<!--#if (hasWasm)-->
- [deployment.md](./deployment.md) — the Cloudflare Workers hosting model and its one-time setup.
<!--#endif-->
- [release-runbook.md](./release-runbook.md) — cutting, patching, halting: the operational steps.
- [versioning.md](./versioning.md) — how a version number becomes each store's version.
<!--#if (useMacAppStore)-->
- [mac-app-store.md](./mac-app-store.md) — the Mac App Store package, its Apple setup and secrets.
<!--#endif-->
<!--#if (hasTvos)-->
- [tvos.md](./tvos.md) — the Apple TV head and its signing setup.
<!--#endif-->
<!--#if (hasWindows)-->
- [windows-packaging.md](./windows-packaging.md) — the MSIX path and Microsoft Store identity.
<!--#endif-->
