---
title: Halve the Android download with partial ReadyToRun
impact: recommended
features: []
platforms: [android]
---

## Why

On .NET 11, an Android Release build precompiles every method of the app and its libraries into one ReadyToRun image,
which roughly doubles the download. MAUI apps get partial ReadyToRun by default: the app's own code and the runtime's
hot paths stay precompiled, and the rest is compiled on the device when it's first used. Uno.Sdk doesn't do that yet
([unoplatform/uno#26623](https://github.com/unoplatform/uno/issues/26623)), so the app has to ask for it.

In [Daily Plants](https://github.com/MartinZikmund/daily-plants/pull/115), the arm64 download went from 39 MB to
20.3 MB, with no measurable change in cold start.

## Who is affected

Apps with the Android head on .NET 11 and Uno.Sdk 7.0.22 or older. Skip this once your Uno.Sdk includes
[unoplatform/uno#26624](https://github.com/unoplatform/uno/pull/26624), which makes it the default.

## Steps

In `src/AppTemplate/AppTemplate.csproj`, add:

```xml
<!-- Remove once Uno.Sdk does this itself: https://github.com/unoplatform/uno/issues/26623 -->
<PropertyGroup Condition="'$(IsAndroid)' == 'true'">
    <PublishReadyToRunCrossgen2ExtraArgs>$(PublishReadyToRunCrossgen2ExtraArgs);--partial</PublishReadyToRunCrossgen2ExtraArgs>
</PropertyGroup>
```

## Verify

Publish a Release `.aab` before and after, and compare the sizes:

```bash
dotnet publish src/AppTemplate/AppTemplate.csproj -f net11.0-android -c Release
```
