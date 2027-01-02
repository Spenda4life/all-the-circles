#!/bin/bash
# m.sh NAME "TRIAL" SIZE-OPTIONS SEEDS FROM [RATE SET] [RADIUS SET]: one setup flown and read; NO_SAMS, ARENA_FIRST, ARENA_LONGEST from outside
export BOT_GATES=1 MATCH_TODAY=0.9.3 DOTNET_ROOT=${DOTNET_ROOT:-/usr/lib/dotnet}; cd "$(dirname $0)/../../../.."
M=${M:-/tmp/m}; mkdir -p $M; C=tools/Arena/circle
TRIAL="$2" dotnet ${DLL:-/tmp/mb/Arena.dll} mech P12@${6:-$C/rate-best.txt} P12@${7:-$C/radius-best.txt} $3 --seeds $4 --from $5 --csv $M/$1.csv && python3 $C/mech/mech.py $M/$1.csv | tee -a $M/all.txt
