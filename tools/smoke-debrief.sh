#!/usr/bin/env bash
# Smoke test of the debrief viewer in the real game (issues #137, #138): a headless offline match with a bot in the player's
# seat writes a replay, then a headless copy opens it with --debrief, plays it at 8x and must reach the end, with a marker
# for every event of the model and the graphs and the log on.
#
#   tools/smoke-debrief.sh          # Linux; downloads the matching Godot .NET build once into the user cache
#   GODOT=/path/to/godot tools/smoke-debrief.sh   # any OS, e.g. Git Bash on Windows with the owner's editor
#   MATCH=60 tools/smoke-debrief.sh               # seconds of match to record (default 60)
#
# Exit: 0 pass; 1 a failure (the outputs printed); 2 could not run (names what is missing).
set -u

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT" || exit 2

say() { printf '[smoke] %s\n' "$*"; }
cannot() { say "could not run: $*"; exit 2; }

. "$ROOT/tools/smoke-godot.sh"
command -v timeout >/dev/null || cannot "no timeout command"
MATCH="${MATCH:-60}"

# Godot's user:// (the replay) goes to scratch space on Linux; on Windows it is %APPDATA%, so the replay is taken by name.
TMP="$(mktemp -d 2>/dev/null || mktemp -d -t smoke)" || cannot "mktemp failed"
trap 'rm -rf "$TMP"' EXIT
export XDG_DATA_HOME="$TMP/data" XDG_CONFIG_HOME="$TMP/config" XDG_CACHE_HOME="$TMP/cache"
mkdir -p "$XDG_DATA_HOME" "$XDG_CONFIG_HOME" "$XDG_CACHE_HOME"

say "dotnet build AllTheCircles.csproj"
if ! dotnet build AllTheCircles.csproj -nologo -v q >"$TMP/build.log" 2>&1; then
    cat "$TMP/build.log"; say "FAIL: build"; exit 1
fi
if [ ! -d .godot ]; then
    say "first import (.godot/)"
    timeout 300 "$GODOT" --headless --path "$ROOT" --import >"$TMP/import.log" 2>&1
    [ -d .godot ] || { cat "$TMP/import.log"; cannot "Godot import made no .godot/"; }
fi

FAILS=0
fail() { say "FAIL: $*"; FAILS=$((FAILS + 1)); }
# No unhandled exception, ERROR: or SCRIPT ERROR: line.
clean() { local bad; bad="$(grep -E 'Unhandled exception|ERROR:|SCRIPT ERROR:' "$1" | head -n1)"; [ -z "$bad" ] || fail "$2 printed: $bad"; }

say "match: offline, a bot in your seat, $MATCH s"
timeout -s KILL $((MATCH + 90)) "$GODOT" --headless --path "$ROOT" -- --autostart --botseat --noupdatecheck --quit="$MATCH" >"$TMP/match.log" 2>&1
rc=$?
[ "$rc" -eq 0 ] || fail "the match exited $rc"
clean "$TMP/match.log" match
REPLAY="$(find "$XDG_DATA_HOME" "${APPDATA:-/nonexistent}" -name '*.atcr' -newer "$TMP/build.log" 2>/dev/null | sort | tail -n1)"
if [ -z "$REPLAY" ]; then
    cat "$TMP/match.log"; say "FAIL: the match wrote no replay"; exit 1
fi
command -v cygpath >/dev/null && REPLAY="$(cygpath -m "$REPLAY")" # Git Bash: Godot wants a Windows path
say "replay: $REPLAY"

say "debrief: --debrief at 8x"
timeout -s KILL 150 "$GODOT" --headless --path "$ROOT" -- "--debrief=$REPLAY" --quit=120 >"$TMP/debrief.log" 2>&1
rc=$?
[ "$rc" -eq 0 ] || fail "the debrief exited $rc"
clean "$TMP/debrief.log" debrief
grep -q '^\[debrief\] reached the end: ' "$TMP/debrief.log" || fail "the debrief never printed '[debrief] reached the end'"
grep -q 'held yes' "$TMP/debrief.log" || fail "the replay did not hold (its playback left the match)"
# Issue #138: every event of the model has a marker, with the markers, graphs and log on.
MARKED="$(sed -n 's/^\[debrief\] marked \([0-9]*\) of \([0-9]*\) events; markers on, graphs on (\([0-9]*\) columns.*log on.*/\1 \2 \3/p' "$TMP/debrief.log" | tail -n1)"
if [ -z "$MARKED" ]; then fail "the debrief never printed '[debrief] marked N of N events' with markers, graphs and log on"
else
    set -- $MARKED
    [ "$1" = "$2" ] || fail "marked $1 events of the model's $2"
    [ "$3" -gt 0 ] || fail "the graphs had no columns"
fi

echo "----- last lines of debrief.log"; grep -E '^\[debrief\]' "$TMP/debrief.log" | tail -n 4
if [ "$FAILS" -eq 0 ]; then say "PASS: match and debrief"; exit 0; fi
for f in "$TMP/match.log" "$TMP/debrief.log"; do echo "----- $(basename "$f")"; cat "$f"; done
say "FAIL: $FAILS check(s) failed"; exit 1
