#!/bin/bash
# The learned judge taught over and over by its own fights: selfplay.sh ARENA_DLL BOT NUMBERS.txt FIRST_ID ROUNDS SEEDS [ARENA_BASE_NET]
# Each round: fights among the bot, itself with the last net at several weights, and the net before; a new net from the last three
# rounds' fights; then the new net against the bot without one.
dll=$1; bot=$2@$3; id=$4; rounds=$5; seeds=$6; prev=$7; W=/tmp/sp; mkdir -p $W
for r in $(seq $rounds); do
  o=$((id - 1)); [ $r = 1 ] && [ -n "$prev" ] && o=$prev
  p=$((o - 1)); [ -d tools/Arena/nets/$p ] || p=$o
  dotnet $dll record $bot $bot:NetId=$o,WNet=2 $bot:NetId=$o,WNet=6 $bot:NetId=$o,WNet=12 $bot:NetId=$o,WNet=25 $bot:NetId=$p,WNet=12 \
    --seeds $seeds --from $((120000000 + id * 100000 + 10000 * r)) --csv $W/$id.bin >> $W/log
  python3 tools/Arena/learn.py $id ${TAU:-30} ${SAM:-0.3} $(ls -t $W/*.bin | head -3) >> $W/log
  for w in 2 6 12; do echo "net $id weight $w: $(dotnet $dll vs $bot:NetId=$id,WNet=$w $bot --seeds 40 --from $((60000 + id * 100)) | grep "%\|^   r" | sed 's/.*1v1://' | tr -s ' ' | tr '\n' ';')" | tee -a $W/log; done
  id=$((id + 1))
done
