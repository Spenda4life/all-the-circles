#!/usr/bin/env bash
# Smoke test of the Esc menu in the real game: --menu-dump (game/MenuCheck.cs) opens and closes it on every screen with
# injected keys, restarts, leaves and quits from it, and checks that the debrief opens with its panels off.
#
#   tools/smoke-menu.sh          # Linux; downloads the matching Godot .NET build once into the user cache
#   GODOT=/path/to/godot tools/smoke-menu.sh   # any OS, e.g. Git Bash on Windows with the owner's editor
#
# Exit: 0 pass; 1 a failure (the output printed); 2 could not run (names what is missing).
set -u

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT" || exit 2

say() { printf '[smoke] %s\n' "$*"; }
cannot() { say "could not run: $*"; exit 2; }

. "$ROOT/tools/smoke-godot.sh"
TMP="$(mktemp -d 2>/dev/null || mktemp -d -t smoke)" || cannot "mktemp failed"
trap 'rm -rf "$TMP"' EXIT
export XDG_DATA_HOME="$TMP/data" XDG_CONFIG_HOME="$TMP/config" XDG_CACHE_HOME="$TMP/cache"
mkdir -p "$XDG_DATA_HOME" "$XDG_CONFIG_HOME" "$XDG_CACHE_HOME"

say "dotnet build AllTheCircles.csproj"
dotnet build AllTheCircles.csproj -nologo -v q >"$TMP/build.log" 2>&1 || { cat "$TMP/build.log"; say "FAIL: build"; exit 1; }
if [ ! -d .godot ]; then
    say "first import (.godot/)"
    timeout 300 "$GODOT" --headless --path "$ROOT" --import >"$TMP/import.log" 2>&1
    [ -d .godot ] || { cat "$TMP/import.log"; cannot "Godot import made no .godot/"; }
fi

timeout -s KILL 180 "$GODOT" --headless --path "$ROOT" -- --menu-dump --noupdatecheck --noportmap --stun=127.0.0.1:9 --port=$((47970 + RANDOM % 20)) >"$TMP/menu.log" 2>&1
rc=$?
if [ "$rc" -eq 0 ] && grep -q '^\[menu\] ok' "$TMP/menu.log" && ! grep -qE 'Unhandled exception|ERROR:' "$TMP/menu.log"; then
    grep '^\[menu\]' "$TMP/menu.log"; say "PASS: the Esc menu on every screen"; exit 0
fi
cat "$TMP/menu.log"; say "FAIL: exited $rc"; exit 1
