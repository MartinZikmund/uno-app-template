"""Tests for release_notes.py. Run with: python -m unittest discover -s .github/scripts"""

from __future__ import annotations

import json
import os
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

import release_notes as rn


def commit(subject: str, body: str = "", sha: str = "abcdef1234") -> rn.Commit:
    return rn.Commit(sha=sha, subject=subject, body=body)


class ParseTests(unittest.TestCase):
    def test_conventional_commit_with_scope(self):
        entry = rn.parse(commit("feat(settings): Add a GitHub link"))
        self.assertEqual((entry.type, entry.scope, entry.description, entry.breaking), ("feat", "settings", "Add a GitHub link", False))

    def test_bang_marks_a_breaking_change(self):
        self.assertTrue(rn.parse(commit("feat!: Drop iOS 15")).breaking)

    def test_breaking_change_footer_marks_a_breaking_change(self):
        self.assertTrue(rn.parse(commit("fix: Rename the setting", "BREAKING CHANGE: the old key is ignored")).breaking)

    def test_hyphenated_breaking_change_footer_marks_a_breaking_change(self):
        self.assertTrue(rn.parse(commit("refactor: Rename the setting", "Why.\n\nBREAKING-CHANGE: the old key is ignored")).breaking)

    def test_mentioning_a_breaking_change_in_prose_does_not_count(self):
        self.assertFalse(rn.parse(commit("fix: Rename the setting", "This is not a BREAKING CHANGE: the old key still works")).breaking)

    def test_non_conventional_subject_is_skipped(self):
        self.assertIsNone(rn.parse(commit("Merge pull request #12 from someone/branch")))


class ChangelogTests(unittest.TestCase):
    def test_groups_user_facing_types_and_drops_the_rest(self):
        entries = [rn.parse(commit(s)) for s in [
            "feat: Add snow", "fix(doors): Keep the order", "perf: Cache previews", "chore: Bump a package", "test: Cover snow",
        ]]

        text = rn.changelog("1.2.3", entries)

        self.assertIn("## v1.2.3", text)
        self.assertIn("### Features\n\n- Add snow (abcdef1)", text)
        self.assertIn("### Fixes\n\n- **doors:** Keep the order (abcdef1)", text)
        self.assertIn("### Performance", text)
        self.assertNotIn("Bump a package", text)
        self.assertNotIn("Cover snow", text)

    def test_breaking_changes_come_first(self):
        entries = [rn.parse(commit("feat: Add snow")), rn.parse(commit("fix!: Change the save format"))]

        text = rn.changelog("1.0.0", entries)

        self.assertLess(text.index("### Breaking changes"), text.index("### Features"))

    def test_the_same_subject_twice_is_listed_once(self):
        # A fix cherry-picked onto a release branch appears on both sides of the range.
        entries = [rn.parse(commit("fix: Keep the order", sha="1111111")), rn.parse(commit("fix: Keep the order", sha="2222222"))]

        self.assertEqual(rn.changelog("1.0.1", entries).count("Keep the order"), 1)

    def test_the_same_description_in_another_scope_or_breaking_is_kept(self):
        entries = [rn.parse(commit(s)) for s in ["fix(android): Correct login", "fix(ios)!: Correct login", "feat(android): Correct login"]]

        text = rn.changelog("1.0.1", entries)

        self.assertEqual(text.count("Correct login"), 3)
        self.assertIn("### Breaking changes\n\n- **ios:** Correct login", text)

    def test_no_user_facing_changes_says_so(self):
        self.assertIn("No user-facing changes", rn.changelog("1.0.1", [rn.parse(commit("chore: Tidy"))]))


