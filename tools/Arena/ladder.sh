#!/bin/bash
# Each generation against the one before and against the first, in 1v1 and 2v2, then its jet balance, on seeds of its own:
#   ladder.sh ARENA_DLL FROM OUT.txt ENTRANT...
# Step i flies seeds FROM + 1000 i + 0..499 in 1v1 (3,000 fights v the one before, the
# first 200 v the first, 1,200), 500..649 in 2v2 (300) and 700..999 for the balance (600).
# The newest generation comes first. Run it again after a stop and it goes on where it was: a result already in OUT.txt is not flown twice.
dll=$1; from=$2; out=$3; shift 3; g=("$@"); touch $out
once() { # a line in OUT.txt says what was run; the result follows
  local key="# $*"; grep -qxF "$key" $out && return
  local r; r=$(dotnet $dll "$@" 2>/dev/null) && printf '%s\n%s\n' "$key" "$r" >> $out
}
for ((i = ${#g[@]} - 1; i >= 0; i--)); do
  s=$((from + 1000 * i))
  if ((i > 0)); then
    once vs ${g[i]} ${g[i-1]} --seeds 500 --from $s
    once vs ${g[i]} ${g[i-1]} --size 2 --seeds 150 --from $((s + 500))
  fi
  if ((i > 1)); then
    once vs ${g[i]} ${g[0]} --seeds 200 --from $s
    once vs ${g[i]} ${g[0]} --size 2 --seeds 150 --from $((s + 500))
  fi
  once balance ${g[i]} --seeds 300 --from $((s + 700))
done
