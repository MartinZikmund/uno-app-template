---
title: Leave native debug symbols out of the desktop download
impact: recommended
features: []
platforms: [desktop]
---

## Why

A Windows publish of the desktop head carried `libSkiaSharp.pdb` and `libHarfBuzzSharp.pdb`, the native debug symbols of
two libraries the app doesn't build. Users downloaded them for nothing. Without them the `win-x64` output went from
342.0 MB to 218.0 MB, and the zip from 118.3 MB to 87.2 MB.

The files come from the NuGet packages, so `DebugType` and `DebugSymbols` don't remove them. Uno.Sdk leaves them out of
the WinAppSDK head but not the desktop one
([unoplatform/uno#24853](https://github.com/unoplatform/uno/issues/24853)).

## Who is affected

Apps with the desktop head that publish for Windows. Linux and macOS builds have no such files. Skip this if your app
already deletes them, but check that it keeps the app's own `.pdb` files: without those, stack traces in the crash log
have no line numbers.

## Steps

1. In `src/Directory.Build.targets`, add this inside `<Project>`:

   ```xml
   <!-- SkiaSharp and HarfBuzzSharp ship their native PDBs as runtime files, 124 MB of a win-x64 publish. The app's own
        PDBs aren't native assets and stay, because the crash log gets its line numbers from them.
        Remove once Uno.Sdk does this itself: https://github.com/unoplatform/uno/issues/24853 -->
   <Target Name="ExcludeNativeSymbolsFromPublish"
           Condition="'$(IsDesktop)' == 'true'"
           AfterTargets="ComputeResolvedFilesToPublishList">
       <ItemGroup>
           <ResolvedFileToPublish Remove="@(ResolvedFileToPublish->WithMetadataValue('AssetType', 'native')->WithMetadataValue('Extension', '.pdb'))" />
       </ItemGroup>
   </Target>
   ```

2. Optional: copy the section "Desktop: Debug and Release differ on Windows" from
   [building.md](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/building.md) into your `docs/building.md`.

## Verify

Publish the desktop head for Windows:

```bash
dotnet publish src/AppTemplate/AppTemplate.csproj -c Release -f net11.0-desktop -r win-x64 -p:TargetFrameworks=net11.0-desktop -p:SelfContained=true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

`src/AppTemplate/bin/Release/net11.0-desktop/win-x64/publish` should hold `AppTemplate.pdb` and `AppTemplate.Core.pdb`, but
no `libSkiaSharp.pdb` or `libHarfBuzzSharp.pdb`. The app should still start.
