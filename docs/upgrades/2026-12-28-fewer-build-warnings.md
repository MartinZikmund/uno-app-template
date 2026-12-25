---
title: Fix the warnings a new app builds with
impact: recommended
features: []
platforms: []
---

## Why

The coding rules ask for code without warnings, but a new app already built with several, and new ones are easy to miss
among them. These steps remove the ones an app can fix. None of them changes what the app does.

## Who is affected

Every app. Each step names the warning it's about, so skip the ones your build doesn't show. Skip step 5 if your app sets
`UseMonoRuntime` to `true`.

## Steps

`mzuno-app upgrade --patch` delivers these for the template's own files, except where you've changed the same lines.

1. `CS8602`: in `src/AppTemplate/Views/SettingsView.xaml.cs`, write `ViewModel!` in the two click handlers. `ViewBase` sets
   the view model before anybody can click. Don't use `ViewModel?`, which would turn a mistake into a button that does
   nothing.

   ```diff
   -await LaunchAsync(ViewModel.RepositoryLinks.ReportProblemUri);
   +await LaunchAsync(ViewModel!.RepositoryLinks.ReportProblemUri);
   ```

   ```diff
   -await LaunchAsync(ViewModel.RepositoryLinks.RepositoryUri);
   +await LaunchAsync(ViewModel!.RepositoryLinks.RepositoryUri);
   ```

2. `CS0169` and `Uno0001`: in `src/AppTemplate/Services/Navigation/NavigationService.cs`, compile each part only where it's
   used. Uno ignores `Effect`, so nothing changes there.

   ```diff
   +#if HAS_UNO
        private bool _backRequestedSubscribed;
   +#endif
   ```

   ```diff
        _ => new SlideNavigationTransitionInfo
        {
   +#if !HAS_UNO // Uno doesn't implement Effect
            Effect = isForward
                ? SlideNavigationTransitionEffect.FromRight
                : SlideNavigationTransitionEffect.FromLeft,
   +#endif
        },
   ```

3. `CsWinRT1032`: in `src/AppTemplate.Core/Services/Data/`, create a `List<T>`. For a `[...]` typed as `IReadOnlyList<T>`,
   the compiler makes up a type that CsWinRT can't prepare for a trimmed app. In `SqliteDataService.cs`:

   ```diff
   -return [.. rows.Select(ToModel)];
   +return rows.Select(ToModel).ToList();
   ```

   In `SchemaMigrations.cs`, keep your own steps between the braces:

   ```diff
   -    public static IReadOnlyList<SchemaMigration> All { get; } =
   -    [
   +    public static IReadOnlyList<SchemaMigration> All { get; } = new List<SchemaMigration>
   +    {
            new(1, c => c.Execute(...)),
   -    ];
   +    };
   ```

   Do the same wherever the warning shows up in your own code.

4. `NETSDK1198`: in `src/AppTemplate/AppTemplate.csproj`, add this to the property group that sets `TrimMode`:

   ```xml
   <!-- Uno.Sdk asks for a publish profile named after the platform. A plain `dotnet build` is AnyCPU, which has none. -->
   <NoWarn Condition="'$(Platform)' == 'AnyCPU'">$(NoWarn);NETSDK1198</NoWarn>
   ```

5. `The property 'UseInterpreter' has no effect`, on tvOS: in the same file, delete this group and the comment above it.
   .NET 11 no longer runs Apple TV apps on Mono, so it ignores all three settings.

   ```xml
   <PropertyGroup Condition="'$(IsTvOS)' == 'true'">
       <MtouchUseLlvm>false</MtouchUseLlvm>
       <UseInterpreter>true</UseInterpreter>
       <MtouchInterpreter>all</MtouchInterpreter>
   </PropertyGroup>
   ```

   Debug builds still show this warning, because Uno.Sdk sets the property too
   ([unoplatform/uno#27108](https://github.com/unoplatform/uno/issues/27108)). If you kept `docs/tvos.md`, delete its point
   about the interpreter as well.

6. `UNOB0025`: in `tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj`, add this below
   `UnoDisableUNOB0029Validation`:

   ```xml
   <!-- These tests show no UI, so they run on Uno's reference assemblies and need no runtime package. -->
   <UnoDisableUNOB0025Validation>true</UnoDisableUNOB0025Validation>
   ```

7. In `.claude/skills/run-winui-app/SKILL.md` and `.specify/memory/constitution.md`, change `.NET 10` to `.NET 11`.

## Verify

Delete the `bin` and `obj` folders first, because an incremental build doesn't repeat warnings. Then build each head you
have, for example:

```bash
dotnet build src/AppTemplate/AppTemplate.csproj -f net11.0-desktop
```

None of the codes above should appear. What's left comes from Uno and other packages, such as `IL2026` in `App.xaml.cs`
and, in Debug on Windows, `MSB3277` about SkiaSharp.
