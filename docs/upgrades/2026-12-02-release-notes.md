---
title: Releases write a changelog and store "What's new" text
impact: optional
features: [packaging]
platforms: []
---

## Why

Releases staged every store submission, but the draft GitHub Release only said "Automated release from
`release/vX.Y`" and the stores' "What's new" fields were written by hand. A Release run now writes a changelog from
the conventional commits since the previous tag, plus a "What's new" for each store within its character limit,
optionally written by Claude.

## Who is affected

Apps with the release workflows (`packaging`). Skip this if `.github/workflows/release.yml` doesn't exist.

## Steps

1. Copy [`.github/scripts/release_notes.py`](https://github.com/MartinZikmund/uno-app-template/blob/main/.github/scripts/release_notes.py)
   and [`.github/scripts/test_release_notes.py`](https://github.com/MartinZikmund/uno-app-template/blob/main/.github/scripts/test_release_notes.py).
2. In `.github/workflows/release.yml`, add the `release-notes` job before the build jobs, add `release-notes` to
   `publish-github-release`'s `needs`, and replace its "Create or update the GitHub Release" step with the one that
   downloads the `release-notes` artifact and uses `--notes-file`. Copy all three from
   [the template's release.yml](https://github.com/MartinZikmund/uno-app-template/blob/main/.github/workflows/release.yml).
3. In `.github/workflows/ci.yml`, add the "Release notes script tests" step to the `guards` job.
4. Copy [`docs/release-notes.md`](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/release-notes.md)
   and link it from `docs/README.md`.
5. Optional, needs a secret: for Claude-written store text, add the `ANTHROPIC_API_KEY` secret and, if your listing
   isn't English-only, the `RELEASE_NOTES_LANGUAGES` variable.

## Verify

`python3 -m unittest discover -s .github/scripts` passes, and
`python3 .github/scripts/release_notes.py --version 9.9.9 --out notes` writes `notes/CHANGELOG.md` listing your
recent `feat:` and `fix:` commits.
