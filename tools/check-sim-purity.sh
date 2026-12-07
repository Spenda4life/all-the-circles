#!/usr/bin/env bash
# Fails if the engine-free code references Godot in code:
#   sim/         the simulation (game, SimTests, BalanceHarness, NetTest, a future headless server)
#   game/Audio/  generated sound (compiled by SoundLab without the engine)
#   tools/       the headless tool projects themselves (build output skipped)
# They may use System.* only, so they can be tested, balanced and run without the engine.
# Runs under Linux bash and Git Bash on Windows (GNU grep, POSIX classes only).
# Usage: tools/check-sim-purity.sh [repo-root]   (default: this script's repository; SimTests passes a fixture root)
set -euo pipefail

root="${1:-$(dirname "$0")/..}"
cd "$root"

dirs=(sim game/Audio tools)
for d in "${dirs[@]}"; do
    if [ ! -d "$d" ]; then
        echo "check-sim-purity: missing folder $d under $(pwd)" >&2
        exit 2
    fi
done

# Code references only: using directives, Godot namespaces and types. Comments that mention "the Godot layer" are fine.
# [[:space:]] also matches the \r of a CRLF checkout on Windows.
pattern='^[[:space:]]*using[[:space:]]+(static[[:space:]]+)?Godot([[:space:];.=]|$)|(^|[^[:alnum:]_])Godot\.|\[(Export|Tool|GlobalClass)([^[:alnum:]_]|$)|:[[:space:]]*(Node|Node3D|Resource|RefCounted|GodotObject)([^[:alnum:]_]|$)'

hits=$(grep -rnE --include='*.cs' --exclude-dir=bin --exclude-dir=obj --exclude-dir=out "$pattern" "${dirs[@]}" || true)

if [ -n "$hits" ]; then
    echo "sim/, game/Audio/ and tools/ must not reference Godot:" >&2
    echo "$hits" >&2
    exit 1
fi
echo "sim/, game/Audio/ and tools/ are engine-free."
