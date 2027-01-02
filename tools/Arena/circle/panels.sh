#!/bin/bash
# panels.sh SET SEEDS FROM < lines of settings ("-" none): panel.sh for many settings at once, every foe and setting on a core of its own; the mean, the worst and each, best mean first. Env: DLL, J, SZ.
H=$(cd "$(dirname "$0")" && pwd); W=$(mktemp -d); export T=1 H W S=$1 N=$2 F=$3; p=$H/night/panel-$([ "${J:-R}" = X ] && echo rate || echo radius).txt
i=0; while read -r s; do [ -z "$s" ] && continue; i=$((i+1)); echo "$s" > $W/s$i; for f in $(cat $p); do echo "$i $f"; done; done > $W/jobs
xargs -P 4 -L1 bash -c '"$H"/ideas.sh $N $F $S "$H"/night/$1 < $W/s$0 > $W/r.$0.$1 2>&1' < $W/jobs
for k in $(seq $i); do a=; for f in $(cat $p); do a="$a $(grep -oE "^[0-9.]+" $W/r.$k.$f | head -1)"; done; echo "$a | $(cat $W/s$k)"; done | awk -F' \\| ' '{n=split($1,v," ");m=0;w=101;for(j=1;j<=n;j++){m+=v[j];if(v[j]<w)w=v[j]};printf "mean %.1f worst %.1f |%s | %s\n",m/n,w,$1,$2}' | sort -k2 -rn
rm -r $W
