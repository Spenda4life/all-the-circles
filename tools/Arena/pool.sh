#!/bin/bash
# pool.sh BIN SIZE SEEDS FROM SET...  mean of wins of 100 v earlier generations, the same seeds for every set
B=$1 Z=$2 N=$3 F=$4; shift 4; D=/home/user/all-the-circles/tools/Arena/tuned
for g in ${FOES:-S6 S9 G11 G13n G15 G17 G18 N0}; do l="$g"; for x in "$@"; do
 l="$l $($B/Arena vs P12@/tmp/w/$x.txt P12@$D/$g.txt --size $Z --seeds $N --from $F | grep -m1 'v[24]:' | grep -oE '[0-9.]+ ±' | cut -d' ' -f1)"; done; echo "$l"; F=$((F+1000)); done | awk -v h="$*" 'BEGIN{print "foe",h}{print;for(i=2;i<=NF;i++)s[i]+=$i;n++}END{printf "mean";for(i=2;i<=NF;i++)printf " %.1f",s[i]/n;print ""}'
