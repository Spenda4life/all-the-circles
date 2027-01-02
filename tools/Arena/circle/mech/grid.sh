#!/bin/bash
# grid.sh FILE SEEDS FROM [RATE SET] [RADIUS SET]: each line NAME|TRIAL of FILE in 2v2 and 1v1; one line of results each, into $M/grid.txt
H=$(dirname $0); M=${M:-/tmp/m}
while IFS='|' read -r n t; do [ -z "$n" ] && continue
 for s in 2 1; do $H/m.sh "$n-$s" "$t" "--size $s" $(( s==2 ? $2 : $2*3/4 )) $(( $3+s*1000000 )) $4 $5 >/dev/null; done
 python3 $H/line.py "$n" $M/$n-2.csv $M/$n-1.csv | tee -a $M/grid.txt
done < $1
