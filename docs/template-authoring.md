# Working on the template

This repository is a working app and the source of the template at the same time. There's no separate template
folder: you build, run and debug `src/` as normal, and generation carves optional parts out of it. Everything compiles
with every feature on, so markers live in comments.

The agent-facing rules, including the marker syntax table, are in
[`.claude/rules/template-upgrades.md`](../.claude/rules/template-upgrades.md).

## How the pieces fit

| Path | What it is |
|---|---|
| `.template.config/template.json` | The template: parameters, which files each feature removes, and marker syntax per file type |
| `.template.config/dotnetcli.host.json` | CLI option names, such as `--display-request` |
| `.template.config/icon.png` | The logo in Visual Studio's dialog and of both NuGet packages. See [The logo](#the-logo) |
| `.template.config/ide.host.json` | What the Visual Studio dialog shows |
| `src/AppTemplate/Shells/` | Every app shell. An app gets the one it chose |
| `.template.config/wizard.json` | How the wizards group features, which features require others, and the visual wizard's starting points and icons |
| `template/overlay/` | Files only an app receives: its own `README.md`, `.template-state.json`, the license notice |
| `template/variants/` | Whole-file replacements for one combination of options, when markers won't do. `dotnet-tools.json` is strict JSON that Dependabot parses, so comments are out |
| `tools/TemplatePack/` | Packs the repository root as `MZikmund.UnoApp.Templates` and stamps the version into the state file |
| `tools/Wizard.Core/` | Selection rules, manifest, state file and upgrade note parsing. Shared by CLI and UI |
| `tools/Wizard.Cli/` | The `mzuno-app` tool, including the local server for the visual wizard |
| `tools/Wizard.Ui/` | The visual wizard, an Uno WebAssembly app. It has its own `global.json`, so its Uno.Sdk can move separately from the apps |
| `docs/upgrades/` | One note per change that apps need to act on |
| `tests/Template.SelfTests/` | Fast tests of the build machinery and `Wizard.Core` |
| `tests/Template.GenerationTests/` | Packs the real template, generates apps, runs the real tool, and compiles the output |

## Adding a feature

Say you're adding a "Telemetry" service that apps can leave out.

1. **Declare it.** In `template.json`, add a parameter under `symbols`. The `replaces` line records the choice in the
   state file:

   ```json
   "telemetry": {
     "type": "parameter",
     "datatype": "bool",
     "displayName": "Telemetry",
     "description": "One sentence about what you get.",
     "defaultValue": "true",
     "replaces": "__opt_telemetry__"
   }
   ```

