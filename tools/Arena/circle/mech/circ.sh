#!/bin/bash
# circ.sh [SEEDS] [FROM] < lines NAME|TRIAL: 1v1 wins, two-circle and one-circle gains of the rate jet, two rate sets (RATES) v $XS
cd "$(dirname $0)/../../../.."; export BOT_GATES=1 MATCH_TODAY=0.9.3 ARENA_CLEAN=1; N=tools/Arena/circle/night
while IFS='|' read -r n t; do for r in ${RATES:-rate-g3 rate-g2}; do
 o=$(TRIAL="$t" dotnet /tmp/mb/Arena.dll style P12@$N/$r.txt P12@$N/${XSET:-radius-g5}.txt --size 1 --seeds ${1:-100} --from ${2:-79000000} 2>/dev/null)
 echo "$n $r: wins $(grep -oP 'jet wins \K[\d.]+ ±[\d.]+' <<<"$o"), $(grep -oP 'position gained by the rate jet: \K.*(?=, neither)' <<<"$o")" | tee -a /tmp/m/circ.txt; done; done
