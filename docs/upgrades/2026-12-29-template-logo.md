---
title: Keep your own icon, and replace the template's logo if you still have it
impact: recommended
features: []
platforms: []
---

## Why

New apps used to start with Uno Platform's logo as their icon and splash screen. That's somebody else's trademark, and it was
only ever a placeholder. The template now has a logo of its own, and new apps start with that one.

`mzuno-app upgrade --patch` also had to learn something for this. It merged a changed picture like code, which left conflict
markers in SVG files, so the icon didn't load anymore. It now keeps every picture that you've replaced.

## Who is affected

- **Your app has its own icon:** nothing changes, as long as you update the tool first.
- **Your app still has the Uno logo:** the patch replaces it with the template's logo. That's a placeholder too, and it isn't
  yours to ship either. The new one is better all the same: your files match the template's again, so later changes still merge.

## Steps

1. **Update the tool before you patch:**

   ```bash
   dotnet tool update -g MZikmund.UnoApp.Cli
   ```

   The tool brings the template version it upgrades to, so the new one has both the new logo and the code that keeps your
   icon. An older tool that gets a newer template through `--template-source` doesn't warn you. It leaves up to 12 conflicts.
2. Run `mzuno-app upgrade --patch`. It lists the pictures it kept under "Skipped", with "your app has its own picture, so yours
   was kept". There's nothing to do for those. If it kept one because git doesn't track it, because it's read-only or because it
   can't be written, look at that one yourself: it can still be the Uno logo.
3. Look at `git status`. If the patch changed pictures under `src/AppTemplate/Assets` or in
   `src/AppTemplate/Platforms/Desktop/macOS/AppIcon`, your app still had the template's. This also happens for a part of them,
   for example if you replaced the icon but never rendered the one for the Mac. Before your next release, replace them as
   described in [App icon and splash screen](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/app-icon.md).

   To keep the old pictures for now, undo only those changes before you commit. Leave out the second folder if your app doesn't
   have it, because git then changes nothing:

   ```bash
   git restore --staged --worktree src/AppTemplate/Assets src/AppTemplate/Platforms/Desktop/macOS/AppIcon
   ```

4. If the pictures changed and you've built the app before, delete the app project's `obj` folder, `src/AppTemplate/obj` in the
   template. An ordinary build [keeps the old icon](https://github.com/unoplatform/uno.resizetizer/issues/424) of the program
   and the browser tab, in Release too, and `dotnet clean` only covers one platform, configuration and runtime at a time.

By hand, there's nothing to apply. Replace the logo if your app still has one that isn't yours.

If you already have conflicts from an older tool, take your own files back, again without the second folder if there is none:

```bash
git checkout HEAD -- src/AppTemplate/Assets src/AppTemplate/Platforms/Desktop/macOS/AppIcon
```

## Verify

`git diff HEAD --stat -- src/AppTemplate/Assets src/AppTemplate/Platforms/Desktop/macOS/AppIcon` shows no picture that you drew
yourself. Then run the app: the title bar, the About card in Settings and the splash screen show your logo.
