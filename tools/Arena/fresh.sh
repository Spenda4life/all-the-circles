#!/bin/bash
# fresh.sh OUTDIR MINUTES SEED0 STEP AXES "FOE FOE" START.txt ...: one evolution of rate v rate from each start, one core each, all at once.
# Unlike league.py nothing is kept or dropped on the way: the ends are judged together afterwards, on fresh fights.
out=$1; min=$2; seed=$3; step=$4; axes=$5; foes=$6; shift 6; mkdir -p $out
export ARENA_SAM=0.5 ARENA_CRASH=0.5 ARENA_MIDAIR=0.5 ARENA_POS=0.3
for s in "$@"; do
  n=$(basename $s .txt); seed=$((seed + 100000))
  { echo "gen P12"; echo "start $s"; echo "against $foes"; echo "jets RR"; echo "people 16"; echo "seeds ${SEEDS:-4}"; echo "seed0 $seed"; echo "minutes $min"; echo "step $step"; echo "out $out/$n.txt"
    grep -hv '^#' ${axes//,/ } | grep . | sort -u -k1,1 | sed 's/^/x RR./; s/@/Rate/'; } > $out/$n.spec
  dotnet ${ARENA:-/tmp/arena14/Arena.dll} tune $out/$n.spec --threads 1 > $out/$n.log 2>&1 &
done
wait
