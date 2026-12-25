# Docs

One page per topic. Keep it that way.

## Building & tooling

- [building.md](./building.md) — target frameworks, per-platform prerequisites, build and run commands.
- [community-toolkit-copy.md](./community-toolkit-copy.md) — the temporary source copy of the CommunityToolkit pieces the app uses, until the toolkit supports Uno 7.
<!--#if (devAssets)-->
- [dev-assets.md](./dev-assets.md) — the Dev-channel icon and splash, badged at build time from your prod artwork.
<!--#endif-->
<!--#if (specKit)-->
- [spec-kit.md](./spec-kit.md) — the Spec Kit spec-driven development workflow (`/speckit-*` commands and the project constitution).
<!--#endif-->
- [template-upgrades.md](./template-upgrades.md) — bringing later template improvements into an app created from it.
<!--#if (hasTvos)-->
- [tvos.md](./tvos.md) — the Apple TV head: icons, platform differences, CI, and how to drop it.
<!--#endif-->
<!--#if (worktreeIdentity)-->
- [worktree-identity.md](./worktree-identity.md) — per-worktree package identity, so two git worktrees can be installed and run side by side.
<!--#endif-->
<!--#if (xamlStyler)-->
- [xaml-styler.md](./xaml-styler.md) — XAML formatting rules and how CI enforces them.
<!--#endif-->

## Architecture

- [github-links.md](./github-links.md) — the Feedback & contributing links in Settings and the `AppConfig:RepositoryUrl` setting behind them.
- [gotchas.md](./gotchas.md) — cross-head Uno/WinUI traps (touch, `ItemsRepeater`, activation, clocks, localization, WASM CORS, Android Release).
- [json-aot-serialization.md](./json-aot-serialization.md) — `JsonSerializerContext` conventions for AOT-safe, trim-safe JSON serialization.
- [serial-disposable.md](./serial-disposable.md) — swappable per-selection cleanup in ViewModels with `SerialDisposable`.
- [json-per-api-contexts.md](./json-per-api-contexts.md) — giving every external API its own `JsonSerializerContext`.
- [localization.md](./localization.md) — how `IStringLocalizer` and the static `Localizer` accessor are wired, and the tracked migration to the toolkit's `ILocalizer`.
- [views.md](./views.md) — `ViewBase<TViewModel>`, `IViewBase`, and how views resolve their view models.

## Release

<!--#if (packaging && hasWasm)-->
- [deployment.md](./deployment.md) — hosting the WebAssembly head on Cloudflare Workers: production, PR previews, one-time setup.
<!--#endif-->
<!--#if (packaging)-->
<!--#if (hasIos)-->
- [app-store-publishing.md](./app-store-publishing.md) — first App Store publish end to end: certificates and keys, toolchain traps, listing, in-app purchase, RevenueCat, App Privacy, Kids category, review notes.
<!--#endif-->
<!--#if (hasAndroid)-->
- [google-play-publishing.md](./google-play-publishing.md) — first Google Play publish end to end: keys, service accounts, listing, in-app product, RevenueCat, every declaration, and the caveats.
<!--#endif-->
- [release-pipeline.md](./release-pipeline.md) — what each workflow builds and publishes, environments, secrets, fork behaviour.
- [release-runbook.md](./release-runbook.md) — cutting a release, shipping a patch, halting a bad rollout.
<!--#endif-->
- [versioning.md](./versioning.md) — the Dev/Prod channel model, git-height versions, side-by-side identity.
<!--#if (false)-->
- [versioning-migration.md](./versioning-migration.md) — applying that model to an existing app.
<!--#endif-->
<!--#if (hasWindows)-->
- [windows-packaging.md](./windows-packaging.md) — the MSIX path, Store identity, and Microsoft Store submission.
<!--#endif-->

<!--#if (false)-->
## Working on the template

- [template-authoring.md](./template-authoring.md) — how the template is built, how to add a feature, and how to test it.
- [template-wizard.md](./template-wizard.md) — using and building the `mzuno-app` wizard.
- [upgrades/](./upgrades/README.md) — one note per template change, so existing apps can follow along.

## Design history

- [superpowers/](./superpowers/) — specs and implementation plans kept for context on why things are shaped the way they are. Not reference documentation.
<!--#endif-->
