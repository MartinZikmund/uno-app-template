# Docs

One page per topic. Keep it that way.

## Building & tooling

- [app-icon.md](./app-icon.md) — replacing the template's logo with your own icon and splash screen.
- [building.md](./building.md) — target frameworks, per-platform prerequisites, build and run commands.
<!--#if (devAssets)-->
- [dev-assets.md](./dev-assets.md) — the Dev-channel icon and splash, badged at build time from your prod artwork.
<!--#endif-->
- [local-check.md](./local-check.md) — one command that checks formatting, tests and builds before a merge.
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

<!--#if (rating)-->
- [app-rating.md](./app-rating.md) — the store's rating prompt, when it appears, and "Rate this app" in Settings.
<!--#endif-->
<!--#if (hasWasm)-->
- [browser-back.md](./browser-back.md) — the browser's own Back button: how it goes back a page in the app, and when it leaves.
<!--#endif-->
<!--#if (canvasShell)-->
- [canvas-shell.md](./canvas-shell.md) — pages that fill the window, the tools and details that float over them, and full screen.
<!--#endif-->
<!--#if (tabsShell)-->
- [document-tabs.md](./document-tabs.md) — opening something in a tab, what happens when tabs close, and the keys.
<!--#endif-->
<!--#if (explorerShell)-->
- [explorer.md](./explorer.md) — the folders, the list and the details: showing your own content, choosing the page of an item, and how Back works.
<!--#endif-->
- [github-links.md](./github-links.md) — the Feedback & contributing links in Settings and the `AppConfig:RepositoryUrl` setting behind them.
- [gotchas.md](./gotchas.md) — things that work on one platform and misbehave on another: touch, `ItemsRepeater`, dates, cached strings, WASM CORS, Android Release.
- [json-aot-serialization.md](./json-aot-serialization.md) — `JsonSerializerContext` conventions for AOT-safe, trim-safe JSON serialization.
<!--#if (displayRequest)-->
- [keep-screen-on.md](./keep-screen-on.md) — keeping the screen on with `IDisplayRequestManager`, and where that isn't possible.
<!--#endif-->
<!--#if (languagePicker)-->
- [language-picker.md](./language-picker.md) — choosing the app's language in Settings, why that needs a restart, and what it costs on the web.
<!--#endif-->
<!--#if (mailShell)-->
- [lists.md](./lists.md) — the list and the open item next to it: showing your own list, its pages, and what happens after a change.
<!--#endif-->
- [localization.md](./localization.md) — adding strings and languages, reading them from XAML, view models and converters, and texts with a number.
<!--#if (fileLogging)-->
- [logging.md](./logging.md): the log file, crash handlers, the error dialog and "Open logs folder".
<!--#endif-->
<!--#if (menuShell)-->
- [menu-commands.md](./menu-commands.md) — the menus, the row of commands and the shortcuts: adding a command, also one that belongs to a page.
<!--#endif-->
- [privacy-policy.md](./privacy-policy.md) — the Privacy policy link in Settings, the `AppConfig:PrivacyPolicyUrl` setting behind it, and what each store asks for.
- [reduced-motion.md](./reduced-motion.md) — asking on each platform whether the user turned animations off, before the app animates something itself.
<!--#if (displayRequest)-->
- [serial-disposable.md](./serial-disposable.md) — releasing the previous item's resource when the selection changes, with `SerialDisposable`.
<!--#endif-->
<!--#if (secretStore)-->
- [secret-store.md](./secret-store.md) — keeping sign-in tokens with `ISecretStore`: where each platform puts them, and who can still read them.
<!--#endif-->
- [shells.md](./shells.md) — the navigation around the pages: adding a section, the window widths, and switching to another shell or writing one.
<!--#if (sqlite)-->
- [sqlite-storage.md](./sqlite-storage.md) — the SQLite data service, atomic schema migrations, transactions, and backup/restore.
<!--#endif-->
- [startup-failure.md](./startup-failure.md) — what the user sees when the app can't start, how it ends, and where the reason is.
<!--#if (tilesShell)-->
- [tiles-shell.md](./tiles-shell.md) — the start page with the tiles: colors and sizes, how Back works, and TVs, gamepads and kiosks.
<!--#endif-->
<!--#if (filePicker)-->
- [user-files.md](./user-files.md) — opening and saving the user's own files with `IFilePickerService`, and where that isn't possible.
<!--#endif-->
- [views.md](./views.md) — `ViewBase<TViewModel>`, `IViewBase`, and how views resolve their view models.
<!--#if (hasWasm)-->
- [web-first-load.md](./web-first-load.md) — keeping the first download of the web app small: which fonts it waits for, and compressed culture data.
<!--#endif-->
<!--#if (hasWindows || hasDesktop)-->
- [window.md](./window.md) — the desktop window: default and minimum size, Mica, the title bar, and what happens when it closes.
<!--#endif-->

## Release

<!--#if (useMacAppStore)-->
- [mac-app-store.md](./mac-app-store.md) — the Desktop head as a universal, sandboxed Mac App Store app: Apple setup, packaging, CI.
<!--#endif-->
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
- [release-notes.md](./release-notes.md) — the changelog and per-store "What's new" text every release writes, optionally by Claude.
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
