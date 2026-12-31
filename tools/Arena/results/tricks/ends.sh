# ends.sh RULES NAME : how generation 19 against itself ends its fights
cd /home/user/g19/tools/Arena; G=P12@tuned/G19.txt; export ARENA_RULES=$1
for j in RR XX RX; do dotnet /tmp/k/bin/Arena.dll kills $G $G --jets $j --seeds 200 --from 20600000 --csv /tmp/k/e-$2-1v1-$j.csv >/dev/null 2>&1; done
dotnet /tmp/k/bin/Arena.dll kills $G $G --size 2 --seeds 120 --from 20700000 --csv /tmp/k/e-$2-2v2.csv >/dev/null 2>&1
dotnet /tmp/k/bin/Arena.dll kills $G $G --size 2 --jets RX --seeds 120 --from 20750000 --csv /tmp/k/e-$2-pairs.csv >/dev/null 2>&1
