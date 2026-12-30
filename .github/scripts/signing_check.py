#!/usr/bin/env python3
"""Checks the Apple signing files before a build uses them, and says in plain words what's wrong with them.

The build only says that a key or a profile could not be found, whatever the reason. A profile of the wrong type
isn't noticed at all until App Store Connect rejects the upload.

Reads the files from the environment:
  P12_BASE64, P12_PASSWORD   the signing certificate and its private key
  PROFILE_BASE64             the provisioning profile
Optional:
  CODESIGN_KEY               the identity the build signs with
  INSTALLER_P12_BASE64       the certificate that signs a Mac App Store package. Same password

CI logs can be public, so this prints dates and what to fix, never names, team ids or anything else from the files.
The build and Apple's tools do print them, so on GitHub this also hides them from the rest of the job's log. That's why
it has to run before anything that signs.

It needs only Python and openssl, so its tests run without a Mac.

Usage:
  signing_check.py --platform iOS|tvOS|macOS --channel Prod|Dev --bundle-id dev.example.app
  signing_check.py --only-hide-names [--bundle-id dev.example.app]

The second one is for a job that signs something else, such as a Mac app for a website. It checks nothing, and takes any
of the files above.
"""

from __future__ import annotations

import argparse
import base64
import hashlib
import os
import plistlib
import re
import ssl
import subprocess
import sys
from collections.abc import Mapping
from dataclasses import dataclass, field
from datetime import datetime, timedelta, timezone
from urllib.parse import unquote

WARN_BEFORE = timedelta(days=30)

P12 = "APPLE_DISTRIBUTION_P12_BASE64"
INSTALLER_P12 = "APPLE_MAC_INSTALLER_P12_BASE64"
FILES = ("P12_BASE64", "INSTALLER_P12_BASE64", "PROFILE_BASE64")
PROFILE_PREFIXES = {"iOS": "APPLE_", "tvOS": "APPLE_TVOS_", "macOS": "APPLE_MACOS_"}

# What a profile calls each platform.
PROFILE_PLATFORMS = {"iOS": "iOS", "tvOS": "tvOS", "macOS": "OSX"}

# For iOS and tvOS, the build takes any name of a kind as "a certificate of this kind".
CERTIFICATE_KINDS = (
    ("Apple Distribution", "iPhone Distribution", "iOS Distribution"),
    ("Apple Development", "iPhone Developer", "iOS Development"),
)

# What package-app-store.sh looks for, and Keychain Access shows. The Developer portal calls it Mac Installer Distribution.
INSTALLER_KIND = "3rd Party Mac Developer Installer"


class Unreadable(Exception):
    """A file that's too broken to check any further."""


@dataclass
class Certificate:
    der: bytes
    public_key: bytes
    name: str
    expires: datetime


@dataclass
class Report:
    now: datetime
    errors: list[str] = field(default_factory=list)
    warnings: list[str] = field(default_factory=list)
    facts: list[str] = field(default_factory=list)

    def expiry(self, what: str, expires: datetime, fix: str, stops_the_build: bool = True) -> None:
        self.facts.append(f"{what}: valid until {expires:%Y-%m-%d}")
        if expires <= self.now:
            (self.errors if stops_the_build else self.warnings).append(f"{what} expired on {expires:%Y-%m-%d}. {fix}")
        elif expires - self.now < WARN_BEFORE:
            self.warnings.append(f"{what} expires on {expires:%Y-%m-%d}. {fix}")


def openssl(*arguments: str, data: bytes, password: str = "") -> subprocess.CompletedProcess:
    # Through stdin and the environment, so that no key or password reaches the disk or the process list.
    environment = os.environ | {"OPENSSL_PASSWORD": password}
    return subprocess.run(["openssl", *arguments], input=data, capture_output=True, env=environment)


def decode(value: str, secret: str) -> bytes:
    try:
        return base64.b64decode("".join(value.split()), validate=True)
    except ValueError:
        raise Unreadable(f"{secret} isn't valid base64. Set it with: base64 -i <file> | gh secret set {secret}") from None


