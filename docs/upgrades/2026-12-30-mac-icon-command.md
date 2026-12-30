---
title: Render the Mac icon in a repository that manages its packages centrally
impact: optional
features: [macAppStore]
platforms: [desktop]
---

## Why

`build/macos/export-icon.cs` renders the Mac icon. If a folder above your app has a `Directory.Packages.props` that turns on
central package management, it stopped with this error:

```text
error NU1008: The following PackageReference items cannot define a value for Version: Svg.Skia.
```

The app's own `src/Directory.Packages.props` was never the problem, because it isn't above that file.

## Who is affected

Apps with `build/macos/export-icon.cs` in a folder of a bigger repository, or in any other folder below such a file. For all
others, nothing changes.

## Steps

Add the second line below the first one in `build/macos/export-icon.cs`:

```csharp
#:package Svg.Skia@3.0.6
#:property ManagePackageVersionsCentrally=false
```

## Verify

The command under "Render the Mac icon" in
[App icon and splash screen](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/app-icon.md) ends with
`10 images written to ...`.
