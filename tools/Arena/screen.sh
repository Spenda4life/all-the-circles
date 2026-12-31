# scr.sh FROM SEEDS : lines "name k=v k=v" from stdin, radius pair (w1+changes) v rate pair (w1)
while read -r n kv; do (cat ${B:-b1}.txt; for k in $kv; do echo $k; done) > s_$n.txt; echo "$n $(./v44/Arena vs P12@s_$n.txt P12@${B:-b1}.txt --size 2 --jets X --seeds $2 --from $1 | grep -oP '(2v2:\s+\K.*|kills from behind.*|SAM [\d:]+)' | tr '\n' ' ')"; done
