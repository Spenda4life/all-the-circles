# g.sh LINES FROM SEEDS SIZE SETS...: every game change, each set in every seat
export BOT_GATES=1; L=$1 F=$2 S=$3 Z=$4; shift 4; O=/mnt/project-files/balance-changes/gates.txt
while IFS='|' read -r n t; do [ -z "$n" ] && continue; for s in "$@"; do
r=$(TRIAL="$t" dotnet /tmp/bingbase/Arena.dll style P12@/tmp/w/$s.txt --size $Z --seeds $S --from $F)
echo "$n | set $s ${Z}v${Z} from $F | $(echo "$r" | sed -n 's/.*wins \(.*\) of 100 (\(.*\) fights)/wins \1 (\2)/p;s/.*rate jet: //p;s/.*3 s or more/held/p;s/.*deaths: //p' | tr '\n' ';')" | tee -a $O; done; done < $L; echo DONE
