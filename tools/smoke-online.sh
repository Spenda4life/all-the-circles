#!/usr/bin/env bash
# Smoke test of online play in the real game (issue #100): headless host and join copies of the game itself, so the
# game/ side (GameRoot's host, join, lobby and reconnect code) has run before the owner's play-test with friends.
#
#   tools/smoke-online.sh          # Linux; downloads the matching Godot .NET build once into the user cache
#   GODOT=/path/to/godot tools/smoke-online.sh   # any OS, e.g. Git Bash on Windows with the owner's editor
#
# Runs: 1 clean link; 2 --netlag=100 --netloss=5 on the join copy; 3 rejoin (kill -9 the join copy in the match, start it
# again with the same --token, it must take its jet back).
# Exit: 0 all pass; 1 a failure (both outputs printed); 2 could not run (names what is missing); 3 only known failures.
set -u

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT" || exit 2

say() { printf '[smoke] %s\n' "$*"; }
cannot() { say "could not run: $*"; exit 2; }

# Known failures: "run|exact text of the failure|#issue". A failure listed here makes the exit 3, not 1. Empty: none known.
KNOWN=()

# Lines allowed in a headless run's output although they match the error patterns, by exact text, each with why.
ALLOWED=()

# --- Godot -------------------------------------------------------------------------------------------------------
VERSION="$(sed -n 's/.*Godot\.NET\.Sdk\/\([0-9][0-9.]*\)".*/\1/p' AllTheCircles.csproj | head -n1)"
[ -n "$VERSION" ] || cannot "no Godot.NET.Sdk version in AllTheCircles.csproj"

if [ -z "${GODOT:-}" ]; then
    case "$(uname -s)" in Linux) ;; *) cannot "no GODOT set (the download is the Linux build; set GODOT to your Godot .NET editor)";; esac
    case "$(uname -m)" in x86_64) ;; *) cannot "no Godot download for $(uname -m); set GODOT";; esac
    CACHE="${XDG_CACHE_HOME:-$HOME/.cache}/all-the-circles/godot-$VERSION"
    NAME="Godot_v${VERSION}-stable_mono_linux_x86_64"
    GODOT="$CACHE/$NAME/Godot_v${VERSION}-stable_mono_linux.x86_64"
    if [ ! -x "$GODOT" ]; then
        command -v unzip >/dev/null || cannot "unzip not installed"
        URL="https://github.com/godotengine/godot/releases/download/${VERSION}-stable/${NAME}.zip"
        say "downloading Godot $VERSION (.NET, about 108 MB) once into $CACHE"
        mkdir -p "$CACHE" || cannot "cannot create $CACHE"
        curl -fsSL -o "$CACHE/godot.zip.part" "$URL" || cannot "download of $URL failed"
        mv "$CACHE/godot.zip.part" "$CACHE/godot.zip"
        unzip -q -o "$CACHE/godot.zip" -d "$CACHE" || cannot "unzip of $CACHE/godot.zip failed"
        rm -f "$CACHE/godot.zip"
        chmod +x "$GODOT" 2>/dev/null
        [ -x "$GODOT" ] || cannot "no Godot binary at $GODOT after unzip"
    else
        say "Godot $VERSION from cache: $GODOT"
    fi
fi
[ -e "$GODOT" ] || cannot "GODOT=$GODOT does not exist"
command -v dotnet >/dev/null || cannot "no .NET SDK (dotnet) on PATH"
command -v timeout >/dev/null || cannot "no timeout command"

# --- Scratch space: Godot's user:// (logs, player-token.txt, tuning.txt, replays) never touches a real install -----
TMP="$(mktemp -d 2>/dev/null || mktemp -d -t smoke)" || cannot "mktemp failed"
PIDS=()
cleanup() {
    for p in "${PIDS[@]:-}"; do [ -n "$p" ] && kill -9 "$p" 2>/dev/null; done
    rm -rf "$TMP"
}
trap cleanup EXIT
trap 'exit 1' INT TERM
# On Linux Godot's user:// lives under XDG_DATA_HOME. On Windows it is %APPDATA%, which this does not move: there --token
# keeps the install's player-token.txt untouched, and --norecord keeps replays and net logs out of it.
export XDG_DATA_HOME="$TMP/data" XDG_CONFIG_HOME="$TMP/config" XDG_CACHE_HOME="$TMP/cache"
mkdir -p "$XDG_DATA_HOME" "$XDG_CONFIG_HOME" "$XDG_CACHE_HOME"

