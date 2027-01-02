#!/bin/bash
# ideas.sh SEEDS FROM [BASE] [FOE] < lines of settings ("-" = none): the rate jet's 1v1 ideas one by one, each on its own, same seeds, draws and SAM endings left out. One line each.
export DOTNET_ROOT=${DOTNET_ROOT:-/usr/lib/dotnet} BOT_GATES=1 ARENA_CLEAN=1 D=${DLL:-/tmp/bin/Arena.dll}
C=$(cd "$(dirname "$0")" && pwd); N=$1 F=$2 B=${3:-$C/rate-best.txt} O=${4:-$C/radius-best.txt}
while read -r s; do
  [ -z "$s" ] && continue
  a=$B; [ "$s" != - ] && { [[ $B == *:* ]] && a="$B,$s" || a="$B:$s"; }
  r=$(dotnet $D vs "P12@$a" "P12@$O" --jets ${J:-R} --size ${SZ:-1} --seeds $N --from $F --threads ${T:-4} 2>&1)
  echo "$(echo "$r" | grep -oP '[12]v[12]:\s+\K.*' || echo "$r" | head -3) | $(echo "$r" | grep -oP 'left out \d+') | gun $(echo "$r" | grep -oP 'kills by gun \K.*?(?= \|)') | behind $(echo "$r" | grep -oP 'from behind \K\S+') | SAM $(echo "$r" | grep -oP 'SAM \K\d+:\d+') ground $(echo "$r" | grep -oP 'ground \K\S+') | $(echo "$r" | grep -oP 'median.*') | o:d $(echo "$r" | grep -oP 'defensive \K\S+') $(echo "$r" | grep -oP 'flown.*') | $s"
done
