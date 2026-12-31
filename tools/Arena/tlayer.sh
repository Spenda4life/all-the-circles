# tl.sh OUT SRC PAIR... : V1 with SRC's T lines for these pairings, dodge and hand numbers left as V1's
o=$1; s=$2; shift 2; cp ${B:-V1}.txt $o; echo >> $o; K='\.(Dodge|BotDodge|BotAvoid|HandSpeed|EyesDelay|NoseToNose)'
for p in "$@"; do (grep -vE "^T$p\." $o; grep -E "^T$p\." ${B:-V1}.txt | grep -E "$K"; [ $s = none ] || grep -E "^T$p\." $s | grep -vE "$K") > $o.t; mv $o.t $o; done
