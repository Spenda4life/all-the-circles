# j.sh LINES FROM SEEDS SET : trained rate pair v six radius pairs for each game change
cd /home/user/all-the-circles; export DLL=/tmp/bin2/Arena.dll
while IFS='|' read -r n t; do [ -z "$n" ] && continue
r=$(TRIAL="$t" python3 tools/Arena/circle/judge.py $2 $3 $4); echo "$r" > "/tmp/w/last-${n// /_}-$2.txt"
echo "$n | $(echo "$r" | tail -1)" | tee -a /mnt/project-files/balance-changes/trained.txt; done < $1; echo DONE