# --- Build and import ---------------------------------------------------------------------------------------------
say "dotnet build AllTheCircles.csproj"
if ! dotnet build AllTheCircles.csproj -nologo -v q >"$TMP/build.log" 2>&1; then
    cat "$TMP/build.log"; say "FAIL: build"; exit 1
fi
if [ ! -d .godot ]; then
    say "first import (.godot/)"
    timeout 300 "$GODOT" --headless --path "$ROOT" --import >"$TMP/import.log" 2>&1
    [ -d .godot ] || { cat "$TMP/import.log"; cannot "Godot import made no .godot/"; }
fi

# --- Runs ---------------------------------------------------------------------------------------------------------
PORT=$((47810 + RANDOM % 150)) # not 47800, the game's default, so a running copy is never joined
FAILS=()   # "run|text"
fail() { FAILS+=("$1|$2"); say "FAIL run $1: $2"; }

# start <log> <limit s> <game args...>: one headless copy under a wall-clock limit; sets STARTED to its pid.
start() {
    local log="$1" limit="$2"; shift 2
    timeout -s KILL "$limit" "$GODOT" --headless --path "$ROOT" -- --norecord --botseat --netstats --port="$PORT" "$@" >"$log" 2>&1 &
    STARTED=$!
    PIDS+=("$STARTED")
}

# finish <run> <pid> <log> <who>: the copy must exit 0 inside its limit.
finish() {
    local rc; wait "$2"; rc=$?
    if [ "$rc" -eq 137 ] || [ "$rc" -eq 124 ]; then fail "$1" "$4 did not quit inside its time limit"
    elif [ "$rc" -ne 0 ]; then fail "$1" "$4 exited $rc"; fi
}

# clean <run> <log> <who>: no unhandled exception, ERROR: or SCRIPT ERROR: line, apart from ALLOWED ones.
clean() {
    local line ok a
    while IFS= read -r line; do
        ok=0
        for a in "${ALLOWED[@]:-}"; do [ -n "$a" ] && [ "$line" = "$a" ] && ok=1; done
        [ "$ok" -eq 0 ] && { fail "$1" "$3 printed: $line"; return; }
    done < <(grep -E 'Unhandled exception|ERROR:|SCRIPT ERROR:' "$2")
}

host_ok() { grep -qE '^\[net\] host: 1 remote, .*phase (Playing|Over)' "$2" || fail "$1" "host never printed '[net] host: 1 remote' with the match running"; }
client_ok() { grep -qE '^\[net\] client: InMatch, round trip [0-9]+ ms' "$2" || fail "$1" "$3 never printed '[net] client: InMatch' with a round trip"; }

show() { local f; for f in "$@"; do echo "----- $(basename "$f")"; cat "$f"; done; }

# pair <run> <join args...>: host and join copy for a 30 s match.
pair() {
    local run="$1"; shift
    local h="$TMP/run$run-host.log" j="$TMP/run$run-join.log" hp jp
    say "run $run: host + join $*"
    # The host quits a few seconds after the join copy: with fake lag the client's world runs behind the host's.
    start "$h" 120 --host --autostart=2 --quit=34 --token=5A0A0A0A0A0A0001; hp=$STARTED
    sleep 2
    start "$j" 120 --join=127.0.0.1 --quit=30 --token=5A0A0A0A0A0A0002 "$@"; jp=$STARTED
    finish "$run" "$hp" "$h" host; finish "$run" "$jp" "$j" join
    host_ok "$run" "$h"; client_ok "$run" "$j" join
    clean "$run" "$h" host; clean "$run" "$j" join
    RUNLOGS+=("$h" "$j")
}

last_t() { grep -E '^\[net\] client: ' "$1" | tail -n1 | sed -n 's/.*t=\([0-9]*\).*/\1/p'; }

# killcopy <pid>: kill -9 a copy started by start(), which is the pid of its timeout wrapper. On Linux that kills Godot,
# the wrapper's child. In Git Bash on Windows Godot is a native process the signal never reaches, so taskkill takes the
# wrapper's Windows process tree.
killcopy() {
    if [ -r "/proc/$1/winpid" ] && command -v taskkill >/dev/null; then taskkill //F //T //PID "$(cat "/proc/$1/winpid")" >/dev/null 2>&1
    else pkill -KILL -P "$1" 2>/dev/null; kill -9 "$1" 2>/dev/null; fi
}

