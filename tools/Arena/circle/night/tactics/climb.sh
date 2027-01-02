#!/bin/bash
# climb.sh NAME START FROM ROUNDS SEEDS "FOES" : rounds of round.sh, each from the best of the last
S=$2; F=$3
for r in $(seq 1 $4); do
  bash /tmp/w/round.sh $1$r $S $F $5 "$6" /tmp/w/togs > /tmp/w/$1$r.out 2>&1
  B=$(python3 - $S /tmp/w/$1$r.out $1$r <<'P'
import re,sys,collections
t=collections.defaultdict(list)
for l in open(sys.argv[2]):
    m=re.match(r'(\S+) v \S+: ([\d.]+) ±',l)
    if m: t[m[1]].append(float(m[2]))
m={k:sum(v)/len(v) for k,v in t.items()}; b=max(m,key=m.get)
import os
print(sys.argv[1] if b==os.path.basename(sys.argv[1]) else '/tmp/w/'+b)
print(b,m,file=sys.stderr)
P
)
  S=$B; F=$((F+1000000)); echo "round $r: $S"
done
