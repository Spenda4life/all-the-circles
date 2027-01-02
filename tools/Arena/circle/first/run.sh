#!/bin/bash
# run.sh DLL SEED0 OUT: one machine's share of a round, from the repo's root
sed "s#SEED0#$2#;s#OUT#$3#" tools/Arena/circle/first/${SPEC:-f1}.spec > /tmp/first-$2.spec
export DOTNET_ROOT=${DOTNET_ROOT:-/usr/lib/dotnet} BOT_GATES=1 ARENA_CLEAN=1 ARENA_FIRST=1 ARENA_MIDAIR=0.5 ARENA_CRASH=0.5
exec dotnet $1 tune /tmp/first-$2.spec
