# XAML Styler

XAML formatting is kept consistent with [XAML Styler](https://github.com/Xavalon/XamlStyler), pinned as a local dotnet tool. The [`Settings.XamlStyler`](../Settings.XamlStyler) file at the repository root holds the rules (aligned with the Uno Platform and Windows Community Toolkit conventions).

From the repository root, format all XAML files under `src/`:

```bash
pwsh build/format-xaml.ps1
```

Or verify formatting without writing changes:

```bash
pwsh build/format-xaml.ps1 -Check
```

Don't run `dotnet xstyler -r -d ./src` yourself. Builds put copies of the XAML files into `bin` and `obj`, and the styler
can't skip a folder: it would report them as badly formatted, or rewrite them. The script leaves those folders out. Without
[PowerShell 7](https://learn.microsoft.com/powershell/scripting/install/install-powershell), let Git list the files:

```bash
dotnet xstyler -c Settings.XamlStyler -f "$(git ls-files --cached --others --exclude-standard 'src/*.xaml' | paste -sd, -)"
```

## Line endings

The check accepts any line endings. Formatting writes the ones of your system: CRLF on Windows, LF everywhere else. With
`core.autocrlf` set to `true`, the default of Git for Windows, Git converts them back and shows only real changes. Without it,
Git shows a whole file as changed when its line endings were different before.

## Enforcement

Formatting is enforced on every pull request by the **XAML Style Check** workflow
(`.github/workflows/xaml-style-check.yml`). If a PR contains
unformatted XAML, the check fails, uploads a `xaml-style-patch` artifact, and comments with how to fix it:

- **Branches in this repo:** comment `/apply-xaml-style` on the PR and a bot
  (`.github/workflows/xaml-style-apply.yml`) formats the XAML and
  pushes `chore: Apply XAML styler` to the PR branch.
- **Forks:** download the `xaml-style-patch` artifact and apply it locally (`git apply xaml-style.patch`),
  or just re-run the formatter command above and commit the result.

Running the formatter before committing is cheaper than either. It rewrites the BOM, attribute
order, and comment spacing, so a file that looks untouched can still drift.
