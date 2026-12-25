---
title: Keep bound lists and converters working in the trimmed Windows app
impact: recommended
features: []
platforms: [windows]
---

## Why

The Windows Release build is trimmed, and trimming removed code that WinUI needs to work with your app. Nothing shows in
Debug, which isn't trimmed. In the Release app:

- An `ObservableCollection` bound with `{x:Bind}` crashed the app (`0xc000027b` in `Microsoft.UI.Xaml.dll`). One bound
  with `{Binding}` showed an empty list.
- A converter, markup extension or template selector that isn't `partial` could crash the app when WinUI used it.

After this the lists work, and the build fails if a class that has to be `partial` isn't.

## Who is affected

Apps with the Windows head. Do
[the package size note](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-11-09-windows-package-size.md)
first: these steps assume its `TrimMode` and `TrimmerRoots.xml`.

## Steps

`mzuno-app upgrade --patch` delivers these for the template's own files, except where you've changed the same lines.

1. In `src/AppTemplate/TrimmerRoots.xml`, add the second `assembly`:

   ```diff
        <namespace fullname="ABI.Microsoft.UI.Xaml.Markup" />
      </assembly>
   +
   +  <!-- WinUI needs this to listen to an ObservableCollection. CsWinRT finds it by reflection, so the trimmer drops it:
   +       {x:Bind} lists then crash the app and {Binding} ones stay empty. -->
   +  <assembly fullname="WinRT.Runtime">
   +    <type fullname="ABI.System.Collections.Specialized.INotifyCollectionChanged/Vftbl" />
   +  </assembly>
    </linker>
   ```

2. In `src/AppTemplate/AppTemplate.csproj`, add `AllowUnsafeBlocks` to the property group that sets `TrimMode`:

   ```diff
    <PropertyGroup Condition="'$(IsWinAppSdk)' == 'true'">
   +    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
        <TrimMode>partial</TrimMode>
    </PropertyGroup>
   ```

3. Make the two template classes `partial`:

   ```diff
   -public sealed class LocalizeExtension : MarkupExtension
   +public sealed partial class LocalizeExtension : MarkupExtension
   ```

   ```diff
   -public sealed class EnumLocalizationConverter : IValueConverter
   +public sealed partial class EnumLocalizationConverter : IValueConverter
   ```

4. In `src/Directory.Build.targets`, add this inside `<Project>`:

   ```xml
   <PropertyGroup Condition="'$(TargetPlatformIdentifier)' == 'windows'">
       <CsWinRTAotWarningLevel Condition="'$(CsWinRTAotWarningLevel)' == ''">1</CsWinRTAotWarningLevel>
       <MSBuildWarningsAsErrors>$(MSBuildWarningsAsErrors);CsWinRT1028</MSBuildWarningsAsErrors>
   </PropertyGroup>
   ```

   Don't put `CsWinRT1028` into `WarningsAsErrors` or `.editorconfig` instead. Both also reject every class that
   implements `IDisposable` or `INotifyPropertyChanged`, and those work fine.

5. Build the Windows head and make every class it reports with `CsWinRT1028` `partial`. If one of them is nested, its
   containing types have to be `partial` too.

If you already added `TrimmerRootAssembly` items for your own assemblies, you can remove them: `TrimMode=partial` doesn't
trim those.

## Verify

```powershell
dotnet publish src/AppTemplate/AppTemplate.csproj -c Release -f net11.0-windows10.0.26100 -r win-x64 `
  -p:Platform=x64 -p:TargetFrameworks=net11.0-windows10.0.26100 -p:GenerateAppxPackageOnBuild=false
$manifest = (Get-ChildItem src/AppTemplate/bin -Recurse -Filter AppxManifest.xml |
  Where-Object FullName -match 'Release\\net11.0-windows10.0.26100\\win-x64\\AppxManifest.xml$')[0].FullName
winapp run src/AppTemplate/bin/Release/net11.0-windows10.0.26100/win-x64/publish --manifest $manifest --exe AppTemplate.exe
```

Open every page that shows a list, then Settings, and switch the theme.
