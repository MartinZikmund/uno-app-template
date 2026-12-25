---
title: Show the right app name on iOS and tvOS Dev builds, and on Android Prod builds
impact: recommended
features: []
platforms: [android, ios, tvos]
---

## Why

`src/MobileLabels.targets` adds "Dev", and the worktree tag, to the name under the app's icon. It had two bugs:

- **iOS and tvOS Dev builds had no "Dev" in their name, and no translated name either.** The relabelled
  `InfoPlist.strings` was added next to the original instead of replacing it. With two files for one place in the bundle, the
  SDK drops both, with only a warning: `MT7156 ... was ignored, because there's another item with the same LogicalName`.
- **An Android Prod build after a Dev build in the same folder was still called "... Dev".** The target didn't run for Prod,
  and the SDK doesn't copy the unchanged original again. Such a package has the store id and the Dev name. Clean checkouts,
  such as on CI, aren't affected.

Both channels now go through the same step, and the build fails if an SDK update ever stops running it.

## Who is affected

Apps with the Android, iOS or tvOS head and `src/MobileLabels.targets`. In older apps, the same targets are in
`src/WorktreeIdentity.targets`: follow
[2026-11-08-mobile-labels-and-title-cap.md](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-11-08-mobile-labels-and-title-cap.md)
first.

If you fixed iOS on your own by copying the file into the bundle after `_CopyResourcesToBundle`, take the template's version
instead. It doesn't depend on that private target, and it handles Prod after Dev.

## Steps

1. Replace `src/MobileLabels.targets` with
   [the template's](https://github.com/MartinZikmund/uno-app-template/blob/main/src/MobileLabels.targets). Then put back what's
   yours: the `IosShortNameBase` default, and your app's name in every `'$(MSBuildProjectName)' == 'AppTemplate'` condition.
2. If the app has `_build-ios.yml` or `_build-tvos.yml`, copy the loop over `*.lproj/InfoPlist.strings` from the
   *Verify the produced bundle* step of
   [_build-ios.yml](https://github.com/MartinZikmund/uno-app-template/blob/main/.github/workflows/_build-ios.yml). It fails the
   build when the name in the bundle doesn't match the channel.

## Verify

- iOS or tvOS: a build on a Mac, local or on CI, no longer warns `MT7156` about `InfoPlist.strings`, and the Dev app's name
  ends in "Dev" on the simulator's home screen.
- Android: build Dev, then Prod with `-p:AppChannel=Prod` in the same folder, without cleaning. The second package has the
  plain name:

  ```bash
  aapt2 dump badging <package>.apk | grep application-label
  ```