# ---------------------------------------------------------------- certificate


def read_certificates(value: str, password: str, secret: str) -> list[Certificate]:
    p12 = decode(value, secret)
    dump = openssl("pkcs12", "-nodes", "-passin", "env:OPENSSL_PASSWORD", data=p12, password=password)
    if dump.returncode != 0:
        # OpenSSL 3 wants -legacy for the encryption Keychain Access exports with. LibreSSL needs no such option.
        failed = dump.stderr
        dump = openssl("pkcs12", "-legacy", "-nodes", "-passin", "env:OPENSSL_PASSWORD", data=p12, password=password)
        if dump.returncode != 0:
            if b"invalid password" in failed + dump.stderr:
                raise Unreadable(f"APPLE_P12_PASSWORD isn't the password of the .p12 in {secret}.")
            raise Unreadable(f"{secret} isn't a .p12 file. Export the certificate as one from Keychain Access > My Certificates.")
    return find_identities(dump.stdout, secret)


def find_identities(pem: bytes, secret: str) -> list[Certificate]:
    """The certificates that come with their own private key, the newest first."""
    certificates = re.findall(rb"-----BEGIN CERTIFICATE-----.+?-----END CERTIFICATE-----", pem, re.DOTALL)
    keys = re.findall(rb"-----BEGIN (?:\w+ )?PRIVATE KEY-----.+?-----END (?:\w+ )?PRIVATE KEY-----", pem, re.DOTALL)
    again = "Export it again from Keychain Access > My Certificates, with the certificate itself selected."
    if not certificates:
        raise Unreadable(f"There is no certificate in {secret}. {again}")
    if not keys:
        raise Unreadable(f"There is no private key in {secret}, only the certificate. {again}")

    public_keys = [openssl("pkey", "-pubout", data=key).stdout.strip() for key in keys]
    identities = [certificate for certificate in map(read_certificate, certificates) if certificate.public_key in public_keys]
    if not identities:
        raise Unreadable(f"The private key in {secret} belongs to another certificate. {again}")
    return sorted(identities, key=lambda certificate: certificate.expires, reverse=True)


def read_certificate(pem: bytes) -> Certificate:
    text = openssl("x509", "-noout", "-pubkey", "-subject", "-enddate", "-nameopt", "multiline,utf8,-esc_msb", data=pem).stdout
    name = re.search(rb"commonName\s*=\s*(.+)", text)
    expires = re.search(rb"notAfter=(.+)", text)[1].decode().strip()
    return Certificate(
        der=ssl.PEM_cert_to_DER_cert(pem.decode()),
        public_key=re.search(rb"-----BEGIN PUBLIC KEY-----.+?-----END PUBLIC KEY-----", text, re.DOTALL)[0],
        name=name[1].decode().strip() if name else "",
        expires=datetime.fromtimestamp(ssl.cert_time_to_seconds(expires), timezone.utc),
    )


def signs_with(certificate: Certificate, key: str, platform: str) -> bool:
    """Whether the build would sign with this certificate when CODESIGN_KEY is the key."""
    key = unquote(key)  # MSBuild reads %2C as a comma, and it used to be the only way to write one
    if key.lower() == hashlib.sha1(certificate.der).hexdigest():
        return True
    if platform == "macOS":
        return key.lower() in certificate.name.lower()  # codesign takes any part of the name, the .NET SDK only all of it
    return key == certificate.name or any(key in kind and certificate.name.startswith(kind) for kind in CERTIFICATE_KINDS)


# ---------------------------------------------------------------- profile


def read_profile(value: str, secret: str) -> dict:
    content = openssl("smime", "-verify", "-noverify", "-inform", "DER", data=decode(value, secret))
    try:
        return plistlib.loads(content.stdout)
    except ValueError:
        raise Unreadable(f"{secret} isn't a provisioning profile. Download it again from the Developer portal.") from None


