#!/usr/bin/env python3
"""Release notes for a release run: a changelog and per-store "What's new" text.

The changelog lists the conventional commits since the previous `v*` tag. The store text is
written by Claude when ANTHROPIC_API_KEY is set, in every language of --languages; without the
key it is a plain list of the feature and fix subjects, in English.

Output (under --out):
  CHANGELOG.md                       grouped commits, the GitHub Release body
  store/<language>/<store>.txt       "What's new" per store, within that store's limit
  summary.md                         both, for the run summary

Usage:
  release_notes.py --version 0.3.60 --out notes [--languages en-US,cs-CZ] [--app-name "My App"]
"""

from __future__ import annotations

import argparse
import json
import os
import re
import subprocess
import sys
from dataclasses import dataclass
from pathlib import Path

STORE_LIMITS = {"play": 500, "msstore": 1500, "appstore": 4000}
SECTIONS = [("breaking", "Breaking changes"), ("feat", "Features"), ("fix", "Fixes"), ("perf", "Performance")]
NO_CHANGES_NOTE = "Bug fixes and improvements."
MODEL = "claude-opus-5-5"
# Both attempts have to fit in the release-notes job's 10 minutes.
API_TIMEOUT_SECONDS = 180
API_RETRIES = 1

_CONVENTIONAL = re.compile(r"^(?P<type>[a-z]+)(?:\((?P<scope>[^)]+)\))?(?P<bang>!)?:\s*(?P<description>.+)$")
_BREAKING_FOOTER = re.compile(r"^BREAKING[ -]CHANGE:", re.MULTILINE)
_VERSION_TAG = re.compile(r"^v(\d+)\.(\d+)\.(\d+)$")


@dataclass(frozen=True)
class Commit:
    sha: str
    subject: str
    body: str


@dataclass(frozen=True)
class Entry:
    type: str
    scope: str | None
    description: str
    breaking: bool
    sha: str


def parse(commit: Commit) -> Entry | None:
    match = _CONVENTIONAL.match(commit.subject.strip())
    if not match:
        return None
    breaking = bool(match["bang"]) or bool(_BREAKING_FOOTER.search(commit.body))
    return Entry(match["type"], match["scope"], match["description"].strip(), breaking, commit.sha[:7])


def _user_facing(entries: list[Entry | None]) -> list[Entry]:
    seen: set[tuple[str, str | None, str, bool]] = set()
    result = []
    for entry in entries:
        if entry is None or not (entry.breaking or entry.type in ("feat", "fix", "perf")):
            continue
        key = (entry.type, entry.scope, entry.description.lower(), entry.breaking)
        if key in seen:
            continue
        seen.add(key)
        result.append(entry)
    return result


def changelog(version: str, entries: list[Entry | None]) -> str:
    entries = _user_facing(entries)
    lines = [f"## v{version}", ""]
    if not entries:
        return "\n".join(lines + ["No user-facing changes.", ""])

    for key, title in SECTIONS:
        group = [e for e in entries if (e.breaking if key == "breaking" else e.type == key and not e.breaking)]
        if not group:
            continue
        lines += [f"### {title}", ""]
        for e in group:
            scope = f"**{e.scope}:** " if e.scope else ""
            lines.append(f"- {scope}{e.description} ({e.sha})")
        lines.append("")
    return "\n".join(lines)


def fallback_notes(entries: list[Entry | None]) -> str:
    entries = _user_facing(entries)
    ordered = [e for e in entries if e.type == "feat"] + [e for e in entries if e.type != "feat"]
    if not ordered:
        return NO_CHANGES_NOTE
    # The store text has no scopes, so the same description from two of them would read twice.
    return "\n".join(dict.fromkeys(f"- {e.description[0].upper()}{e.description[1:]}" for e in ordered))


def fit(text: str, limit: int) -> str:
    text = text.strip()
    if len(text) <= limit:
        return text
    lines = text.splitlines()
    while lines and len("\n".join(lines)) > limit:
        lines.pop()
    return "\n".join(lines) if lines else text[: limit - 1] + "…"


def previous_tag(version: str, tags: list[str]) -> str | None:
    current = tuple(int(p) for p in version.split("."))
    older = [(v, t) for t in tags if (m := _VERSION_TAG.match(t)) and (v := tuple(map(int, m.groups()))) < current]
    return max(older)[1] if older else None


def _git(*args: str) -> str:
    return subprocess.run(["git", *args], check=True, capture_output=True, encoding="utf-8", errors="replace").stdout


