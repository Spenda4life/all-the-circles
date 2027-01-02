# sw.sh SIZE SEEDS FROM RATE RADIUS TAG < name|trial
cd /home/user/mech; N=tools/Arena/circle/night
while IFS='|' read -r n t; do k=$6-$n-$1; ARENA_CLEAN=1 tools/Arena/circle/mech/m.sh $k "$t" "--size $1" $2 $3 $N/$4.txt $N/$5.txt >/dev/null 2>&1
python3 tools/Arena/circle/mech/line.py $6-$n /tmp/m/$k.csv /tmp/m/$k.csv | { [ $1 = 2 ] && head -1 || tail -1 | sed "s/^ */$6-$n /"; } | tee -a /tmp/m/grid.txt; done
