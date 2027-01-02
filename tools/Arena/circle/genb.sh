#!/bin/bash
# genb.sh DLL RATE RADIUS SIZE FROM: 500 decided fights, the lines for the balance picture
export DOTNET_ROOT=${DOTNET_ROOT:-/usr/lib/dotnet} BOT_GATES=1 ARENA_CLEAN=1 ARENA_TARGET=500
dotnet $1 style P12@$2 P12@$3 --size $4 --seeds 250 --from $5 2>&1 | grep -v "flown, " | grep "wins\|position\|deaths\|gun kills" | cut -c1-230