def covers(profile: dict, bundle_id: str) -> bool:
    entitlements = profile.get("Entitlements", {})
    app_id = entitlements.get("application-identifier") or entitlements.get("com.apple.application-identifier", "")
    allowed = app_id.partition(".")[2]  # without the team id
    return allowed == bundle_id or (allowed.endswith("*") and bundle_id.startswith(allowed[:-1]))


def check_profile(report: Report, profile: dict, platform: str, channel: str, bundle_id: str) -> None:
    secret = profile_secret(platform, channel)
    what = f"The profile in {secret}"
    # The build signs with an ad hoc profile, and with an expired one. App Store Connect is what rejects them, and only iOS
    # and macOS releases go there.
    uploaded = channel == "Prod" and platform != "tvOS"
    expires = profile["ExpirationDate"].replace(tzinfo=timezone.utc)
    renew = f"Renew it in the Developer portal, download it and update {secret}."
    report.expiry(what, expires, renew, stops_the_build=uploaded)

    if PROFILE_PLATFORMS[platform] not in profile.get("Platform", [PROFILE_PLATFORMS[platform]]):
        report.errors.append(f"{what} isn't for {platform}. Every platform needs its own.")
    if not covers(profile, bundle_id):
        report.errors.append(f"{what} isn't for {bundle_id}, the bundle id of a {channel} build.")

    for_app_store = not profile.get("ProvisionedDevices") and not profile.get("ProvisionsAllDevices")
    if channel == "Prod" and not for_app_store:
        found = report.errors if uploaded else report.warnings
        found.append(f"{what} isn't an App Store profile, so App Store Connect would reject this build.")
    if channel == "Dev" and for_app_store:
        report.warnings.append(f"{what} is an App Store profile, so nobody can install this Dev build. Use an ad hoc one.")


def profile_secret(platform: str, channel: str) -> str:
    return PROFILE_PREFIXES[platform] + ("ADHOC_" if channel == "Dev" else "") + "PROVISIONING_PROFILE_BASE64"


# ---------------------------------------------------------------- names in the log


def private_names(certificates: list[Certificate], profile: dict, bundle_id: str) -> set[str]:
    """Who signs, in every way the build and Apple's tools print it.

    The kind of a certificate, its SHA-1 and the UUID of the profile stay readable. They name nobody, and show which
    files were used when signing fails.
    """
    names = {*profile.get("TeamIdentifier", []), *profile.get("ApplicationIdentifierPrefix", [])}
    for certificate in certificates:
        # "Apple Distribution: Example, Inc. (TEAMID1234)"
        names.update(re.fullmatch(r"(?:[^:]+: )?(.*?)(?: \(([A-Z0-9]{10})\))?", certificate.name).groups(""))
    # A profile that's called like the app would hide a part of every path, and GitHub empties job outputs with a hidden
    # name in them. The bundle id says that name anyway.
    if profile.get("Name", "").lower() not in bundle_id.lower():
        names.add(profile["Name"])
    return names - {""}


def read_and_hide(environment: Mapping[str, str], file: str, secret: str, bundle_id: str) -> list[Certificate] | dict:
    """Reads the certificates or the profile, and hides the names in it before anything else can go wrong."""
    value = environment.get(file, "")
    if file == "PROFILE_BASE64":
        content = read_profile(value, secret)
        names = private_names([], content, bundle_id)
    else:
        content = read_certificates(value, environment.get("P12_PASSWORD", ""), secret)
        names = private_names(content, {}, bundle_id)
    if environment.get("GITHUB_ACTIONS") == "true":
        for name in names:
            print("::add-mask::" + name.replace("%", "%25"), flush=True)
    return content


def hide_names(environment: Mapping[str, str], bundle_id: str) -> list[str]:
    """Only hides the names in the files that are there. Returns what went wrong."""
    files = [file for file in FILES if file in environment]
    if not files:
        return [f"There are no names to hide, because none of {', '.join(FILES)} is set."]
    errors = []
    for file in files:
        try:
            read_and_hide(environment, file, file, bundle_id)
        except Unreadable:
            fix = "Leave it out if there is none." if file == "PROFILE_BASE64" else "Is P12_PASSWORD its password?"
            errors.append(f"{file} is empty or can't be read, so the log could show who signs. {fix}")
    return errors


