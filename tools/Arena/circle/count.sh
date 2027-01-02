#!/bin/bash
# count.sh SETTING FROM BASE FOE [SEEDS each of 4 blocks, 38]: one setting ("-" none) over four blocks of fresh fights at once, and the sum. Env: DLL, J, SZ.
H=$(cd "$(dirname "$0")" && pwd); W=$(mktemp -d); n=${5:-38}
for i in 0 1 2 3; do (echo "$1" | T=1 "$H"/ideas.sh $n $(($2+i*50)) "$3" "$4" > $W/$i 2>&1) & done; wait
cat $W/? | awk -v s="$1" '{split($0,a," of "); w+=$1*a[2]/100; split(a[2],b," "); t+=b[1]; match($0,/left out [0-9]+/); l+=substr($0,RSTART+9,RLENGTH-9)} END {p=w/t; printf "%.1f +-%.1f of %d, %d left out | %s\n",100*p,196*sqrt(p*(1-p)/t),t,l,s}'
rm -r $W
