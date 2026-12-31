---
title: Make "Cut release branch" work on GitHub
impact: recommended
features: [packaging]
platforms: []
---

## Why

The **Cut release branch** workflow stopped in its `Preflight` step, also with `dry_run` ticked:

```text
Cannot create commits in this repo because git user name and email are not configured.
```

`nbgv prepare-release` needs a git name and email even when it only shows its plan, and the workflow set them in a later step.
Nothing was pushed when it failed.

## Who is affected

Apps with `.github/workflows/prepare-release.yml`. Skip this if its `Preflight` step already passes.

## Steps

`mzuno-app upgrade --patch` delivers both steps, except where you've changed the same lines.

1. In `.github/workflows/prepare-release.yml`, add this step right before `- name: Preflight`:

   ```yaml
         # nbgv refuses to run without one, even for --what-if.
         - name: Set the git identity
           run: |
             git config user.name  "github-actions[bot]"
             git config user.email "41898282+github-actions[bot]@users.noreply.github.com"
   ```

2. Delete the same two `git config` lines from the `Cut` step.

If your app has `tests/AppTemplate.Core.Tests`, you can also copy
[`Packaging/PrepareReleaseWorkflowTests.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/tests/AppTemplate.Core.Tests/Packaging/PrepareReleaseWorkflowTests.cs).

## Verify

Run **Actions > Cut release branch** with `dry_run` ticked. It succeeds, and its summary names the branch it would create.
