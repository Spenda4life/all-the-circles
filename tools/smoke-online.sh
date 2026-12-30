#!/usr/bin/env bash
# Smoke test of online play in the real game (issue #100): headless host and join copies of the game itself, so the
# game/ side (GameRoot's host, join, lobby and reconnect code) has run before the owner's play-test with friends.
#
#   tools/smoke-online.sh          # Linux; downloads the matching Godot .NET build once into the user cache
#   tools/smoke-online.sh 4 6      # only these runs; BOTS=medium (default hard) picks the bots, PORT= the port
#   GODOT=/path/to/godot tools/smoke-online.sh   # any OS, e.g. Git Bash on Windows with the owner's editor
#
# Runs (the join copy flies the radius jet in 1 and 2, the host the rate jet): 1 clean link; 2 --netlag=100 --netloss=5 on the join copy; 3 rejoin (kill -9 the join copy in the match, start it
# again with the same --token, it must take its jet back); 4 the debrief online (issue #139): a short match (--tuning puts
# the teams 4 km apart) that the host records; the join copy (--netlag=50 --netloss=5) fetches the host's replay at the
# results screen, the host opens its debrief at 8x a few seconds later (--hostdebrief), and the join copy watches it
# (--fetchdebrief), its own dev settings differing from the host's: its debrief opens when the host's does, follows it to the end, and must still be in the game then.
# 5 no match: --quit copies that get none (the port is taken, nobody is hosting, nobody joins) must close themselves, exit 1.
# 6 attack and defend's two rounds: a short round 1, its debrief on both copies, and round 2 starting by itself with nobody
# touching the host.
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
. "$ROOT/tools/smoke-godot.sh"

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
BOTS="${BOTS:-hard}" # the level that thinks the most
PORT="${PORT:-$((47810 + RANDOM % 150))}" # not 47800, the game's default, so a running copy is never joined
FAILS=()   # "run|text"
fail() { FAILS+=("$1|$2"); say "FAIL run $1: $2"; }

