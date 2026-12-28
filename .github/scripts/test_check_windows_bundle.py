"""Tests for check_windows_bundle.py. Run with: python -m unittest discover -s .github/scripts"""

from __future__ import annotations

import contextlib
import io
import tempfile
import unittest
import zipfile
from pathlib import Path

import check_windows_bundle as check

RUNTIME = '<PackageDependency Name="Microsoft.WindowsAppRuntime.2" MinVersion="2.5.1.0" />'


def package(
    files: dict[str, int] | None = None, *, projection: int | None = 800_000, dependencies: str = RUNTIME, image: str = "splash_screen.png"
) -> bytes:
    """An .msix with a healthy app's files. `files` adds more, as name -> size."""
    contents = {"AppTemplate.exe": 100, "splash_screen.scale-100.png": 100, **(files or {})}
    if projection is not None:
        contents[check.PROJECTION] = projection
    buffer = io.BytesIO()
    with zipfile.ZipFile(buffer, "w", zipfile.ZIP_DEFLATED) as z:
        z.writestr("AppxManifest.xml", f'<Package><Dependencies>{dependencies}</Dependencies><SplashScreen Image="{image}" /></Package>')
        for name, size in contents.items():
            z.writestr(name, bytes(size))
    return buffer.getvalue()


class BundleTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.bundle = Path(folder.name) / "App.msixbundle"

    def problems(self, *packages: bytes, version: str = "1.2.3.0", expected: str = "1.2.3.0") -> list[str]:
        with zipfile.ZipFile(self.bundle, "w") as z:
            z.writestr("AppxMetadata/AppxBundleManifest.xml", f'<Bundle><Identity Name="App" Version="{version}" /></Bundle>')
            for index, content in enumerate(packages):
                z.writestr(f"App_{index}.msix", content)
        with contextlib.redirect_stdout(io.StringIO()):
            return check.check_bundle(self.bundle, expected)

    def test_a_healthy_bundle_has_no_problems(self):
        self.assertEqual(self.problems(package(), package()), [])

    def test_an_untrimmed_package_is_reported(self):
        [problem] = self.problems(package(projection=59_000_000))
        self.assertIn("isn't trimmed", problem)
        self.assertIn(check.PROJECTION, problem)

    def test_every_package_is_checked(self):
        [problem] = self.problems(package(), package(projection=59_000_000))
        self.assertIn("App_1.msix", problem)

    # Otherwise the check would quietly stop working the day the file is renamed.
    def test_a_missing_projection_is_reported(self):
        [problem] = self.problems(package(projection=None))
        self.assertIn("can't tell", problem)

    def test_pruned_files_that_came_back_are_reported_with_their_package(self):
        problems = self.problems(package({"libSkiaSharp.dll": 10, "runtimes/onnxruntime.dll": 10}))
        self.assertEqual(len(problems), 2)
        self.assertTrue(any("libSkiaSharp.dll" in p and "SkiaSharp.NativeAssets" in p for p in problems))
        self.assertTrue(any("onnxruntime.dll" in p and "Microsoft.WindowsAppSDK.ML" in p for p in problems))

    def test_the_message_says_what_to_change_when_the_app_needs_the_file(self):
        [problem] = self.problems(package({"libSkiaSharp.dll": 10}))
        self.assertIn("PrunePackageReference", problem)
        self.assertIn("PRUNED_FILES", problem)

    def test_a_missing_runtime_dependency_is_reported(self):
        [problem] = self.problems(package(dependencies=""))
        self.assertIn("Windows App Runtime", problem)

    def test_an_image_the_package_lacks_is_reported(self):
        [problem] = self.problems(package(image="Assets\\missing.png"))
        self.assertIn("Assets\\missing.png", problem)

    def test_all_problems_are_reported_at_once(self):
        self.assertEqual(len(self.problems(package({"libSkiaSharp.dll": 10}, projection=59_000_000, dependencies=""))), 3)

    def test_an_unexpected_version_is_reported(self):
        [problem] = self.problems(package(), version="1.2.4.0")
        self.assertIn("1.2.4.0", problem)

    def test_a_revision_the_store_rejects_is_reported(self):
        [problem] = self.problems(package(), version="1.2.3.4", expected="1.2.3.4")
        self.assertIn("X.Y.Z.0", problem)

    def test_a_bundle_without_packages_is_reported(self):
        [problem] = self.problems()
        self.assertIn("no .msix", problem)


if __name__ == "__main__":
    unittest.main()
