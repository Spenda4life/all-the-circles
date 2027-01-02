cd /home/user/mech; N=tools/Arena/circle/night
while IFS='|' read -r n t; do tools/Arena/circle/mech/m.sh $n-2 "$t" "--size 2" 100 62000000 ${RS:-$N/rate-a2.txt} ${XS:-$N/radius-a1.txt} >/dev/null; python3 tools/Arena/circle/mech/line.py $n /tmp/m/$n-2.csv /tmp/m/$n-2.csv | head -1 | tee -a /tmp/m/grid.txt; done 2>/dev/null
