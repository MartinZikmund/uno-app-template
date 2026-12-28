#!/usr/bin/env python3
"""Checks a finished .msixbundle for what a green build hides and only the Store or a customer finds.

For every package in the bundle:
  - it was trimmed. An untrimmed one still builds and runs, at about three times the size.
  - it holds none of the files that PrunePackageReference in the app project keeps out.
  - it depends on the Windows App Runtime.
  - it holds every image its manifest names. Partner Center rejects it otherwise.
For the bundle: its version is the expected one, and one the Store accepts.

Usage:
  check_windows_bundle.py App_1.2.3.msixbundle --version 1.2.3.0
"""

from __future__ import annotations

import argparse
import io
import re
import sys
import zipfile
from pathlib import Path

# .NET's projection of the whole Windows SDK. Every WinUI app has it, and no app uses more than a sliver of it:
# about 1 MB trimmed, 25 to 60 MB untrimmed.
PROJECTION = "Microsoft.Windows.SDK.NET.dll"
PROJECTION_LIMIT = 10_000_000

# File -> the packages the app project prunes to keep it out. Matches the PrunePackageReference items there.
PRUNED_FILES = {
    "libSkiaSharp.dll": "SkiaSharp.NativeAssets.Win32 and SkiaSharp.NativeAssets.WinUI",
    "libGLESv2.dll": "SkiaSharp.NativeAssets.WinUI",
    "onnxruntime.dll": "Microsoft.WindowsAppSDK.ML and Microsoft.Windows.AI.MachineLearning",
    "DirectML.dll": "Microsoft.WindowsAppSDK.ML and Microsoft.Windows.AI.MachineLearning",
}


def check_package(name: str, package: zipfile.ZipFile) -> list[str]:
    problems = []
    manifest = package.read("AppxManifest.xml").decode("utf-8", "replace")
    sizes = {info.filename.lower(): info.file_size for info in package.infolist()}
    by_file_name = {path.rsplit("/", 1)[-1]: size for path, size in sizes.items()}

    projection = by_file_name.get(PROJECTION.lower())
    if projection is None:
        problems.append(
            f"{name}: can't tell whether it was trimmed, because it has no {PROJECTION}. Pick another file that only "
            "trimming makes small, and set it as PROJECTION in .github/scripts/check_windows_bundle.py.")
    elif projection > PROJECTION_LIMIT:
        problems.append(
            f"{name} isn't trimmed: {PROJECTION} has {projection / 1e6:.1f} MB, and about 1 MB when it is. Check that the "
            "publish still picks up Properties/PublishProfiles/win-<arch>.pubxml, which sets PublishTrimmed.")

    for file, packages in PRUNED_FILES.items():
        if file.lower() in by_file_name:
            problems.append(
                f"{name}: {file} is back ({by_file_name[file.lower()] / 1e6:.1f} MB). PrunePackageReference in the app "
                f"project should keep out {packages}. If the app uses it now, remove those lines there and the file from "
                "PRUNED_FILES in .github/scripts/check_windows_bundle.py.")

    if not re.search(r'<PackageDependency[^>]*Name="Microsoft\.WindowsAppRuntime\.', manifest):
        problems.append(
            f"{name} doesn't depend on the Windows App Runtime. Either WindowsAppSDKSelfContained put the whole runtime "
            "into the package, or the app would crash at startup.")

    # An image may be stored with qualifiers: splash_screen.scale-100.png.
    images = set(re.findall(r'="([^"]+\.png)"', manifest) + re.findall(r">([^<]+\.png)<", manifest))
    for image in sorted(images):
        stem = image.replace("\\", "/").lower()[: -len("png")]
        if not any(path.startswith(stem) and path.endswith(".png") for path in sizes):
            problems.append(f"{name}: the manifest names {image}, which is not in the package")

    print(f"{name}: {sum(sizes.values()) / 1e6:.1f} MB installed, {PROJECTION} {(projection or 0) / 1e6:.1f} MB, {len(images)} manifest images")
    return problems


def check_bundle(path: Path, expected_version: str) -> list[str]:
    problems = []
    with zipfile.ZipFile(path) as bundle:
        packages = [name for name in bundle.namelist() if name.endswith(".msix")]
        if not packages:
            problems.append("the bundle contains no .msix packages")
        for name in packages:
            with zipfile.ZipFile(io.BytesIO(bundle.read(name))) as package:
                problems += check_package(name, package)
        manifest = bundle.read("AppxMetadata/AppxBundleManifest.xml").decode("utf-8", "replace")

    version = re.search(r'<Identity[^>]*\bVersion="([^"]+)"', manifest).group(1)
    print(f"bundle Identity/@Version = {version}")
    if version != expected_version:
        problems.append(f"bundle version {version} != expected {expected_version}")
    # The Store rejects any package whose revision component is not 0.
    elif not re.fullmatch(r"\d+\.\d+\.\d+\.0", version):
        problems.append(f"bundle version {version} must be X.Y.Z.0 (revision must be 0)")
    return problems


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("bundle", type=Path)
    parser.add_argument("--version", required=True, help="the expected bundle version, X.Y.Z.0")
    args = parser.parse_args()

    problems = check_bundle(args.bundle, args.version)
    for problem in problems:
        print(f"::error::{problem}")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
