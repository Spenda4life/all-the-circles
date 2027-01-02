#!/bin/bash
# ideas3.sh IDEAS SEEDS FROM OUT JET BASE FOE...: ideas.py against several foes one after the other, then the pooled table
I=$1 N=$2 F=$3 O=$4 J=$5 B=$6; shift 6
for f in "$@"; do python3 tools/Arena/circle/ideas.py $I $N $F $O $J $f $B > /dev/null; done
python3 tools/Arena/circle/ideas.py --sum $O | cut -c1-110
for f in "$@"; do b=$(basename $f .txt); printf '%s:' $b; awk -F'\t' -v f=$b -v s=$F '$2==f && $3==s {printf " %s %s", $1, $4}' $O; echo; done