# start <log> <limit s> <game args...>: one headless copy under a wall-clock limit; sets STARTED to its pid. RECORD=1: the
# copy records its matches (run 4's host; on Windows that writes a replay into the install's user://replays/).
start() {
    local log="$1" limit="$2" rec=--norecord; shift 2
    [ "${RECORD:-0}" = 1 ] && rec=--noupdatecheck
    timeout -s KILL "$limit" "$GODOT" --headless --path "$ROOT" -- "$rec" --botseat "--bots=$BOTS" --netstats --port="$PORT" "$@" >"$log" 2>&1 &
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
    start "$j" 120 --join=127.0.0.1 --jet=radius --quit=30 --token=5A0A0A0A0A0A0002 "$@"; jp=$STARTED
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

# The debrief online: the host shares its replay when the match ends, opens its debrief at 8x 4 s later and stays 3 s past
# its end; the join copy fetches the replay, watches the host's debrief to the end and quits.
debrief() {
    local run=4 h="$TMP/run4-host.log" j="$TMP/run4-join.log" hp jp hk jk tune="$TMP/short-match.txt" own="$TMP/friends-own.txt" m
    say "run 4: the debrief online"
    printf 'General.Team start distance (m) = 4000\n' >"$tune"
    # The friend's own dev settings differ: an online match flies the host's only, and so does its debrief.
    printf 'General.Team start distance (m) = 20000\nGun.Damage per hit up close = 50\nGun.Spread (x0.001 rad, 0 = none) = 10\nRate computer.Max g = 5\n' >"$own"
    command -v cygpath >/dev/null && { tune="$(cygpath -m "$tune")"; own="$(cygpath -m "$own")"; } # Git Bash: Godot wants a Windows path
    # 640 s: a match can last until the SAM sites end it, about 8 minutes, and both copies must outlast the debrief after it.
    RECORD=1 start "$h" 700 --host --autostart=2 --quit=640 --hostdebrief --tuning="$tune" --token=5A0A0A0A0A0A0005; hp=$STARTED
    sleep 2
    start "$j" 700 --join=127.0.0.1 --quit=640 --fetchdebrief --tuning="$own" --netlag=50 --netloss=5 --token=5A0A0A0A0A0A0006; jp=$STARTED
    finish "$run" "$hp" "$h" host; finish "$run" "$jp" "$j" join
    host_ok "$run" "$h"; client_ok "$run" "$j" join
    clean "$run" "$h" host; clean "$run" "$j" join
    grep -q '^\[tuning\] .*Damage per hit up close = 50' "$j" || fail "$run" "the join copy never took its own different settings"
    grep -q '^\[debrief\] fetched the host.s replay: .*hash ok' "$j" || fail "$run" "join never printed '[debrief] fetched the host's replay ... hash ok'"
    grep -q '^\[debrief\] reached the end: ' "$j" || fail "$run" "join's debrief never printed '[debrief] reached the end'"
    grep -q '^\[debrief\] reached the end: .*held yes' "$j" || fail "$run" "the host's replay did not hold on the join copy"
    grep -q '^\[debrief\] reached the end: .*watching the host.s' "$j" || fail "$run" "the join copy did not watch the host's debrief"
    grep -q '^\[debrief\] reached the end: .*shown to everyone' "$h" || fail "$run" "the host's debrief never reached the end shown to everyone"
    grep -qE '^\[net\] host: 1 remote, .*phase Debrief' "$h" || fail "$run" "the host never printed '[net] host: 1 remote' with its debrief open"
    # The final kill's replay: each copy plays its own from what it saw, and they must agree on whether there is one and whose.
    hk="$(sed -n 's/^\[killcam\] \(.*\), tick .*/\1/p' "$h" | head -n1)"; jk="$(sed -n 's/^\[killcam\] \(.*\), tick .*/\1/p' "$j" | head -n1)"
    say "run 4: final kill on the host: ${hk:-none}; on the join copy: ${jk:-none}"
    [ "$hk" = "$jk" ] || fail "$run" "the final kill's replay differs: host '${hk:-none}', join '${jk:-none}'"
    m="$(sed -n 's/^\[debrief\] marked \([0-9]*\) of \([0-9]*\) events.*/\1 \2/p' "$j" | tail -n1)"
    if [ -z "$m" ]; then fail "$run" "join's debrief never printed '[debrief] marked N of N events'"
    else set -- $m; [ "$1" = "$2" ] || fail "$run" "join's debrief marked $1 of $2 events"; fi
    RUNLOGS+=("$h" "$j")
}

# gave_up <pid> <log> <who> <why>: the copy must quit by itself with exit 1, saying why.
gave_up() {
    local rc; wait "$1"; rc=$?
    [ "$rc" -eq 1 ] || fail 5 "$3 exited $rc, not 1 (137: it never quit)"
    grep -qF "[quit] no match started ($4" "$2" || fail 5 "$3 never printed '[quit] no match started ($4'"
    clean 5 "$2" "$3"
}

nomatch() {
    local w="$TMP/run5-waiting.log" p="$TMP/run5-port-taken.log" j="$TMP/run5-no-host.log" wp pp jp
    say "run 5: no match starts"
    start "$w" 100 --host --autostart=2 --quit=5 --token=5A0A0A0A0A0A0007; wp=$STARTED
    for _ in $(seq 1 30); do grep -q '^\[net\] host: ' "$w" && break; sleep 1; done # it has the port now
    start "$p" 45 --host --autostart=1 --quit=5 --token=5A0A0A0A0A0A0008; pp=$STARTED
    start "$j" 45 --join=127.0.0.1:$((PORT + 150)) --quit=5 --token=5A0A0A0A0A0A0009; jp=$STARTED
    gave_up "$pp" "$p" "the host without a port" "Menu): Couldn't host on port"
    gave_up "$jp" "$j" "the join copy without a host" "Menu): "
    gave_up "$wp" "$w" "the host nobody joined" "Lobby): "
    RUNLOGS+=("$w" "$p" "$j")
}

rounds() {
    local run=6 h="$TMP/run6-host.log" j="$TMP/run6-join.log" hp jp tune="$TMP/short-rounds.txt"
    say "run 6: attack and defend, a debrief between its rounds"
    printf 'Airfield.Attackers start this far out (m) = 6000\nAirfield.Carrier group arrives after (s) = 60\n' >"$tune"
    command -v cygpath >/dev/null && tune="$(cygpath -m "$tune")"
    RECORD=1 start "$h" 300 --host --airfield --autostart=2 --quit=200 --tuning="$tune" --token=5A0A0A0A0A0A000A; hp=$STARTED
    sleep 2
    start "$j" 300 --join=127.0.0.1 --quit=200 --netlag=50 --netloss=5 --token=5A0A0A0A0A0A000B; jp=$STARTED
    finish "$run" "$hp" "$h" host; finish "$run" "$jp" "$j" join
    host_ok "$run" "$h"; client_ok "$run" "$j" join
    clean "$run" "$h" host; clean "$run" "$j" join
    [ "$(grep '^\[round\]' "$h" | tr '\n' '|')" = "[round] 1 begins|[round] over: its debrief opens|[round] 2 begins|" ] || fail "$run" "the host did not go round 1, debrief, round 2"
    [ "$(grep '^\[round\]' "$j" | tr '\n' '|')" = "[round] 1 begins|[round] over: watching the host's debrief of it|[round] 2 begins|" ] || fail "$run" "the join copy did not go round 1, the host's debrief, round 2"
    RUNLOGS+=("$h" "$j")
}

RUNLOGS=()
RUN3_CANNOT=0
RUNS=" ${*:-1 2 3 4 5 6} "
want() { [[ "$RUNS" == *" $1 "* ]]; }
want 1 && pair 1
want 2 && pair 2 --netlag=100 --netloss=5
want 3 && rejoin
want 4 && debrief
want 5 && nomatch
want 6 && rounds

# --- Verdict ------------------------------------------------------------------------------------------------------
for f in "${RUNLOGS[@]}"; do echo "----- last lines of $(basename "$f")"; grep -E '^\[(net|round|debrief|quit)\]' "$f" | tail -n 4; done
if [ "${#FAILS[@]}" -eq 0 ]; then say "PASS: runs$RUNS(port $PORT, $BOTS bots)"; exit 0; fi
unknown=0
for x in "${FAILS[@]}"; do
    known=""
    for k in "${KNOWN[@]:-}"; do [ -n "$k" ] && [ "${k%|*}" = "$x" ] && known="${k##*|}"; done
    if [ -n "$known" ]; then say "known failure ($known): ${x#*|}"; else unknown=1; fi
done
if [ "$unknown" -eq 1 ]; then
    if [ "$RUN3_CANNOT" -eq 1 ] && [ "${#FAILS[@]}" -eq 1 ]; then say "the other runs passed; run 3 could not run here"; exit 2; fi
    show "${RUNLOGS[@]}"; say "FAIL: ${#FAILS[@]} check(s) failed"; exit 1
fi
say "only known failures"; exit 3
