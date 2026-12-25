"""Tests for asc_op.py. Run with: python -m unittest discover -s .github/scripts"""

from __future__ import annotations

import os
import sys
import unittest
from unittest import mock

# Only the jobs that talk to App Store Connect install these.
for package in ("jwt", "requests"):
    sys.modules.setdefault(package, mock.MagicMock())

import asc_op


class GuardTests(unittest.TestCase):
    def guard(self, platform: str | None, versions: list) -> None:
        environment = {"APPSTORE_APP_ID": "1"} | ({"APPSTORE_PLATFORM": platform} if platform else {})
        with (
            mock.patch.dict(os.environ, environment, clear=True),
            mock.patch.object(sys, "argv", ["asc_op.py", "guard"]),
            mock.patch.object(asc_op, "blocking_versions", return_value=versions),
            mock.patch.object(asc_op, "open_review_submissions", return_value=[]),
        ):
            asc_op.main()

    def test_a_blocked_submission_names_the_cancel_action_of_its_own_platform(self):
        in_review = [{"id": "1", "attributes": {"versionString": "1.2.3", "appVersionState": "IN_REVIEW"}}]

        for platform, action in ((None, "appstore-cancel-review"), ("IOS", "appstore-cancel-review"), ("MAC_OS", "macappstore-cancel-review")):
            with self.subTest(platform=platform), self.assertRaises(SystemExit) as stopped:
                self.guard(platform, in_review)
            self.assertIn(f"(action: {action})", str(stopped.exception))

    def test_nothing_in_review_lets_the_release_go_on(self):
        self.guard("MAC_OS", [])


if __name__ == "__main__":
    unittest.main()
