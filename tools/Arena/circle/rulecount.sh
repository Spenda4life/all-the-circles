#!/bin/bash
# rulecount.sh RATESET RADIUSSET SIZE FROM OUT: 500 decided fights under the trial rule (env TRIAL to change it, TRIAL= for the game as it is), with circles and deaths
export DOTNET_ROOT=${DOTNET_ROOT:-/usr/lib/dotnet} BOT_GATES=1 ARENA_CLEAN=1 ARENA_TARGET=${ARENA_TARGET:-500} TRIAL=${TRIAL-rate.Flares=104,radius.Flares=104,Missile.ArmTime=1.75}
dotnet ${DLL:-/tmp/bin/Arena.dll} style "P12@$1" "P12@$2" --seeds 1000 --from $4 --size $3 --threads 4 > $5 2>&1
grep -vE "flown, .*decided" $5
