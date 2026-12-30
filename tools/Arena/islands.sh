#!/bin/bash
# One phase of evolution on each of several starts, one after another: islands.sh TAG AXES STEP MINUTES SEED0 START.txt...
# START.txt becomes START-TAG.txt beside it; every result is then flown v the foe on 200 fresh seeds (400 fights) with no ARENA_ weights.
D=${D:?arena dll}; FOE=${FOE:-P12@tools/Arena/tuned/G12.txt}; OLD=${OLD:-P10@tools/Arena/tuned/S6.txt}; JETS=${JETS:-XX}
tag=$1 axes=$2 step=$3 min=$4 seed=$5; shift 5
for s in "$@"; do
  o=${s%.txt}-$tag.txt; seed=$((seed + 100000))
  { echo "gen P12"; echo "start $s"; echo "against $FOE $FOE $OLD"; echo "jets $JETS"; echo "people 16"; echo "seeds 5"; echo "seed0 $seed"; echo "minutes $min"; echo "step $step"; echo "out $o"
    grep -v '^#' tools/Arena/tuned/$axes.axes | grep . | sed "s/^/x $JETS./"; } > ${o%.txt}.spec
  ARENA_SAM=0.5 ARENA_CRASH=0.5 ARENA_MIDAIR=0.5 dotnet $D tune ${o%.txt}.spec > ${o%.txt}.out 2>&1
  echo "$(date +%H:%M) $(basename $o) $(grep round ${o%.txt}.out | awk 'NR%8==1{printf "%s ",$5}')"
  dotnet $D vs P12@$o $FOE --jets $JETS --seeds 200 --from ${CHECK:-70000} | sed -n '1p;3,4p'
done
