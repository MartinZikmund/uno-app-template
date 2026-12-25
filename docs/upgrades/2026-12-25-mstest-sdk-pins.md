---
title: Drop the MSTest version pins, so MSTest.Sdk can be updated
impact: optional
features: [tests]
platforms: []
---

## Why

The test project uses `MSTest.Sdk`, which already picks matching versions of the MSTest packages. It also pinned four of
those packages by hand, so updating `MSTest.Sdk` in `global.json` left them behind and the tests stopped building. A
Dependabot pull request for `MSTest.Sdk` fails for this reason.

## Who is affected

Apps with the test project. Skip this if `tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj` has no
`<PackageReference Update="MSTest...` lines.

## Steps

1. In `tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj`, delete these lines, whatever their versions, and the
   `<ItemGroup>` elements left empty around them:

   ```xml
   <PackageReference Update="Microsoft.Testing.Extensions.CodeCoverage" Version="18.7.0" />
   <PackageReference Update="Microsoft.Testing.Extensions.TrxReport" Version="2.2.3" />
   <PackageReference Update="MSTest.TestAdapter" Version="4.2.3" />
   <PackageReference Update="MSTest.TestFramework" Version="4.2.3" />
   ```

2. In the same file, add this to the first `<PropertyGroup>`. Without it, the tests stop building on Linux, including in
   CI, with `error MSB3024: Could not copy the file ... because the destination is a folder`. It works around
   [unoplatform/uno#24443](https://github.com/unoplatform/uno/issues/24443):

   ```xml
   <SatelliteResourceLanguages>en</SatelliteResourceLanguages>
   ```

3. In `global.json`, set `"MSTest.Sdk"` to `"4.5.3"` or later.

## Verify

`dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj` passes, locally and in CI.
