#!/bin/bash
# Starts the packaged app and fails if it quits within 30 seconds, or a minute under Rosetta, which first has to translate
# the whole runtime.
#
# An App Store signature only runs once the store has installed the app, so this signs a copy ad hoc. That needs no
# certificate, and the copy still gets the hardened runtime and the app's own entitlements, the sandbox included.
# It starts the Mac's own architecture, and on Apple silicon the Intel half too, under Rosetta.
#
# Usage: check-launch.sh <app bundle> [folder for screenshots]
set -euo pipefail

APP=${1:?Usage: check-launch.sh <app bundle> [folder for screenshots]}
SCREENSHOTS=${2:-}

ROOT=$(cd "$(dirname "$0")/../.." && pwd)
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT

COPY="$WORK/$(basename "$APP")"
ditto "$APP" "$COPY"
rm -f "$COPY/Contents/embedded.provisionprofile"
# Its own id, so it can't touch the data of a real install.
ID="$(plutil -extract CFBundleIdentifier raw "$COPY/Contents/Info.plist").launchcheck"
plutil -replace CFBundleIdentifier -string "$ID" "$COPY/Contents/Info.plist"

# An ad-hoc signature has no team, and the hardened runtime then refuses the app's own libraries.
# https://github.com/unoplatform/uno/issues/24664
ENTITLEMENTS="$WORK/Entitlements.plist"
cp "$ROOT/src/AppTemplate/Platforms/Desktop/macOS/Entitlements.plist" "$ENTITLEMENTS"
/usr/libexec/PlistBuddy -c "Add :com.apple.security.cs.disable-library-validation bool true" "$ENTITLEMENTS"
codesign --force --deep --options runtime --entitlements "$ENTITLEMENTS" --sign - "$COPY"

EXECUTABLE="$COPY/Contents/MacOS/$(plutil -extract CFBundleExecutable raw "$COPY/Contents/Info.plist")"

# How many windows a process has on screen
windows() {
  osascript -l JavaScript - "$1" <<'JS' 2>/dev/null || echo unknown
ObjC.import('CoreGraphics');
function run(argv) {
  const all = ObjC.deepUnwrap(ObjC.castRefToObject($.CGWindowListCopyWindowInfo($.kCGWindowListOptionOnScreenOnly, $.kCGNullWindowID)));
  return all.filter(w => w.kCGWindowOwnerPID == argv[0]).length;
}
JS
}

check() {
  local arch=$1 log="$WORK/$1.log" code=0 limit=30 pid
  [ "$arch" = "$(uname -m)" ] || limit=60
  arch "-$arch" "$EXECUTABLE" > "$log" 2>&1 &
  pid=$!
  for ((second = 1; second <= limit; second++)); do
    sleep 1
    if ! kill -0 "$pid" 2>/dev/null; then
      wait "$pid" || code=$?
      echo "::error::$arch: the app quit after $second s with exit code $code"
      tail -n 40 "$log"
      return 1
    fi
    if [ -n "$SCREENSHOTS" ] && ((second % 30 == 0)); then
      mkdir -p "$SCREENSHOTS"
      screencapture -x "$SCREENSHOTS/$arch-$second-s.png" || echo "::warning::$arch: no screenshot"
    fi
  done
  echo "$arch: still running after $limit s, windows on screen: $(windows "$pid")"
  tail -n 20 "$log"
  kill "$pid"
  wait "$pid" 2>/dev/null || true
}

started=0
failed=0
for arch in $(lipo -archs "$EXECUTABLE"); do
  if arch "-$arch" /usr/bin/true 2>/dev/null; then
    started=$((started + 1))
    check "$arch" || failed=1
  else
    echo "::warning::$arch: not checked, this Mac can't run it"
  fi
done
[ "$started" -gt 0 ] || { echo "::error::This Mac can run no part of the app" >&2; exit 1; }
# macOS gives every sandboxed app a container of its own.
[ -d "$HOME/Library/Containers/$ID" ] || { echo "::error::The app ran outside the sandbox" >&2; exit 1; }
exit "$failed"
