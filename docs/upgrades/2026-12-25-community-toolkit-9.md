---
title: Use the CommunityToolkit 9 packages instead of the source copy
impact: recommended
features: []
platforms: []
---

## Why

CommunityToolkit 9.0 is built against Uno 7, so the source copy in `src/AppTemplate/ThirdParty/CommunityToolkit` is no
longer needed. 9.0 also has the upstream fix for clickable `SettingsCard`s that screen readers and UI tests couldn't press
([CommunityToolkit/Windows#911](https://github.com/CommunityToolkit/Windows/issues/911)).

9.0 also splits the packages by UI framework:

- `CommunityToolkit.WinUI.*` only contains Windows (`net10.0-windows10.0.26100`) libraries.
- `CommunityToolkit.Uno.*` is for every other head.

Namespaces are the same, so your XAML and C# don't change.

The `CommunityToolkit.Uno.*` packages were not yet on nuget.org when the template moved to them, so the template also
adds a `nuget.config` that gets just those from the toolkit's own public feed.

## Who is affected

Apps that have the `ThirdParty/CommunityToolkit` folder. Skip this if yours doesn't.

## Steps

`mzuno-app upgrade --patch` delivers these, except where you've changed the same lines.

1. Delete `src/AppTemplate/ThirdParty/CommunityToolkit/`. If you copied more of the toolkit into it, add the matching
   packages in steps 3 and 4 too. Delete `docs/community-toolkit-copy.md` and its line in `docs/README.md` if you have
   them.

2. In `src/AppTemplate/App.xaml`, remove the card's resources. The package loads them itself:

   ```diff
                    <ResourceDictionary Source="/Resources/Colors.xaml" />
   -                <ResourceDictionary Source="/ThirdParty/CommunityToolkit/SettingsControls/SettingsCard/SettingsCard.xaml" />
                    <resources:Converters />
   ```

3. In `src/Directory.Packages.props`, add the versions:

   ```xml
   <PackageVersion Include="CommunityToolkit.WinUI.Controls.SettingsControls" Version="9.0.261223-preview1" />
   <PackageVersion Include="CommunityToolkit.WinUI.Converters" Version="9.0.261223-preview1" />
   <PackageVersion Include="CommunityToolkit.Uno.Controls.SettingsControls" Version="9.0.261223-preview1" />
   <PackageVersion Include="CommunityToolkit.Uno.Converters" Version="9.0.261223-preview1" />
   ```

4. In `src/AppTemplate/AppTemplate.csproj`, reference them per framework. Without the Windows head, leave out the first
   group and the two `CommunityToolkit.WinUI.*` versions:

   ```xml
   <ItemGroup Condition="'$(IsWinAppSdk)' == 'true'">
       <PackageReference Include="CommunityToolkit.WinUI.Controls.SettingsControls" />
       <PackageReference Include="CommunityToolkit.WinUI.Converters" />
   </ItemGroup>

   <ItemGroup Condition="'$(IsWinAppSdk)' != 'true'">
       <PackageReference Include="CommunityToolkit.Uno.Controls.SettingsControls" />
       <PackageReference Include="CommunityToolkit.Uno.Converters" />
   </ItemGroup>
   ```

5. Add `nuget.config` next to `global.json`:

   ```xml
   <?xml version="1.0" encoding="utf-8"?>
   <configuration>
     <packageSources>
       <clear />
       <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
       <add key="CommunityToolkit-MainLatest" value="https://pkgs.dev.azure.com/dotnet/CommunityToolkit/_packaging/CommunityToolkit-MainLatest/nuget/v3/index.json" />
     </packageSources>
     <!-- Delete this file once the CommunityToolkit.Uno.* packages are on nuget.org. -->
     <packageSourceMapping>
       <packageSource key="nuget.org">
         <package pattern="*" />
       </packageSource>
       <packageSource key="CommunityToolkit-MainLatest">
         <package pattern="CommunityToolkit.Uno.*" />
       </packageSource>
     </packageSourceMapping>
   </configuration>
   ```

   `<clear />` ignores the feeds configured on your machine, so a restore behaves the same everywhere. If your app
   already has a `nuget.config`, or needs packages from another feed, add only the new source and the mapping, and keep
   your other feeds mapped to the packages they serve.

   You can skip this step if
   [`CommunityToolkit.Uno.Converters`](https://www.nuget.org/packages/CommunityToolkit.Uno.Converters) 9.0.261223-preview1
   is on nuget.org by now.

6. With the Windows head, keep `TrimmerRoots.xml`. A trimmed build still crashes at launch without it, also with these
   packages. Only the comment above it in `AppTemplate.csproj` changed.

## Verify

```bash
dotnet build src/AppTemplate/AppTemplate.csproj -f net11.0-desktop
dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj
```

Build the other heads you ship the same way, then open your settings page and check the cards still look right.
