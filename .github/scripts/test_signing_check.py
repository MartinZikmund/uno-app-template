"""Tests for signing_check.py. Run with: python -m unittest discover -s .github/scripts"""

from __future__ import annotations

import base64
import contextlib
import dataclasses
import hashlib
import io
import os
import plistlib
import shutil
import subprocess
import tempfile
import unittest
from datetime import timedelta
from pathlib import Path
from unittest import mock

import signing_check

TEAM = "TESTTEAM42"
PERSON = "Čeněk Vzorový"
NAME = f"Apple Distribution: {PERSON} ({TEAM})"
APP = "dev.example.app"
PASSWORD = "correct horse"


@unittest.skipUnless(shutil.which("openssl"), "needs openssl")
class SigningCheckTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls) -> None:
        folder = tempfile.TemporaryDirectory()
        cls.addClassCleanup(folder.cleanup)
        cls.folder = Path(folder.name)
        cls.make_certificate("current", NAME)
        cls.make_certificate("other", NAME)
        cls.make_certificate("installer", f"3rd Party Mac Developer Installer: {PERSON} ({TEAM})")
        cls.p12 = base64.b64encode(cls.export("current")).decode()
        cls.certificate = signing_check.read_certificates(cls.p12, PASSWORD, "P12")[0]
        cls.now = cls.certificate.expires - timedelta(days=200)

    @classmethod
    def openssl(cls, *arguments: str, data: bytes = b"") -> bytes:
        # Git Bash on Windows would rewrite the subject as a path.
        environment = os.environ | {"MSYS_NO_PATHCONV": "1"}
        return subprocess.run(["openssl", *arguments], cwd=cls.folder, input=data, capture_output=True, check=True, env=environment).stdout

    @classmethod
    def make_certificate(cls, name: str, common_name: str) -> None:
        subject = f"[req]\nprompt=no\nutf8=yes\nstring_mask=utf8only\ndistinguished_name=name\n[name]\nCN={common_name}\nOU={TEAM}\n"
        (cls.folder / f"{name}.cnf").write_text(subject, encoding="utf-8")
        cls.openssl(
            "req", "-x509", "-newkey", "rsa:2048", "-nodes", "-days", "365", "-utf8",
            "-config", f"{name}.cnf", "-keyout", f"{name}.key", "-out", f"{name}.crt",
        )

    @classmethod
    def export(cls, name: str, *options: str) -> bytes:
        return cls.openssl(
            "pkcs12", "-export", "-in", f"{name}.crt", "-inkey", f"{name}.key", "-passout", f"pass:{PASSWORD}", *options,
        )

    def pem(self, name: str) -> bytes:
        return (self.folder / name).read_bytes()

    def profile(self, **changes) -> str:
        content = {
            "Name": "Example Store",
            "UUID": "11111111-2222-3333-4444-555555555555",
            "Platform": ["iOS", "xrOS", "visionOS"],
            "ExpirationDate": self.now.replace(tzinfo=None, microsecond=0) + timedelta(days=300),
            "DeveloperCertificates": [self.certificate.der],
            "Entitlements": {"application-identifier": f"{TEAM}.{APP}", "get-task-allow": False},
        } | changes
        signed = self.openssl(
            "smime", "-sign", "-binary", "-nodetach", "-outform", "DER", "-signer", "other.crt", "-inkey", "other.key",
            data=plistlib.dumps(content),
        )
        return base64.b64encode(signed).decode()

    def mac_profile(self, **changes) -> str:
        return self.profile(Platform=["OSX"], Entitlements={"com.apple.application-identifier": f"{TEAM}.{APP}"}, **changes)

    def check(self, platform: str = "iOS", channel: str = "Prod", bundle_id: str = APP, now=None, **files: str) -> signing_check.Report:
        environment = {
            "P12_BASE64": self.p12,
            "P12_PASSWORD": PASSWORD,
            "PROFILE_BASE64": files.get("PROFILE_BASE64") or self.profile(),
        } | files
        return signing_check.check(environment, platform, channel, bundle_id, now or self.now)

    def assert_one_error(self, report: signing_check.Report, *parts: str) -> None:
        self.assertEqual(len(report.errors), 1, report.errors)
        for part in parts:
            self.assertIn(part, report.errors[0])

    def test_files_that_belong_together_pass(self):
        report = self.check(CODESIGN_KEY=NAME)

        self.assertEqual((report.errors, report.warnings), ([], []))
        self.assertIn(f"{self.certificate.expires:%Y-%m-%d}", " ".join(report.facts))

    def test_everything_wrong_is_reported_at_once(self):
        report = self.check(
            now=self.certificate.expires + timedelta(days=200), bundle_id="dev.example.other", CODESIGN_KEY="Another",
        )

        self.assertEqual(len(report.errors), 4, report.errors)

    # ------------------------------------------------------------------ certificate

    def test_an_expired_certificate_fails(self):
        profile = self.profile(ExpirationDate=self.certificate.expires.replace(tzinfo=None) + timedelta(days=100))

        report = self.check(now=self.certificate.expires + timedelta(days=1), PROFILE_BASE64=profile)

        self.assert_one_error(report, "APPLE_DISTRIBUTION_P12_BASE64", f"expired on {self.certificate.expires:%Y-%m-%d}")

    def test_a_certificate_about_to_expire_only_warns(self):
        profile = self.profile(ExpirationDate=self.certificate.expires.replace(tzinfo=None) + timedelta(days=100))

        for days, warnings in ((29, 1), (31, 0)):
            with self.subTest(days=days):
                report = self.check(now=self.certificate.expires - timedelta(days=days), PROFILE_BASE64=profile)
                self.assertEqual((len(report.errors), len(report.warnings)), (0, warnings))

    def test_a_certificate_without_its_private_key_fails(self):
        without_key = self.openssl("pkcs12", "-export", "-nokeys", "-in", "current.crt", "-passout", f"pass:{PASSWORD}")

        self.assert_one_error(self.check(P12_BASE64=base64.b64encode(without_key).decode()), "no private key")

    def test_a_private_key_of_another_certificate_fails(self):
        with self.assertRaisesRegex(signing_check.Unreadable, "another certificate"):
            signing_check.find_identities(self.pem("current.crt") + self.pem("other.key"), "P12")

    def test_a_wrong_password_fails(self):
        self.assert_one_error(self.check(P12_PASSWORD="wrong"), "APPLE_P12_PASSWORD")

    def test_something_else_than_a_certificate_fails(self):
        self.assert_one_error(self.check(P12_BASE64="bm90IGEgcDEy"), "APPLE_DISTRIBUTION_P12_BASE64", "isn't a .p12")
        self.assert_one_error(self.check(P12_BASE64="@dist.p12"), "APPLE_DISTRIBUTION_P12_BASE64", "base64")

    def test_the_older_encryption_keychain_access_exports_with_can_be_read(self):
        try:
            old = self.export("current", "-legacy")
        except subprocess.CalledProcessError:
            old = self.export("current")  # LibreSSL has no such option, because it always exports this way

        self.assertEqual(self.check(P12_BASE64=base64.b64encode(old).decode()).errors, [])

    def test_the_certificate_in_the_profile_is_picked_out_of_several(self):
        both = self.pem("other.crt") + self.pem("other.key") + self.pem("current.crt") + self.pem("current.key")

        with mock.patch.object(signing_check, "read_certificates", return_value=signing_check.find_identities(both, "P12")):
            self.assertEqual(self.check().errors, [])

    def test_the_key_to_sign_with_has_to_be_in_the_p12(self):
        sha1 = hashlib.sha1(self.certificate.der).hexdigest()
        for key in (NAME, "Apple Distribution", "iPhone Distribution", sha1, sha1.upper()):
            with self.subTest(key=key):
                self.assertEqual(self.check(CODESIGN_KEY=key).errors, [])
        for key in ("Apple Development", f"Apple Distribution: Someone Else ({TEAM})", PERSON, "Apple Dist"):
            with self.subTest(key=key):
                self.assert_one_error(self.check(CODESIGN_KEY=key), "APPLE_CODESIGN_KEY")

    def test_macos_signs_with_any_part_of_the_name(self):
        for key, errors in ((NAME, 0), ("apple distribution", 0), (PERSON, 0), ("iPhone Distribution", 1), ("Someone Else", 1)):
            with self.subTest(key=key):
                self.assertEqual(len(self.check("macOS", PROFILE_BASE64=self.mac_profile(), CODESIGN_KEY=key).errors), errors)

    def test_a_comma_in_the_key_is_fine(self):
        name = f"Apple Distribution: Example, Inc. ({TEAM})"
        self.make_certificate("comma", name)
        p12 = base64.b64encode(self.export("comma")).decode()
        der = signing_check.read_certificates(p12, PASSWORD, "P12")[0].der

        # %2C used to be the only way to get one through MSBuild, so there are secrets with it.
        for platform, profile in (("iOS", self.profile(DeveloperCertificates=[der])), ("macOS", self.mac_profile(DeveloperCertificates=[der]))):
            for key in (name, name.replace(",", "%2C")):
                with self.subTest(platform=platform, key=key):
                    self.assertEqual(self.check(platform, P12_BASE64=p12, PROFILE_BASE64=profile, CODESIGN_KEY=key).errors, [])

    def test_the_key_decides_between_two_certificates_in_the_profile(self):
        both = signing_check.find_identities(self.pem("other.crt") + self.pem("other.key") + self.pem("current.crt") + self.pem("current.key"), "P12")
        profile = self.profile(DeveloperCertificates=[certificate.der for certificate in both])

        with mock.patch.object(signing_check, "read_certificates", return_value=both):
            for certificate in both:
                self.assertEqual(self.check(PROFILE_BASE64=profile, CODESIGN_KEY=hashlib.sha1(certificate.der).hexdigest()).errors, [])

    def test_the_mac_installer_certificate_is_checked_too(self):
        profile = self.mac_profile()
        good = base64.b64encode(self.export("installer")).decode()

        self.assertEqual(self.check(platform="macOS", PROFILE_BASE64=profile, INSTALLER_P12_BASE64=good).errors, [])
        self.assert_one_error(
            self.check(platform="macOS", PROFILE_BASE64=profile, INSTALLER_P12_BASE64=self.p12), "APPLE_MAC_INSTALLER_P12_BASE64", "Installer",
        )
        self.assert_one_error(
            self.check(platform="macOS", PROFILE_BASE64=profile, INSTALLER_P12_BASE64="bm90IGEgcDEy"), "APPLE_MAC_INSTALLER_P12_BASE64",
        )

    # ------------------------------------------------------------------ profile

    def test_an_expired_profile_fails(self):
        yesterday = self.now.replace(tzinfo=None) - timedelta(days=1)

        self.assert_one_error(self.check(PROFILE_BASE64=self.profile(ExpirationDate=yesterday)), f"expired on {yesterday:%Y-%m-%d}")

    def test_an_expired_profile_only_warns_when_nothing_uploads_the_build(self):
        expired = {"ExpirationDate": self.now.replace(tzinfo=None) - timedelta(days=1), "ProvisionedDevices": ["device"]}

        for platform, channel, warnings in (("iOS", "Dev", 1), ("tvOS", "Dev", 1), ("tvOS", "Prod", 2)):
            with self.subTest(platform=platform, channel=channel):
                report = self.check(platform, channel, PROFILE_BASE64=self.profile(Platform=[platform], **expired))
                self.assertEqual((report.errors, len(report.warnings)), ([], warnings))

    def test_a_profile_about_to_expire_only_warns(self):
        soon = self.now.replace(tzinfo=None) + timedelta(days=10)

        report = self.check(PROFILE_BASE64=self.profile(ExpirationDate=soon))

        self.assertEqual((report.errors, len(report.warnings)), ([], 1))
        self.assertIn(f"{soon:%Y-%m-%d}", report.warnings[0])

    def test_a_profile_without_the_certificate_fails(self):
        self.assert_one_error(self.check(PROFILE_BASE64=self.profile(DeveloperCertificates=[b"another"])), "doesn't contain the certificate")

    def test_a_profile_for_another_bundle_id_fails(self):
        for allowed in ("dev.example.other", f"{APP}.dev", "dev.example.app.*"):
            with self.subTest(allowed=allowed):
                profile = self.profile(Entitlements={"application-identifier": f"{TEAM}.{allowed}"})
                self.assert_one_error(self.check(PROFILE_BASE64=profile), f"isn't for {APP}")

    def test_a_wildcard_profile_covers_the_app(self):
        for allowed in ("*", "dev.example.*"):
            with self.subTest(allowed=allowed):
                profile = self.profile(Entitlements={"application-identifier": f"{TEAM}.{allowed}"})
                self.assertEqual(self.check(PROFILE_BASE64=profile).errors, [])

    def test_a_release_needs_an_app_store_profile(self):
        for kind in ({"ProvisionedDevices": ["device"]}, {"ProvisionsAllDevices": True}):
            with self.subTest(kind=kind):
                self.assert_one_error(self.check(PROFILE_BASE64=self.profile(**kind)), "isn't an App Store profile")

    def test_a_tvos_release_with_an_ad_hoc_profile_only_warns(self):
        report = self.check("tvOS", PROFILE_BASE64=self.profile(Platform=["tvOS"], ProvisionedDevices=["device"]))
        self.assertEqual(report.errors, [])
        self.assertEqual(len(report.warnings), 1)

    def test_a_dev_build_with_an_app_store_profile_only_warns(self):
        self.assertEqual(len(self.check(channel="Dev").warnings), 1)
        self.assertEqual(self.check(channel="Dev").errors, [])
        self.assertEqual(self.check(channel="Dev", PROFILE_BASE64=self.profile(ProvisionedDevices=["device"])).warnings, [])

    def test_a_profile_for_another_platform_fails(self):
        self.assert_one_error(self.check(platform="tvOS"), "isn't for tvOS", "APPLE_TVOS_PROVISIONING_PROFILE_BASE64")

    def test_something_else_than_a_profile_fails(self):
        self.assert_one_error(self.check(PROFILE_BASE64="bm90IGEgcHJvZmlsZQ=="), "isn't a provisioning profile")

    def test_messages_name_the_secret_the_channel_uses(self):
        for platform, channel, secret in (
            ("iOS", "Prod", "APPLE_PROVISIONING_PROFILE_BASE64"),
            ("iOS", "Dev", "APPLE_ADHOC_PROVISIONING_PROFILE_BASE64"),
            ("tvOS", "Dev", "APPLE_TVOS_ADHOC_PROVISIONING_PROFILE_BASE64"),
            ("macOS", "Prod", "APPLE_MACOS_PROVISIONING_PROFILE_BASE64"),
        ):
            with self.subTest(platform=platform, channel=channel):
                self.assert_one_error(self.check(platform, channel, PROFILE_BASE64="@profile"), f"{secret} ")

    # ------------------------------------------------------------------ output

    def run_main(self, **files: str) -> tuple[int, str]:
        environment = {"P12_BASE64": self.p12, "P12_PASSWORD": PASSWORD, "PROFILE_BASE64": self.profile(), "GITHUB_ACTIONS": ""} | files
        output = io.StringIO()
        with mock.patch.dict(os.environ, environment), contextlib.redirect_stdout(output):
            code = signing_check.main(["--platform", "iOS", "--channel", "Prod", "--bundle-id", APP])
        return code, output.getvalue()

    def test_only_an_error_fails_the_job(self):
        far = signing_check.datetime.now(signing_check.timezone.utc).replace(tzinfo=None) + timedelta(days=300)

        self.assertEqual(self.run_main(PROFILE_BASE64=self.profile(ExpirationDate=far))[0], 0)
        self.assertEqual(self.run_main(PROFILE_BASE64=self.profile(ExpirationDate=far, ProvisionedDevices=["device"]))[0], 1)

    def test_a_public_log_shows_nothing_from_the_files(self):
        entitlements = {"application-identifier": f"{TEAM}.dev.example.private"}
        profile = self.profile(Name="Private", Entitlements=entitlements, DeveloperCertificates=[], ProvisionedDevices=["device"])

        code, output = self.run_main(PROFILE_BASE64=profile, CODESIGN_KEY="Someone")

        self.assertEqual(code, 1)
        self.assertGreaterEqual(output.count("::error::"), 4)
        for private in (TEAM, PERSON, "Private", "dev.example.private", "Someone", PASSWORD, "PRIVATE KEY", "11111111"):
            self.assertNotIn(private, output)


    def test_github_hides_who_signs_from_the_rest_of_the_log(self):
        installer = base64.b64encode(self.export("installer")).decode()
        profile = self.profile(Name="100% Private", TeamIdentifier=[TEAM], ApplicationIdentifierPrefix=["OLDPREFIX1"])

        _, output = self.run_main(PROFILE_BASE64=profile, INSTALLER_P12_BASE64=installer, GITHUB_ACTIONS="true")

        lines = output.splitlines()
        hidden = [line for line in lines if line.startswith("::add-mask::")]
        self.assertEqual(set(hidden), {f"::add-mask::{name}" for name in (PERSON, TEAM, "OLDPREFIX1", "100%25 Private")})
        self.assertEqual(lines[: len(hidden)], hidden, "GitHub only hides them in the lines that follow")

    def test_only_github_gets_to_see_the_names(self):
        self.assertNotIn("add-mask", self.run_main()[1])

    def test_names_are_hidden_before_anything_can_go_wrong(self):
        environment = {"P12_BASE64": self.p12, "P12_PASSWORD": PASSWORD, "GITHUB_ACTIONS": "true"}
        for profile in ("bm90IGEgcHJvZmlsZQ==", self.profile(ExpirationDate="never")):
            output = io.StringIO()
            with self.subTest(profile=profile[:20]), contextlib.redirect_stdout(output):
                with contextlib.suppress(TypeError):  # Apple's profiles have a date there
                    signing_check.check(environment | {"PROFILE_BASE64": profile}, "iOS", "Prod", APP, self.now)
                self.assertIn(f"::add-mask::{PERSON}\n", output.getvalue())

    def test_a_missing_file_is_an_error(self):
        there = {"P12_BASE64": self.p12, "P12_PASSWORD": PASSWORD, "PROFILE_BASE64": self.profile()}
        for file, secret in (("P12_BASE64", "APPLE_DISTRIBUTION_P12_BASE64"), ("PROFILE_BASE64", "APPLE_PROVISIONING_PROFILE_BASE64")):
            missing = {name: value for name, value in there.items() if name != file}
            for environment in (missing, missing | {file: ""}):
                with self.subTest(file=file, empty=file in environment):
                    self.assert_one_error(signing_check.check(environment, "iOS", "Prod", APP, self.now), secret)

    # ------------------------------------------------------------------ only hiding the names

    def hide(self, *options: str, **files: str) -> tuple[int, list[str]]:
        output = io.StringIO()
        with mock.patch.dict(os.environ, {"P12_PASSWORD": PASSWORD, "GITHUB_ACTIONS": "true"} | files), contextlib.redirect_stdout(output):
            code = signing_check.main(["--only-hide-names", *options])
        return code, output.getvalue().splitlines()

    def test_another_job_can_only_hide_the_names(self):
        # What a Mac app from a website is signed with. The normal check rejects its profile.
        self.make_certificate("website", f"Developer ID Application: {PERSON} ({TEAM})")
        p12 = base64.b64encode(self.export("website")).decode()
        profile = self.mac_profile(Name="Example Website", TeamIdentifier=[TEAM], ProvisionsAllDevices=True)
        names = [f"::add-mask::{PERSON}", f"::add-mask::{TEAM}"]

        for files, hidden in (({"P12_BASE64": p12}, names), ({"P12_BASE64": p12, "PROFILE_BASE64": profile}, [*names, "::add-mask::Example Website"])):
            with self.subTest(files=list(files)):
                code, lines = self.hide(**files)
                self.assertEqual(code, 0, lines)
                self.assertEqual({line for line in lines if "add-mask" in line}, set(hidden))

    def test_the_bundle_id_keeps_a_profile_called_like_the_app_readable(self):
        # GitHub empties a job output with a hidden name in it, so the next job would never hear of Example.dmg.
        profile = self.mac_profile(Name="Example")

        self.assertNotIn("::add-mask::Example", self.hide("--bundle-id", APP, PROFILE_BASE64=profile)[1])
        self.assertIn("::add-mask::Example", self.hide(PROFILE_BASE64=profile)[1])

    def test_only_the_bundle_id_goes_with_hiding_the_names(self):
        for options in (["--platform", "macOS"], ["--channel", "Prod"], ["--platform", "macOS", "--channel", "Prod", "--bundle-id", APP], ["--other"]):
            with self.subTest(options=options), contextlib.redirect_stderr(io.StringIO()), self.assertRaises(SystemExit) as stopped:
                self.hide(*options, P12_BASE64=self.p12)
            self.assertEqual(stopped.exception.code, 2)

    def test_hiding_nothing_is_an_error(self):
        # An empty one is a secret that isn't set, or a typo in its name.
        for files in ({}, {"P12_BASE64": ""}, {"P12_BASE64": "bm90IGEgcDEy"}, {"P12_BASE64": self.p12, "P12_PASSWORD": "wrong"}):
            with self.subTest(files=files):
                code, lines = self.hide(**files)
                self.assertEqual(code, 1)
                self.assertRegex(lines[-1], "^::error::.*P12_BASE64")

    def test_a_file_that_cant_be_read_doesnt_keep_the_others_from_being_hidden(self):
        code, lines = self.hide(PROFILE_BASE64="@profile", P12_BASE64=self.p12)

        self.assertEqual(code, 1)
        self.assertIn(f"::add-mask::{PERSON}", lines)
        self.assertRegex(lines[-1], "^::error::PROFILE_BASE64")

    def test_the_normal_check_still_needs_to_know_the_app(self):
        for arguments in ([], ["--platform", "iOS", "--channel", "Prod"]):
            with self.subTest(arguments=arguments), contextlib.redirect_stderr(io.StringIO()), self.assertRaises(SystemExit) as stopped:
                signing_check.main(arguments)
            self.assertEqual(stopped.exception.code, 2)

    def test_the_kind_of_a_certificate_stays_readable(self):
        for name, private in (
            (f"Apple Distribution: Example, Inc. ({TEAM})", {"Example, Inc.", TEAM}),
            (f"3rd Party Mac Developer Installer: Example (Prague) ({TEAM})", {"Example (Prague)", TEAM}),
            ("iPhone Distribution: Example (Prague)", {"Example (Prague)"}),  # an enterprise certificate has no team id
            ("Example", {"Example"}),
            ("", set()),
        ):
            with self.subTest(name=name):
                certificate = dataclasses.replace(self.certificate, name=name)
                self.assertEqual(signing_check.private_names([certificate], {}, APP), private)

    def test_a_profile_called_like_the_app_stays_readable(self):
        # Hiding it would also hide a part of every path in the log, and the bundle id says it anyway.
        self.assertEqual(signing_check.private_names([], {"Name": "Example"}, APP), set())
        self.assertEqual(signing_check.private_names([], {"Name": "Example Store"}, APP), {"Example Store"})


if __name__ == "__main__":
    unittest.main()
