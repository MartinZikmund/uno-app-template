---
title: Keep LF line endings in scripts, and ignore Claude Code's worktrees
impact: recommended
features: []
platforms: []
---

## Why

A Mac or Linux can't run a shell script that has Windows line endings (CRLF). It stops with an error like
``syntax error near unexpected token `$'{\r'' ``. Python and PowerShell scripts with CRLF can't be started by their `#!`
line either.

Without a `.gitattributes`, the line endings depend on the Git settings of whoever commits and checks out a file. Git for
Windows writes CRLF on checkout by default, and a Mac or Linux commits files the way they are. With one, Git stores all
text with LF, and scripts have LF on every computer.

The second change is smaller: Claude Code puts its worktrees in `.claude/worktrees/`, where `git add .` finds them.

## Who is affected

Every app. Scripts are really broken only where Git has them with CRLF. That happens in apps that were created or edited
on Windows with `core.autocrlf` set to `false`, or created on a Mac or Linux from a template package with CRLF. Step 3
finds them.

## Steps

`mzuno-app upgrade --patch` applies steps 1 and 2, except where you've changed the same lines. Do steps 3 and 4 either way.

1. Add `.gitattributes` to the root of the repository. If you have one, put `* text=auto` at its top, because the last
   line that matches a file wins.

   ```gitattributes
   # Git stores text with LF, whatever line endings the computer that commits it uses.
   * text=auto

   # Scripts have LF on disk too, because a Mac or Linux can't start one that has CRLF.
   *.sh text eol=lf
   *.py text eol=lf
   *.ps1 text eol=lf
   ```

   If your app has other scripts, such as one without an extension, add a line for them too.

2. Add this line to `.gitignore`:

   ```gitignore
   .claude/worktrees/
   ```

   And this to `.editorconfig`, after the `[*.sh]` section, so that editors don't bring CRLF back:

   ```ini
   [*.{py,ps1}]
   end_of_line = lf
   ```

3. Commit that, then look for files that Git has with CRLF. In PowerShell:

   ```powershell
   git ls-files --eol | Select-String '^i/(crlf|mixed)'
   ```

   In Bash:

   ```bash
   git ls-files --eol | grep -E '^i/(crlf|mixed)'
   ```

   No output means there's nothing to convert. Otherwise, convert all of them, not only the scripts, or later runs of
   `mzuno-app upgrade --patch` conflict in the others. The commit changes every line of those files, so merge your open
   branches first. In either shell, from the root of the repository and with nothing uncommitted:

   ```bash
   git add --renormalize .
   git commit -m "chore: store text files with LF"
   ```

4. Git leaves files alone that are already checked out, so scripts on your disk may still have CRLF. This replaces them.
   Run it from the root of the repository, in Bash or PowerShell 7:

   ```bash
   git rm -r -q -- ':(attr:eol=lf)' && git checkout HEAD -- ':(attr:eol=lf)'
   ```

   Keep it on one line. If a script has uncommitted changes, the first half stops, and `&&` keeps the second half from
   overwriting them. Do this in every other clone and worktree that you use on a Mac, on Linux or from WSL.

## Verify

- The command from step 3 that looks for CRLF prints nothing.
- `git ls-files --eol ':(attr:eol=lf)'` shows `i/lf` and `w/lf` for every script.
- On a Mac, Linux or in WSL, `bash -n <script>` prints nothing for your `.sh` files. Git Bash accepts CRLF, so it proves
  nothing there.
