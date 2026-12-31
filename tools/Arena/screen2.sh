# scr2.sh FROM SEEDS : lines "name k=v ..." from stdin, base $B with the changes v base $B, all 2v2 line-ups
while read -r n kv; do (cat $B.txt; for k in $kv; do echo $k; done) > s_$n.txt; echo "$n $(${V:-./v46/Arena} vs P12@s_$n.txt P12@$B.txt --size 2 --seeds $2 --from $1 2>/dev/null | grep -oP '(2v2:\s+\K.*|kills from behind.*|SAM [\d:]+|offensive:.*)' | tr '\n' ' ')"; done
