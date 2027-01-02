# count2.sh FROM SEEDS: the radius pair before and after training v two rate pairs, today's jets; fights a SAM site decided are left out
cd /home/user/gates; export BOT_GATES=1 ARENA_CLEAN=1; F=$1 S=$2
one() { r=$(dotnet /tmp/btr3/Arena.dll style P12@$1 P12@$2 --size 2 --seeds $S --from $F)
echo "rate $(basename $1) v radius $(basename $2) | $(echo "$r" | head -4 | tr '\n' ';')"; }
B=tools/Arena/circle/rate-best.txt R=tools/Arena/tuned/R22.txt O=tools/Arena/circle/radius-best.txt N=tools/Arena/change2/best-plus.txt
(one $B $O; one $B $N) & (one $R $O; one $R $N) & wait