# ---------------------------------------------------------------- everything together


def check(environment: Mapping[str, str], platform: str, channel: str, bundle_id: str, now: datetime) -> Report:
    report = Report(now)
    in_profile = profile_secret(platform, channel)
    certificates, profile, installers = [], {}, []

    # One unreadable file doesn't hide what's wrong with the others: every round on CI costs minutes.
    try:
        certificates = read_and_hide(environment, "P12_BASE64", P12, bundle_id)
    except Unreadable as problem:
        report.errors.append(str(problem))
    try:
        profile = read_and_hide(environment, "PROFILE_BASE64", in_profile, bundle_id)
    except Unreadable as problem:
        report.errors.append(str(problem))
    try:
        if environment.get("INSTALLER_P12_BASE64"):
            installers = read_and_hide(environment, "INSTALLER_P12_BASE64", INSTALLER_P12, bundle_id)
    except Unreadable as problem:
        report.errors.append(str(problem))

    key = environment.get("CODESIGN_KEY", "")
    if certificates and key:
        meant = [certificate for certificate in certificates if signs_with(certificate, key, platform)]
        if not meant:
            example = "Set it to the kind of the certificate, such as Apple Distribution, or to its whole name."
            report.errors.append(f"APPLE_CODESIGN_KEY doesn't fit the certificate in {P12}. {example}")
        certificates = meant or certificates
    if certificates:
        allowed = profile.get("DeveloperCertificates", [])
        certificate = next((candidate for candidate in certificates if candidate.der in allowed), certificates[0])
        renew = f"Create a new one, select it in the profile, and update {P12} and {in_profile}."
        report.expiry(f"The certificate in {P12}", certificate.expires, renew)
        if profile and certificate.der not in allowed:
            select = "Select the certificate in the profile and download it again."
            report.errors.append(f"The profile in {in_profile} doesn't contain the certificate in {P12}. {select}")
    if profile:
        check_profile(report, profile, platform, channel, bundle_id)
    if installers:
        installer = next((certificate for certificate in installers if INSTALLER_KIND in certificate.name), None)
        if installer:
            report.expiry(f"The certificate in {INSTALLER_P12}", installer.expires, f"Create a new one and update {INSTALLER_P12}.")
        else:
            kind = f"a Mac Installer Distribution certificate, which Keychain Access shows as {INSTALLER_KIND}"
            report.errors.append(f"The certificate in {INSTALLER_P12} isn't {kind}. Create one, export it and update {INSTALLER_P12}.")
    return report


def main(arguments: list[str] | None = None) -> int:
    arguments = sys.argv[1:] if arguments is None else arguments
    checks = "--only-hide-names" not in arguments
    parser = argparse.ArgumentParser(description="Check the Apple signing files before a build uses them.")
    parser.add_argument("--platform", required=checks, choices=PROFILE_PLATFORMS)
    parser.add_argument("--channel", required=checks, choices=("Prod", "Dev"))
    parser.add_argument("--bundle-id", required=checks, default="")
    parser.add_argument("--only-hide-names", action="store_true", help="check nothing, only hide the names from a GitHub log")
    options = parser.parse_args(arguments)

    if options.only_hide_names:
        if options.platform or options.channel:
            parser.error("--only-hide-names checks nothing, so it only takes --bundle-id")
        errors = hide_names(os.environ, options.bundle_id)
        for error in errors:
            print(f"::error::{error}")
        return 1 if errors else 0

    report = check(os.environ, options.platform, options.channel, options.bundle_id, datetime.now(timezone.utc))
    for fact in report.facts:
        print(fact)
    for warning in report.warnings:
        print(f"::warning::{warning}")
    for error in report.errors:
        print(f"::error::{error}")
    if not report.errors:
        print(f"The signing files fit together and fit {options.bundle_id}.")
    return 1 if report.errors else 0


if __name__ == "__main__":
    sys.exit(main())