def commits_since(tag: str | None) -> list[Commit]:
    revision = f"{tag}..HEAD" if tag else "HEAD"
    raw = _git("log", "--no-merges", "--format=%H%x1f%s%x1f%b%x1e", revision)
    commits = []
    for record in raw.split("\x1e"):
        if record.strip():
            sha, subject, body = record.strip("\n").split("\x1f")
            commits.append(Commit(sha, subject, body))
    return commits


def ai_notes(app_name: str, version: str, entries: list[Entry], languages: list[str]) -> dict[str, dict[str, str]]:
    import anthropic

    changes = "\n".join(f"- {e.type}{'!' if e.breaking else ''}: {e.description}" for e in entries) or "(no user-facing changes)"
    store_schema = {
        "type": "object",
        "properties": {store: {"type": "string"} for store in STORE_LIMITS},
        "required": list(STORE_LIMITS),
        "additionalProperties": False,
    }
    schema = {
        "type": "object",
        "properties": {lang: store_schema for lang in languages},
        "required": languages,
        "additionalProperties": False,
    }
    prompt = (
        f"Write the \"What's new\" text for version {version} of {app_name}, from the commits below.\n\n"
        "Write for the people who use the app, not for developers: say what they can now do or what works better, "
        "in plain, friendly words. Leave out internal changes, file names and commit jargon. Use short bullet "
        "points starting with \"- \". If nothing is user-facing, say the update brings fixes and improvements.\n\n"
        f"Write it in each of these languages: {', '.join(languages)}. Give each store its own version within "
        f"its character limit: play {STORE_LIMITS['play']}, msstore {STORE_LIMITS['msstore']}, "
        f"appstore {STORE_LIMITS['appstore']}. Shorter is fine; the play text has to be the most selective.\n\n"
        f"Commits:\n{changes}"
    )

    client = anthropic.Anthropic(timeout=API_TIMEOUT_SECONDS, max_retries=API_RETRIES)
    response = client.beta.messages.create(
        model=MODEL,
        max_tokens=16000,
        betas=["server-side-fallback-2026-07-01"],
        fallbacks="default",
        output_config={"effort": "low", "format": {"type": "json_schema", "schema": schema}},
        messages=[{"role": "user", "content": prompt}],
    )
    if response.stop_reason != "end_turn":
        raise RuntimeError(f"Claude stopped with '{response.stop_reason}'")
    text = next(b.text for b in response.content if b.type == "text")
    return json.loads(text)


def usable_notes(notes: dict, languages: list[str]) -> dict[str, dict[str, str]]:
    """The answer for the configured languages; raises if a text is missing, empty or not a string."""
    result = {lang: {store: notes[lang][store] for store in STORE_LIMITS} for lang in languages}
    if not all(isinstance(text, str) and text.strip() for stores in result.values() for text in stores.values()):
        raise ValueError("the answer has an empty or non-text entry")
    return result


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--version", required=True)
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--languages", default="en-US")
    parser.add_argument("--app-name", default="the app")
    args = parser.parse_args()

    tag = previous_tag(args.version, _git("tag", "--list", "v*").split())
    entries = [parse(c) for c in commits_since(tag)]
    user_facing = _user_facing(entries)
    languages = [lang.strip() for lang in args.languages.split(",") if lang.strip()]

    source = "the commit list"
    notes: dict[str, dict[str, str]] = {}
    if os.environ.get("ANTHROPIC_API_KEY"):
        try:
            notes = usable_notes(ai_notes(args.app_name, args.version, user_facing, languages), languages)
            source = f"Claude ({MODEL})"
        except Exception as error:  # The release must not fail over its notes.
            print(f"::warning::Claude could not write the store notes ({error}); using the commit list instead.")
    if not notes:
        plain = fallback_notes(entries)
        notes = {"en-US": {store: plain for store in STORE_LIMITS}}

    log = changelog(args.version, entries)
    args.out.mkdir(parents=True, exist_ok=True)
    (args.out / "CHANGELOG.md").write_text(log, encoding="utf-8")

    summary = [log, f"## What's new (written from {source})", ""]
    for lang, stores in notes.items():
        for store, limit in STORE_LIMITS.items():
            text = fit(stores[store], limit)
            path = args.out / "store" / lang / f"{store}.txt"
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(text, encoding="utf-8")
            summary += [f"### {lang} · {store} ({len(text)}/{limit})", "", "```", text, "```", ""]

    since = f"since `{tag}`" if tag else "(first release, whole history)"
    summary.insert(0, f"Release notes for v{args.version}, {len(user_facing)} user-facing commits {since}.\n")
    (args.out / "summary.md").write_text("\n".join(summary), encoding="utf-8")
    return 0


if __name__ == "__main__":
    sys.exit(main())