2. **Register it** in four more places. `RealConfig_*` tests fail if you forget one:
   - `dotnetcli.host.json`: `"telemetry": { "longName": "telemetry", "shortName": "" }`
   - `ide.host.json`: `{ "id": "telemetry", "isVisible": true }`
   - `wizard.json`: add it to a group's `features`, to `icons`, and to `requires` if it needs another feature
   - `template/overlay/.template-state.json`: `"telemetry": "__opt_telemetry__"`

   The icon is a character of the symbol font, such as `"telemetry": "\uE9D9"`. Pick one that no other feature has from the
   [list of Segoe Fluent Icons](https://learn.microsoft.com/windows/apps/design/style/segoe-fluent-icons-font). In a
   browser the wizard uses Uno's version of that font, which has only some of them, so a test looks it up there. A feature
   without an icon gets a neutral one, but the test fails.

3. **Remove its files when off.** Add to `modifiers` in `template.json`:

   ```json
   { "condition": "(!telemetry)", "exclude": [ "src/AppTemplate/Services/Telemetry/**" ] }
   ```

4. **Mark its lines in shared files**, such as the registration in `App.xaml.cs`, its strings in **both** `.resw` files
   and its package references:

   ```csharp
   //#if (telemetry)
   services.AddSingleton<ITelemetry, Telemetry>();
   //#endif
   ```

5. **Add test rows.** One in `FeatureOff_RemovesItsTraces` and one in `FeatureOff_Builds`. If it has docs, mark the
   links to them so they don't dangle when it's off.

6. **Look at it in the wizards.** They read the template's config, so there's nothing to build. Check that the name and
   the sentence make sense to somebody who doesn't know the feature, and decide about the `startingPoints` in `wizard.json`:
   - "Everything" picks it up on its own.
   - "Windows only" and "Phones and tablets" do too, so list it in their `without` if it makes no sense there.
   - "Minimal" only has what its `features` list, so add it there if not even the smallest app can do without it.

   A test compares every option in `template.json` with what the visual wizard shows. It fails for an option of a kind
   the wizards have no control for, such as a number.

7. **Write an upgrade note** with `features: []`. `mzuno-app upgrade` shows a note only to apps that have one of its
   features, and no app has yours yet, so with `[telemetry]` nobody would see it. In the note:
   - say under "Who is affected" who can skip it, such as apps that already have something like it
   - end the steps with setting `"telemetry": "True"` in `.template-state.json`, or `"False"` to stay without it. Later
     patches and notes go by that.

   A test looks for `"telemetry": "True"` in a note that doesn't list the feature. A later note about a change to it does get
   `features: [telemetry]`, because it's only for the apps that have it.

An option that isn't a feature works the same way. A text or a choice of one appears under **Details** in the visual wizard,
and as an option of `mzuno-app new` with the name from `dotnetcli.host.json`.

If your feature needs another one, use a computed symbol, as `useDialogs` does with `(dialogs || fileLogging)`, and
test both directions, as `FileLoggingOn_KeepsDialogsEvenWhenTurnedOff` and `FileLoggingOff_DropsDialogsWhenTurnedOff` do.

## Adding a platform

It's one more choice of the `platforms` parameter in `template.json`, with its head and its files. For the visual wizard,
draw its devices as `PlatformDrawing.{choice}` in `tools/Wizard.Ui/Themes/PlatformDrawings.xaml`. The comment at the top says
how big the drawing is and which brushes to use. Leave out the logo of whoever makes the platform, because most of them
have rules for that. A platform without a drawing gets a neutral one, but a test fails.

It needs an upgrade note too, with `platforms: []`. End the steps with adding the platform to `platforms` in
`.template-state.json`, because later notes about it only reach the apps that have it there.

## Adding a shell

A new app picks one shell, and this repository compiles them all. Say you're adding a "Rail" shell.

1. **Write it** as described in [shells.md](./shells.md#write-your-own-shell): `RailShell.xaml` and `RailShell.xaml.cs` in
   `src/AppTemplate/Shells/`. The name has to end in `Shell`, because tests find it by that.
2. **Offer it.** In `template.json`, add it at the end of the `shell` parameter's `choices`, with a computed symbol for the
   markers and a modifier that removes its files:

   ```json
   { "choice": "rail", "displayName": "Rail", "description": "One sentence about what it looks like and fits." }
   ```

   ```json
   "railShell": { "type": "computed", "value": "(shell == rail)" }
   ```

   ```json
   { "condition": "(!railShell)", "exclude": [ "src/AppTemplate/Shells/RailShell.*" ] }
   ```

   Name the choice after the file, such as `store-bar` for `StoreBarShell.xaml`. `mzuno-app adopt` recognizes an app's
   shell by that. Renaming or removing a choice later stops `mzuno-app upgrade --patch` in every app that has it, until its
   owner enters another one, so the upgrade note has to say which.

   The wizards, Visual Studio and the state file get it from there.
3. **Draw it.** Add a `ShellDrawing.rail` template to `tools/Wizard.Ui/Themes/ShellDrawings.xaml`, named after the
   `choice`. It's a small picture of the shell in a window and on a phone, made of a few paths, and the comment at the top
   says how big it is and which brushes to use. The visual wizard shows a neutral picture for a shell without one, but a
   test fails.
4. **Register it** in `App.xaml.cs`, after the others:

   ```csharp
   //#if (railShell)
   services.AddScoped<IShell, RailShell>();
   //#endif
   ```

5. **Add its line** to `_shells` in `tests/Template.GenerationTests/ShellTests.cs`. That checks that an app with it has
   nothing of the others, and that with every option off, it compiles and its own tests pass.
6. **Add its row** to both tables in [shells.md](./shells.md), and write an upgrade note.

If a shell needs a control of its own, put it next to the shell and name it after it, such as `RailShellButton`, so the
modifier covers it. If it doesn't use one of the shared parts, exclude that part for it too. If it listens for ⌘ itself,
use `Keyboard` in `AppTemplate.Core`, and add your shell to the condition that leaves `Keyboard.cs` out.

**To run one,** build the Dev channel and choose it in **Settings > Shell**, then restart. That card and
`RepositoryShells.cs` exist only here. For one start, pass the name on the command line instead: `--shell=RailShell`.

Every pull request [starts the Windows app](./windows-packaging.md#starting-the-app-on-every-pull-request) once with each
shell and opens Settings. That finds a shell that doesn't start, not one that looks wrong, so try yours yourself, on every kind
of head.

## Testing

```bash
# Seconds to a couple of minutes: selection rules, state, gate, note parsing
dotnet test tests/Template.SelfTests/Template.SelfTests.csproj

# A few minutes: generated output, leaks, leftover markers, dead links, the tool and upgrade merges
dotnet test tests/Template.GenerationTests/Template.GenerationTests.csproj --filter "TestCategory!=Build"

# Slow: compiles the feature matrix. Needs the android and wasm-tools workloads
dotnet test tests/Template.GenerationTests/Template.GenerationTests.csproj --filter "TestCategory=Build"
```

The generation tests run side by side, so give every app and package a name that no other test uses. A test needs
`[DoNotParallelize]` if it compiles an app or changes a folder that others use too.

To try the tool from source without packing the UI:

```bash
dotnet pack tools/TemplatePack/MZikmund.UnoApp.Templates.csproj -o artifacts
dotnet run --project tools/Wizard.Cli/MZikmund.UnoApp.Cli.csproj -- new MyApp --template-source artifacts/MZikmund.UnoApp.Templates.<version>.nupkg
```

The same package works with plain `dotnet new`:

```bash
dotnet new install artifacts/MZikmund.UnoApp.Templates.<version>.nupkg
dotnet new mzuno-app -n MyApp
```

The package takes its file list from git, so keys, build output and anything else git doesn't track can't get in. Two
things follow from that:

- **A new file has to be added with `git add` before you pack**, or before you run the generation tests, which pack too.
  It doesn't have to be committed. The pack warns about new files it left out.
- **Packing needs git and a repository.** In an unpacked source zip, run `git init` and `git add .` first.

A tracked file that apps shouldn't get goes on the `_LeftOut` list in `tools/TemplatePack/MZikmund.UnoApp.Templates.csproj`,
or in `exclude` in `template.json`.

Don't run `dotnet new install` on the repository folder. Packing is what puts the version and the upgrade notes into
`.template-state.json`, so the app would keep the placeholders and `mzuno-app upgrade` couldn't use them. The engine also
picks up the template from every worktree inside the folder, such as those in `.claude/worktrees`, and may generate the app
from one of those. If you did install the folder, `dotnet new uninstall <folder>` removes it.

To work on the visual wizard, publish it and point the tool at the result. Publishing needs the `wasm-tools` workload:

```bash
cd tools/Wizard.Ui
dotnet publish Wizard.Ui.csproj -c Release -f net11.0-browserwasm -o ../../artifacts/ui
cd ../..
dotnet run --project tools/Wizard.Cli/MZikmund.UnoApp.Cli.csproj -- wizard --ui-root artifacts/ui/wwwroot --template-source artifacts/MZikmund.UnoApp.Templates.<version>.nupkg
```

Its steps are in `tools/Wizard.Ui/Steps/`, and `WizardViewModel` decides what they show. The view model uses no UI types, so
`tests/Template.SelfTests` covers it. Look at the pages at 390, 800, 1180 and 1600 wide, in light, dark and high contrast, and
with the keyboard alone. Every pull request gets [a hosted copy](./template-wizard.md#pull-request-previews) for that.

## Releasing

Both packages share the repository's `version.json`. Run the **Template Package** workflow by hand with `publish`
ticked. Publish from a `release/v*` branch to get a stable version number.

Publishing uses [Trusted Publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing), so no API key is
stored anywhere. The `publish` job swaps a GitHub token for a NuGet key that lasts an hour. It needs this setup once:

1. On nuget.org, open your username, then **Trusted Publishing**, and add a policy owned by the account that will own
   the `MZikmund.UnoApp.*` packages. Its scope has to allow new packages, because the first publish creates both.

   | Field | Value |
   |---|---|
   | Repository Owner | `MartinZikmund` |
   | Repository | `uno-app-template` |
   | Workflow File | `template-package.yml` |
   | Environment | `nuget-publish` |

2. In the GitHub repository, add a `NUGET_USER` secret holding that nuget.org profile name, not an email address.

GitHub creates the `nuget-publish` environment on the first run. To control who can publish and from where, add required
reviewers and deployment branches to it under **Settings > Environments**.

Renaming the workflow file or the environment breaks publishing until the policy matches again.

`mzuno-app upgrade --patch` regenerates an app's old template version from NuGet, so a version an app was created from
must stay published. Apps made from an unpublished build need `--from-source <path to that .nupkg>`.

## Things the engine will do to you

These all came up while building this, and the generation tests guard against each one:

- **Plain `#if DEBUG` gets evaluated and stripped** under the engine's default C# rules, silently dropping the Debug
  branch. `template.json` restricts C# to `//#if` for this reason.
- **An MSBuild `Condition` without a `$(...)` counts as the template's own.** The engine compares `'%(Extension)' == '.pdb'`
  as plain text, finds it false and drops the element, and the generated app builds as if it was never there. When the text
  comes out true, only the condition goes. Filter with an item function instead, as `ExcludeNativeSymbolsFromPublish` does.
- **NuGet reads an extensionless `PackagePath` as a folder.** `_headers` became a folder with the file buried inside, so
  the pack gives every file a folder path and a test looks for nesting. `LICENSE` once did the same, so it stays out of the
  pack and the overlay carries a copy.
- **`sourceName` rewrites `AppTemplate` everywhere**, including inside your own package names and the template's identity.
- **A symbol's `replaces` applies to every file.** Replacing the repository slug globally also rewrote links back to the
  template, which is why `githubDiscussions` replaces only the discussions URL. `workerName` has the same problem,
  since `app-template` is inside `uno-app-template`, so its `onlyIf` lists the contexts it may replace in. Writing the
  Worker's name any other way leaves it unchanged in generated apps.
- **An MSBuild file above the repository can reach projects outside `src/`,** so `tests/` and `tools/` opt out.
- **NuGet also drops a `.nupkg` nested in a package by default,** which only installing the real tool reveals. The
  **Template Package** workflow does that.
- **Git's global config can break `--patch`.** `diff.noprefix`, `commit.gpgsign` and global hooks all did, so the
  temporary repository ignores it. Line endings come from what git has for each file in the app.
- **`git apply` exits 0 and does nothing** for paths outside the current folder, so it runs from the repository top with
  `--directory`.

## The logo

The app's own icon, `src/AppTemplate/Assets/Icons/icon_foreground.svg`, is the template's logo everywhere: the README shows
that file, and the wizard's header, loading screen and favicon are built from the app's SVGs. If you change it, follow
[app-icon.md](./app-icon.md) as an app would, and also replace `.template.config/icon.png`. The web build makes one of the right
size, 128 pixels:

```bash
dotnet build src/AppTemplate/AppTemplate.csproj -f net11.0-browserwasm -p:AppChannel=Prod
cp src/AppTemplate/obj/Debug/net11.0-browserwasm/unoresizetizer/AppIcons/icon_transparent-128.png .template.config/icon.png
```

`mzuno-app upgrade --patch` keeps the pictures an app has replaced, so a new logo only reaches apps that still have the old one.
