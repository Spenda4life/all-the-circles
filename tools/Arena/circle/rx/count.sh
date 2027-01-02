#!/bin/bash
# From the repository's root: count.sh SEEDS FROM FILE...   each file's rate jet v six fixed radius jets, all on the same seeds (2 fights a seed).
# Export the pull switch HELPERS.md names first. One fight a thread, four runs at a time; prints as they end.
n=$1; f=$2; shift 2; T=tools/Arena
for s in "$@"; do for o in $T/tuned/R22.txt $T/circle/xs.txt $T/tuned/G20.txt $T/tuned/G19.txt $T/tuned/G17.txt $T/tuned/G15.txt; do echo "$n $f $o $s"; done; done | xargs -P4 -L1 bash $T/circle/rx/v.sh
