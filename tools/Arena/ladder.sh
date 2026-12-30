#!/bin/bash
# Each generation against the one before and against the first, fresh seeds: ladder.sh ARENA_DLL FROM OUT.csv SEEDS_PREV SEEDS_FIRST SEEDS_2V2 ENTRANT...
dll=$1; from=$2; out=$3; a=$4; b=$5; c=$6; shift 6; g=("$@")
for ((i = 1; i < ${#g[@]}; i++)); do
  dotnet $dll vs ${g[i]} ${g[i-1]} --seeds $a --from $((from + 1000 * i)) --csv $out
  dotnet $dll vs ${g[i]} ${g[0]} --seeds $b --from $((from + 1000 * i + 600)) --csv $out
  dotnet $dll vs ${g[i]} ${g[i-1]} --size 2 --seeds $c --from $((from + 1000 * i + 700)) --csv $out
  dotnet $dll vs ${g[i]} ${g[0]} --size 2 --seeds $c --from $((from + 1000 * i + 700)) --csv $out
done
for e in "${g[@]}"; do echo "$e $(dotnet $dll balance $e --seeds 300 --from $((from + 9000)))"; done
