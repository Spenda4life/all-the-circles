#!/bin/bash
# allround.sh DLL START PREFIX SIZE JETS SEEDS FROM OUTDIR FOE [FOE ...]: one round of moving every number of a pairing at once (all.py, "grad", slope.py), then
# the start and two lengths of step counted on the same fresh seeds. SEEDS: 1400 in 2v2 is about 20 minutes on 4 cores, in 1v1 about 8. CONFIRM=150 seeds.
set -e
D=$1 S=$2 P=$3 Z=$4 J=$5 N=$6 F=$7 O=$8; shift 8
export DOTNET_ROOT=${DOTNET_ROOT:-/usr/lib/dotnet} BOT_GATES=1 ARENA_CLEAN=1
export SIZE=$Z; mkdir -p $O; export SPEC=$O/spec
python3 tools/Arena/circle/all.py $S $P $Z $J ${STEP:-0.1} "$@" > $SPEC; echo "$(grep -c '^x' $SPEC) numbers"
dotnet $D grad $SPEC --seeds $N --from $F --csv $O/grad-$F.csv
for L in ${LENGTHS:-0.15 0.35}; do python3 tools/Arena/circle/slope.py $S $O/step-$L.txt $L $O/grad-*.csv > $O/slope-$L.log; done
head -3 $O/slope-$L.log; tail -1 $O/slope-$L.log; sed -n 4,16p $O/slope-$L.log
for f in "$@"; do for c in $S $O/step-*.txt; do echo "$(basename $c) v $(basename $f): $(dotnet $D vs P12@$c P12@$f --jets $J --size $Z --seeds ${CONFIRM:-150} --from $((F + 5000000)) 2>&1 | grep -oP 'v\d:\s+\K[\d.]+ ±[\d.]+|left out \d+ of \d+' | tr '\n' ' ')"; done; done
