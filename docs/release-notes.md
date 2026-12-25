# Release notes

Every [Release](./release-pipeline.md) run writes down what changed, so you don't have to work it out when a store
asks for "What's new":

- **Changelog:** the [conventional commits](https://www.conventionalcommits.org/) since the previous `v*` tag, grouped
  into breaking changes, features, fixes and performance. Chores, CI, tests, docs and refactors are left out. It
  becomes the body of the draft GitHub Release.
- **Store text:** a short "What's new" for each store, written for the people who use the app and kept within each
  store's limit:

  | Store | File | Limit |
  | --- | --- | --- |
  | Google Play | `play.txt` | 500 characters |
  | Microsoft Store | `msstore.txt` | 1,500 characters |
  | App Store | `appstore.txt` | 4,000 characters |

Find both in the run summary, or download the `release-notes` artifact:

```
CHANGELOG.md
store/en-US/play.txt
store/en-US/msstore.txt
store/en-US/appstore.txt
summary.md
```

Paste the Google Play and App Store text into Play Console and App Store Connect when you approve each release.

**Microsoft Store:** don't paste it into the draft submission the run created. Once you edit an API-created submission
in the Partner Center UI, the API can't commit it anymore, so the `commit-msstore` job fails
(see the [runbook](./release-runbook.md)). Instead:

1. Approve `commit-msstore` and let the release get through certification, then finalize its rollout.
2. Start a new submission in Partner Center, paste `msstore.txt` and submit it.
3. Let it publish before the next release, because a pending submission blocks the next draft.

If the run skipped the Store draft and you upload the bundle by hand, paste the text into that submission.

## Letting Claude write the store text

Without setup, the store text is the list of feature and fix subjects, in English. For friendlier text, in every
language your listing uses:

1. Create an API key at [platform.claude.com](https://platform.claude.com/) and save it as the `ANTHROPIC_API_KEY`
   repository secret.
2. Optionally, set repository variables:
   - `RELEASE_NOTES_LANGUAGES`: comma-separated store languages, such as `en-US,cs-CZ`. Defaults to `en-US`.
   - `RELEASE_NOTES_APP_NAME`: the name Claude uses for the app. Defaults to the repository name.

Claude (`claude-opus-5-5`) gets only the subjects of the user-facing commits. If the call fails, the run falls back
to the plain list and says so in a warning; a release never fails over its notes. Review the text before you paste
it: it's a draft.

## Writing commits that read well

The notes are only as good as the commit subjects. Use `feat:` for something a user can now do and `fix:` for
something that now works, and describe it from the user's side: `fix: Keep the door order after a restart` turns
into a better note than `fix: Persist DoorOrder in FamilyData`.

## Running it locally

```bash
python3 .github/scripts/release_notes.py --version 1.2.3 --out notes --languages en-US,cs-CZ
python3 -m unittest discover -s .github/scripts
```

With `ANTHROPIC_API_KEY` set and `pip install anthropic`, the first command calls Claude as the release does.
