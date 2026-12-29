# Creating an app with the wizard

You want a new Uno app with only the parts you need. There are four ways in, and they all produce the same output
because they all run the same template.

## In your browser

```bash
dotnet tool install -g MZikmund.UnoApp.Cli
mzuno-app wizard
```

This opens a local page. The only thing it needs from you is a name. Everything else has a default, and these steps change it:

| Step | What you pick |
|---|---|
| Your app | The name, and what to start from |
| App shell | The navigation around the pages, with a drawing of each one |
| Platforms | Where the app runs, with a drawing of the devices |
| Features | What comes with it |
| Details | The display name, application id and the like, with a preview of what people see. All optional |
| Finish | An overview, the folder, and **Create app**, which writes the app to disk and says how to build it |

You can open the steps in any order. The command that does the same thing is next to them, ready to copy, or on the last
step in a narrow window. The page is served by a local server bound to loopback, reachable only from the browser tab it opened,
and it stops when you press Ctrl+C.

### Starting points

A starting point sets the platforms and the features, and nothing else:

| Starting point | Platforms | Features |
|---|---|---|
| Everything | All | All |
| Minimal | All | Unit tests and CI workflows |
| Windows only | Windows | All except the Mac App Store |
| Phones and tablets | Android, iOS | All except the Mac App Store |

Once you change something, your choices become **Your own mix**. It stays in the list, so you can try a starting point and go
back. They're defined under `startingPoints` in [`wizard.json`](../.template.config/wizard.json).

### Pull request previews

Each pull request on the template repository gets a hosted copy of the wizard at a stable address, posted as a comment
by [`template-wizard-preview.yml`](../.github/workflows/template-wizard-preview.yml). It sits next to the app's own
preview and uses its own Cloudflare Worker, `uno-app-wizard`.

The preview is read-only. It has no server, so `mzuno-app write-preview` adds `api/manifest.json` and `api/info.json` to
the published UI as plain files, built from the same config the tool reads. The info file sets `canCreate` to false,
which replaces **Create app**, the output folder and the git option with the commands to run yourself. Every step still works.

Nothing is served at the Worker's own address, only at each preview's alias. The first run creates the Worker with a
deploy, and later runs only upload versions. This needs no extra secrets beyond the app preview's
`CLOUDFLARE_API_TOKEN` and `CLOUDFLARE_ACCOUNT_ID`. Apps created from the template get none of this.

## In your terminal

```bash
mzuno-app new              # asks for name, identity, platforms and features
```

Anything you pass isn't asked again, and `--yes` skips the questions entirely, which suits scripts and agents:

```bash
mzuno-app new Contoso --yes --platforms windows,desktop --without rating,spec-kit --app-id com.contoso.app
```

`--shell` picks the navigation around the pages, such as `--shell top`. [shells.md](./shells.md) says which one fits which
app. `mzuno-app new --help` has the rest.

Unless you pass `--no-git`, the tool also creates a git repository with an initial commit. `mzuno-app features` lists
everything you can pick, and `--dry-run` prints the `dotnet new` command instead of running it.

## With plain `dotnet new`

```bash
dotnet new install MZikmund.UnoApp.Templates
dotnet new mzuno-app -n Contoso --platforms windows --platforms desktop --rating false
```

Every feature is on by default, so you turn off what you don't want, and the shell is `left`.
`dotnet new mzuno-app --help` lists the options.
This route doesn't create a git repository, though the app builds without one. It also doesn't check your values the
way the wizards do:

- **Name:** use letters, digits and dots, with a letter first in each part. A hyphen, a space or a part that starts with
  a digit also works, but code and files get an underscore: `-n Contoso-Photos` gives you `Contoso_Photos`. A C# keyword
  or a name the app's code uses, such as `Contoso.Windows` or `Task`, doesn't compile. The wizards refuse those and say why.
- **Application id:** the default comes from the name, with an `x` before a leading digit: `com.example.x2048game`. Pass
  `--app-id` if the name is a Java keyword, such as `Switch`, or the Android app doesn't build.
- **Display name and publisher:** a `&` or a quote in `--title` or `--publisher` produces files that won't parse.

## In Visual Studio or Rider

After `dotnet new install`, the template appears in **Create a new project**. Search for "Uno App" or filter by the
"Uno Platform" tag. The options show up as a form on the "Additional information" page. It's a flat list, so it doesn't
explain dependencies. Switching off **Dialog services** while **File logging** is on just keeps the dialogs,
because the log's error dialog needs them.

## What depends on what

| Feature | Also includes |
|---|---|
| File logging | Dialog services |
| Spec Kit | Coding agent guidance |

The wizards show this as you pick. Plain `dotnet new` applies the same rule without comment.

## After creating

Your app's `README.md` lists what to do before a first release. `.template-state.json` records your choices: keep it
committed, because [upgrading later](./template-upgrades.md) depends on it.
