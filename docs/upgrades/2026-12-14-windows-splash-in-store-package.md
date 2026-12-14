---
title: Ship the splash images in the Windows Store package
impact: recommended
features: []
platforms: [windows]
---

## Why

The Windows bundle built by `_build-windows.yml` has no splash images, while its manifest names `splash_screen.png`.
Partner Center rejects such a package on upload:

```text
Package acceptance validation error: The following image(s) specified in the appxManifest.xml of
..._x64.msix were not found: splash_screen.png
```

Uno.Resizetizer gives the splash images to MSBuild's MSIX packaging only, so the publish folder the bundle is packed
from has none ([unoplatform/uno.resizetizer#433](https://github.com/unoplatform/uno.resizetizer/issues/433)).

The workflow also gains a check that opens every package in the bundle, so this kind of problem fails the build
instead of the Store upload.

## Who is affected

Apps with the Windows head that build their Store package with `.github/workflows/_build-windows.yml`. Skip this if
your app has no `UnoSplashScreen`.

## Steps

1. In `src/Directory.Build.targets`, add this target before the closing `</Project>`:

   ```xml
   <!-- Uno.Resizetizer hands the Windows splash images to MSBuild's MSIX packaging only, so a
        publish folder has none while the manifest names splash_screen.png - and Partner Center
        rejects a package built from it. Remove once unoplatform/uno.resizetizer#433 ships. -->
   <Target Name="IncludeUnoSplashScreenInPublish"
           Condition="'$(TargetPlatformIdentifier)' == 'windows' and '$(_UnoIntermediateSplashScreen)' != ''"
           AfterTargets="ComputeResolvedFilesToPublishList">
       <ItemGroup>
           <_UnoSplashScreenToPublish Include="$(_UnoIntermediateSplashScreen)**\*.png" />
           <ResolvedFileToPublish Include="@(_UnoSplashScreenToPublish)"
                                  Exclude="@(ResolvedFileToPublish)"
                                  RelativePath="%(Filename)%(Extension)"
                                  CopyToPublishDirectory="PreserveNewest" />
       </ItemGroup>
   </Target>
   ```

2. In `.github/workflows/_build-windows.yml`, replace the **Verify the version inside the produced bundle** step with
   the **Verify the produced bundle** step from
   [the template's workflow](https://github.com/MartinZikmund/uno-app-template/blob/main/.github/workflows/_build-windows.yml).
   It keeps the version checks and adds two: every package must depend on the Windows App Runtime, and must hold
   every image its manifest names.

## Verify

Run the **Package (main)** workflow (`workflow_dispatch`, `only: windows`). The **Verify the produced bundle** step
prints one line per package, such as `..._x64.msix: runtime dependency and 7 manifest images present`. Without step 1
it fails with `the manifest names splash_screen.png, which is not in the package`.
