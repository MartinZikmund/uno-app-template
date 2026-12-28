# Checking a change before you merge it

One command runs everything that should be green before a merge:

```bash
pwsh build/check.ps1          # before every merge
pwsh build/check.ps1 -Full    # also the slower platforms and a trimmed release
```

In a private repository it's the only check, because the workflows skip those: Actions minutes cost money there. It needs
[PowerShell 7](https://learn.microsoft.com/powershell/scripting/install/install-powershell), on Windows, macOS or Linux.

## What it checks

<!--#if (xamlStyler)-->
- **XAML formatting**, with the rules from [xaml-styler.md](./xaml-styler.md).
<!--#endif-->
<!--#if (tests)-->
- **Tests:** every test project under `tests/`, also those that aren't in the solution.
<!--#endif-->
- **Builds:** the Windows and desktop versions. An app without those two builds its first platform instead.
- **With `-Full`:** every platform in `TargetFrameworks`.
<!--#if (hasWindows)-->
- **With `-Full` on Windows:** the trimmed Release version that the Microsoft Store gets. It's built, not started, so an app
  that crashes only when trimmed still passes. See [windows-packaging.md](./windows-packaging.md).
<!--#endif-->

The platforms come from the project file, so nothing has to change here when you add or remove one. Run the full check after
changing packages, project files or anything under `Platforms/`.

## Reading the result

It runs every check, even after one failed, and shows the first lines that matter. The full output of each is in
`artifacts/check/`.

| Exit code | Meaning |
|---|---|
| 0 | Everything passed |
| 1 | Something failed |
| 2 | Nothing failed, but something was skipped because it can't run on this computer |

Skipped is not passed, for tests as well as builds. The output says what's missing. Usually it's a workload:
`dotnet workload restore src/AppTemplate.slnx` installs the one of each platform. Without it, a project that references one
with other frameworks fails with NETSDK1005, because then only a single platform can be restored.
<!--#if (hasWasm)-->
WebAssembly also needs `dotnet workload install wasm-tools`.
<!--#endif-->
<!--#if (hasAndroid)-->
Android also needs its SDK. If the build looks in the wrong folder, set the environment variable `AndroidSdkDirectory` to the
right one.
<!--#endif-->
<!--#if (hasWindows)-->
The Windows version can only be built on Windows, so on a Mac or Linux the best result is 2.
<!--#endif-->

## Good to know

<!--#if (xamlStyler)-->
- **It changes none of your files.** `-Fix` formats the XAML files first. To do only that, run `pwsh build/format-xaml.ps1`.
<!--#endif-->
- **It uses the normal `bin` and `obj` folders,** so it's quick after a build of your own, and slow the first time. Close the
  app first, because Windows locks the files of a running one.
- **It leaves other builds alone.** It doesn't stop any process or share MSBuild's servers.
