#!/usr/bin/env bash
# Fails if the engine-free simulation (sim/) references Godot in code.
# sim/ may use System.* only, so it can be tested, balanced and run headless without the engine.
set -euo pipefail
cd "$(dirname "$0")/.."

# Code references only: using directives, Godot namespaces and types. Comments that mention "the Godot layer" are fine.
hits=$(grep -rnE --include='*.cs' '^\s*using\s+(static\s+)?Godot|\bGodot\.|\[(Export|Tool|GlobalClass)\b|:\s*(Node|Node3D|Resource|RefCounted|GodotObject)\b' sim || true)

if [ -n "$hits" ]; then
    echo "sim/ must not reference Godot:" >&2
    echo "$hits" >&2
    exit 1
fi
echo "sim/ is engine-free."
