---
title: Check formatting, tests and builds with one command before a merge
impact: recommended
features: []
platforms: []
---

## Why

The workflows skip pull requests in private repositories, because Actions minutes cost money there. So a private app had no
automatic check at all, and everybody had to remember the right commands.

`pwsh build/check.ps1` now runs them: XAML formatting, all tests, and the Windows and desktop builds. `-Full` adds the app's
other platforms and a trimmed Windows release. See
[local-check.md](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/local-check.md).

It also fixes the documented XAML Styler commands. `dotnet xstyler -r -d ./src` goes through `bin` and `obj` too, where builds
put copies of the XAML files. After a Windows build, the check failed in a correctly formatted app, and the formatting command
rewrote those copies. The styler also rejects files whose line endings aren't the system's. The script accepts both, and keeps them.

## Who is affected

Every app. Skip the parts about XAML Styler if your app doesn't have `Settings.XamlStyler`. If you wrote a check script of your
own, keep it, and only take over what it misses.

## Steps

1. Copy [check.ps1](https://github.com/MartinZikmund/uno-app-template/blob/main/build/check.ps1) and
   [format-xaml.ps1](https://github.com/MartinZikmund/uno-app-template/blob/main/build/format-xaml.ps1) to `build/`. In
   `check.ps1`, replace `AppTemplate` with your app's name, and delete the block from `#if (false)` to `#endif`. It finds the
   platforms and the test projects itself.

2. Copy [local-check.md](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/local-check.md) to `docs/`, delete the
   `<!--#if ...-->` and `<!--#endif-->` lines, and link it from `docs/README.md`.

3. Replace the styler command wherever you documented it, such as `docs/xaml-styler.md`, `AGENTS.md` and the comment that
   `.github/workflows/xaml-style-check.yml` posts:

   ```diff
   -dotnet xstyler -c Settings.XamlStyler -r -d ./src
   +pwsh build/format-xaml.ps1

   -dotnet xstyler -c Settings.XamlStyler -r -d ./src --passive
   +pwsh build/format-xaml.ps1 -Check
   ```

   In `xaml-style-check.yml`, also use the script in the **Run XAML Styler** step, and add it to `paths`. Leave
   `xaml-style-apply.yml` as it is: it runs on branches that may not have the script yet, and nothing is built there.

4. Mention the check where people look before a merge. In `AGENTS.md`, below the test command:

   ```bash
   # Before every merge: formatting, tests and builds in one go. -Full adds the slower platforms and a trimmed release
   pwsh build/check.ps1
   ```

   And in `.github/PULL_REQUEST_TEMPLATE.md`:

   ```diff
   -- [ ] Built and tested on at least one target platform
   +- [ ] `pwsh build/check.ps1` passes, with `-Full` after changes to packages, project files or `Platforms/` (see `docs/local-check.md`)
   +- [ ] Tried the change on at least one target platform
   ```

## Verify

Run `pwsh build/check.ps1`. The last line says `All quick checks passed`, or names what your computer can't check. Then add a
few spaces inside a tag in one of your XAML files and run it again: it names the file and ends with exit code 1.
