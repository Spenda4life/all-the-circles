# count.sh FROM SEEDS: trained and untrained pairs against each other, on the three jet changes and on today's game
cd /home/user/gates; export BOT_GATES=1; C="rate.MaxG=11,radius.FastTurnDrag=1,radius.GateSwitch=1"; D=tools/Arena/change2
one() { r=$(TRIAL="$2" dotnet /tmp/btr/Arena.dll style P12@$3 P12@$4 --size 2 --seeds $S --from $F)
echo "$1 | rate $(basename $3) v radius $(basename $4) | $(echo "$r" | sed -n 's/.*wins \(.*\) of 100 (\(.*\) fights)/wins \1 (\2)/p;s/.*rate jet: //p;s/.*3 s or more/held/p;s/.*deaths: //p' | tr '\n' ';')"; }
F=$1 S=$2
(one change2 "$C" $D/trx1.txt $D/txr1.txt; one change2 "$C" $D/trx0.txt $D/txr0b.txt; one today "" $D/trx1.txt $D/txr0b.txt) &
(one today "" $D/trx0.txt $D/txr0b.txt; one today "" $D/trx1.txt $D/txr1.txt; one change2 "$C" $D/trx1.txt $D/txr0b.txt) &
wait
