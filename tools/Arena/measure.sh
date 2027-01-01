#!/bin/bash
# One new generation measured in full; stops and goes on where it was. Block B..B+2,099 must be fresh, except to go on with a run:
#   DLL=/path/Arena.dll NEW=G12 OLD=G11 B=1410000 OUT=tools/Arena/results/ladder-G12.txt tools/Arena/measure.sh
cd "$(dirname "$0")/../.."; T=tools/Arena/tuned; O=${OUT:?}; B=${B:?}; dll=${DLL:?}; G=P12@$T/${NEW:?}.txt; S=P12@$T/${OLD:?}.txt
touch $O
once() { local key="# $*"; grep -qxF "$key" $O && return; local r; r=$(dotnet $dll "$@" 2>/dev/null) && printf '%s\n%s\n' "$key" "$r" >> $O; }
once vs $G $S --seeds 500 --from $B
once vs $G $S --size 2 --seeds 150 --from $((B+500))
once vs $G Gen1 --seeds 200 --from $B
once vs $G Gen1 --size 2 --seeds 150 --from $((B+500))
once balance $G --seeds 300 --from $((B+700))
once vs $G $S --size 4 --seeds 200 --from $((B+1000))
for j in RR XX RX; do once vs $G $G --jets $j --seeds 300 --from $((B+1500)); done
# EXTRA: more earlier generations, such as P12@$T/G11.txt for G13.
for f in $EXTRA P12@$T/S11.txt P12@$T/S10.txt P12@$T/S9.txt P10@$T/S8.txt P10@$T/S7.txt P10@$T/S6.txt P10@$T/S5.txt P10@$T/S4.txt P10@$T/S3.txt P3@$T/P3.txt; do
  once vs $G $f --seeds 67 --from $((B+2000)); once vs $S $f --seeds 67 --from $((B+2000)); done
echo "# done" >> $O