rejoin() {
    local run=3 h="$TMP/run3-host.log" j1="$TMP/run3-join1.log" j2="$TMP/run3-join2.log" hp jp i t1 t2
    say "run 3: rejoin"
    if [ ! -r "/proc/$$/winpid" ] && ! command -v pkill >/dev/null; then fail 3 "cannot run here: no pkill to kill -9 the join copy"; RUN3_CANNOT=1; return; fi
    # The host's match lasts 75 s: up to ~20 s to InMatch, the 10 s wait below, ~10 s to rejoin and 20 s of match after.
    start "$h" 180 --host --autostart=2 --quit=75 --token=5A0A0A0A0A0A0003; hp=$STARTED
    sleep 2
    start "$j1" 120 --join=127.0.0.1 --token=5A0A0A0A0A0A0004; jp=$STARTED
    for i in $(seq 1 60); do grep -q '^\[net\] client: InMatch' "$j1" && break; sleep 1; done
    if ! grep -q '^\[net\] client: InMatch' "$j1"; then
        fail 3 "first join copy never reached InMatch"; killcopy "$jp"
        wait "$jp" 2>/dev/null; wait "$hp" 2>/dev/null; RUNLOGS+=("$h" "$j1"); return
    fi
    sleep 6 # a few seconds of match, so the stats line has a t= into it
    killcopy "$jp"; wait "$jp" 2>/dev/null
    # GD.Print flushes each line in a debug (editor) build, so the killed copy's last stats line is in its log.
    t1="$(last_t "$j1")"
    say "run 3: killed the join copy at t=${t1:-?}"
    # Wait past NetConfig.Timeout (6 s) plus a margin: the host ignores the same token until the old peer times out, and a
    # fresh client that hears nothing gives up after the same 6 s.
    sleep 10
    start "$j2" 120 --join=127.0.0.1 --token=5A0A0A0A0A0A0004 --quit=55; jp=$STARTED
    finish 3 "$hp" "$h" host; finish 3 "$jp" "$j2" "second join copy"
    clean 3 "$h" host; clean 3 "$j1" "first join copy"; clean 3 "$j2" "second join copy"
    t2="$(grep -E '^\[net\] client: InMatch' "$j2" | tail -n1 | sed -n 's/.*t=\([0-9]*\).*/\1/p')"
    if [ -z "$t2" ]; then fail 3 "second join copy never reached InMatch (did the match end first? see the host's phase)"
    elif [ -z "$t1" ] || [ "$t2" -le "$t1" ]; then fail 3 "second join copy's t=$t2 is not later than the killed copy's t=${t1:-none}"; fi
    # The host must drop to 0 remote after the kill and come back to 1 remote.
    awk '/^\[net\] host: 0 remote/{z=1} z && /^\[net\] host: 1 remote/{ok=1} END{exit !ok}' "$h" \
        || fail 3 "host never went back to '1 remote' after the drop"
    RUNLOGS+=("$h" "$j1" "$j2")
}

RUNLOGS=()
RUN3_CANNOT=0
pair 1
pair 2 --netlag=100 --netloss=5
rejoin

# --- Verdict ------------------------------------------------------------------------------------------------------
for f in "${RUNLOGS[@]}"; do echo "----- last lines of $(basename "$f")"; grep -E '^\[net\]' "$f" | tail -n 3; done
if [ "${#FAILS[@]}" -eq 0 ]; then say "PASS: all 3 runs (port $PORT)"; exit 0; fi
unknown=0
for x in "${FAILS[@]}"; do
    known=""
    for k in "${KNOWN[@]:-}"; do [ -n "$k" ] && [ "${k%|*}" = "$x" ] && known="${k##*|}"; done
    if [ -n "$known" ]; then say "known failure ($known): ${x#*|}"; else unknown=1; fi
done
if [ "$unknown" -eq 1 ]; then
    if [ "$RUN3_CANNOT" -eq 1 ] && [ "${#FAILS[@]}" -eq 1 ]; then say "runs 1-2 passed; run 3 could not run here"; exit 2; fi
    show "${RUNLOGS[@]}"; say "FAIL: ${#FAILS[@]} check(s) failed"; exit 1
fi
say "only known failures"; exit 3