class StoreNotesTests(unittest.TestCase):
    def test_fallback_lists_features_then_fixes(self):
        entries = [rn.parse(commit("fix: Keep the door order")), rn.parse(commit("feat: Add snow"))]

        notes = rn.fallback_notes(entries)

        self.assertEqual(notes, "- Add snow\n- Keep the door order")

    def test_fallback_says_the_same_thing_once(self):
        entries = [rn.parse(commit("fix(android): Correct login")), rn.parse(commit("fix(ios): Correct login"))]

        self.assertEqual(rn.fallback_notes(entries), "- Correct login")

    def test_fallback_without_user_facing_changes_mentions_improvements(self):
        self.assertEqual(rn.fallback_notes([rn.parse(commit("chore: Tidy"))]), rn.NO_CHANGES_NOTE)

    def test_fit_keeps_text_within_the_limit(self):
        self.assertEqual(rn.fit("short", 500), "short")

    def test_fit_cuts_at_a_line_boundary(self):
        text = "- first line\n- second line that is long"

        self.assertEqual(rn.fit(text, 20), "- first line")

    def test_fit_cuts_one_long_line_with_an_ellipsis(self):
        cut = rn.fit("x" * 30, 10)

        self.assertEqual(len(cut), 10)
        self.assertTrue(cut.endswith("…"))

    def test_every_store_has_a_limit(self):
        self.assertEqual(rn.STORE_LIMITS, {"play": 500, "msstore": 1500, "appstore": 4000})


class GitTests(unittest.TestCase):
    def test_reads_git_output_as_utf8_whatever_the_locale(self):
        with mock.patch.object(rn.subprocess, "run") as run:
            rn._git("log")

        self.assertEqual(run.call_args.kwargs["encoding"], "utf-8")


class ApiTests(unittest.TestCase):
    def test_gives_up_before_the_job_times_out(self):
        sdk = mock.MagicMock()
        response = sdk.Anthropic.return_value.beta.messages.create.return_value
        response.stop_reason = "end_turn"
        response.content = [mock.Mock(type="text", text=json.dumps({}))]

        with mock.patch.dict(sys.modules, {"anthropic": sdk}):
            rn.ai_notes("App", "1.0.0", [], ["en-US"])

        options = sdk.Anthropic.call_args.kwargs
        self.assertLess(options["timeout"] * (options["max_retries"] + 1), 600)


class PreviousTagTests(unittest.TestCase):
    def test_picks_the_highest_version_below_the_current_one(self):
        tags = ["v0.1.5", "v0.3.60", "v0.2.42", "v0.10.1", "not-a-version"]

        self.assertEqual(rn.previous_tag("0.4.12", tags), "v0.3.60")

    def test_ignores_the_current_version_and_later_ones(self):
        self.assertEqual(rn.previous_tag("0.3.61", ["v0.3.61", "v0.3.60", "v0.4.2"]), "v0.3.60")

    def test_none_for_the_first_release(self):
        self.assertIsNone(rn.previous_tag("0.1.4", []))


class MainTests(unittest.TestCase):
    def test_a_malformed_answer_falls_back_to_the_commit_list(self):
        good = {"play": "a", "msstore": "b", "appstore": "c"}
        answers = [[], {}, {"en-US": "text"}, {"en-US": {"play": "a"}}, {"en-US": good | {"play": 1}}, {"en-US": good | {"play": " "}}]
        for answer in answers:
            with (
                self.subTest(answer=answer),
                tempfile.TemporaryDirectory() as out,
                mock.patch.dict(os.environ, {"ANTHROPIC_API_KEY": "not-a-key"}),
                mock.patch.object(rn, "_git", return_value=""),
                mock.patch.object(rn, "ai_notes", return_value=answer),
                mock.patch("sys.argv", ["release_notes.py", "--version", "1.0.0", "--out", out]),
                mock.patch("builtins.print"),
            ):
                self.assertEqual(rn.main(), 0)
                self.assertEqual((Path(out) / "store/en-US/play.txt").read_text(encoding="utf-8"), rn.NO_CHANGES_NOTE)


if __name__ == "__main__":
    unittest.main()
