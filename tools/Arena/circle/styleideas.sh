#!/bin/bash
# styleideas.sh BASE FOE SEEDS FROM < lines "name k=v,k=v" ("-" = none): sty.sh (wins, two-circle and one-circle gains) for each idea on BASE
H=$(cd "$(dirname "$0")" && pwd); W=$(mktemp -d)
while read -r n s; do (cat $1; echo; [ "$s" != - ] && tr ',' '\n' <<< "$s") > $W/$n.txt; done
bash $H/sty.sh $2 $3 $4 $W/*.txt | sed -E 's/, neither.*two-circle turns[^:]*:/ |/; s/\|   one-circle turns.*//'; rm -r $W
