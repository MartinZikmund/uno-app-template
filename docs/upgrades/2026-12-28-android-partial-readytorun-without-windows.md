---
title: Make the Android download smaller in apps without the Windows head
impact: recommended
features: []
platforms: [android]
---

## Why

The template keeps the Android download small with
[partial ReadyToRun](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-12-25-android-partial-readytorun.md).
That setting was in the project file's Windows part by mistake, so an app created without the Windows head never got it. Its
`.template-state.json` still lists `2026-12-25-android-partial-readytorun` as applied, so this note brings the setting back.

An Android app fresh from the template went from 43.7 to 27.5 MB on arm64.

## Who is affected

Apps with the Android head on .NET 11 that were created without the Windows head. `mzuno-app upgrade` can't filter by a missing
platform, so it lists this note for every app with Android. To see whether yours needs it, run this in the repository's root:

```bash
git grep -n "PublishReadyToRunCrossgen2ExtraArgs" -- "*.csproj" "*.props" "*.targets"
```

If it prints a line with `--partial`, your app has the setting. Mark this note as applied and skip the rest. Also skip it once your
Uno.Sdk includes [unoplatform/uno#26624](https://github.com/unoplatform/uno/pull/26624), which makes it the default.

## Steps

`mzuno-app upgrade --patch` delivers this, except where you've changed the same lines. If you'd already added the setting by hand,
the patch adds it a second time, so delete one of the two.

By hand: in `src/AppTemplate/AppTemplate.csproj`, add inside `<Project>`:

```xml
<!-- Remove once Uno.Sdk does this itself: https://github.com/unoplatform/uno/issues/26623 -->
<PropertyGroup Condition="'$(IsAndroid)' == 'true'">
    <PublishReadyToRunCrossgen2ExtraArgs>$(PublishReadyToRunCrossgen2ExtraArgs);--partial</PublishReadyToRunCrossgen2ExtraArgs>
</PropertyGroup>
```

## Verify

The command above now prints exactly one line. To see the difference, publish a Release `.aab` before and after, and compare the
sizes:

```bash
dotnet publish src/AppTemplate/AppTemplate.csproj -f net11.0-android -c Release
```
