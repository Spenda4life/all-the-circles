#!/bin/bash
# beat.sh NAME PAIRING HANDS.axes: an exploiter of S11, plan then hands, 25 minutes each, then 600 fresh fights against S11 and 300 against itself.
cd "$(dirname "$0")/../.."
export ARENA_SAM=0.5 ARENA_CRASH=0.5 ARENA_MIDAIR=0.5 LEAGUE_STEP=0.2
D=${ARENA_DLL:-tools/Arena/bin/Release/net8.0/Arena.dll} T=tools/Arena/tuned
for ax in $T/plan.axes $T/$3; do python3 tools/Arena/league.py $D P12 $T/$1.txt 25 1 "P12@$T/S11.txt" $ax $2; done
unset ARENA_SAM ARENA_CRASH ARENA_MIDAIR
{ dotnet $D vs P12@$T/$1.txt P12@$T/S11.txt --jets $2 --seeds 300 --from ${4:-220000}
  dotnet $D vs P12@$T/$1.txt P12@$T/$1.txt --jets $2 --seeds 150 --from $((${4:-220000}+5000)); } | tee $T/$1.check.log
