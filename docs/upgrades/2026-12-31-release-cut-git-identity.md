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

If `main` only takes pull requests, the workflow opens one for `main`'s next version. GitHub doesn't let Actions do that unless
you allow it in the settings, and then the workflow stopped halfway: with a release branch, but without starting the release.
Now it gives you the link to open the pull request yourself, and starts the release.

## Who is affected

Apps with `.github/workflows/prepare-release.yml`. If its `Preflight` step already
passes, skip steps 1 and 2, but still do step 3.

## Steps

`mzuno-app upgrade --patch` delivers these steps, except where you've changed the same lines.

1. In `.github/workflows/prepare-release.yml`, add this step right before `- name: Preflight`:

   ```yaml
         # nbgv refuses to run without one, even for --what-if.
         - name: Set the git identity
           run: |
             git config user.name  "github-actions[bot]"
             git config user.email "41898282+github-actions[bot]@users.noreply.github.com"
   ```

2. Delete the same two `git config` lines from the `Cut` step.

3. In the step `Push main's version bump`, replace

   ```yaml
               gh pr create --base main --head "$b" \
                 --title "chore: bump main after cutting $RELEASE_BRANCH" \
                 --body "Opened by the **Cut release branch** workflow. See docs/versioning.md."
               echo "mode=pull request" >> "$GITHUB_OUTPUT"
   ```

   with

   ```yaml
               if gh pr create --base main --head "$b" \
                 --title "chore: bump main after cutting $RELEASE_BRANCH" \
                 --body "Opened by the **Cut release branch** workflow. See docs/versioning.md."; then
                 echo "mode=pull request" >> "$GITHUB_OUTPUT"
               else
                 # Repositories don't let Actions open pull requests by default. The release can still start.
                 echo "::warning::Could not open that PR. Open it yourself: $GITHUB_SERVER_URL/$GITHUB_REPOSITORY/compare/main...$b?expand=1"
                 echo "mode=branch $b, open its pull request yourself" >> "$GITHUB_OUTPUT"
               fi
   ```

If your app has `tests/AppTemplate.Core.Tests`, you can also copy
[`Packaging/PrepareReleaseWorkflowTests.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/tests/AppTemplate.Core.Tests/Packaging/PrepareReleaseWorkflowTests.cs).

## Verify

Run **Actions > Cut release branch** with `dry_run` ticked. It succeeds, and its summary names the branch it would create.
