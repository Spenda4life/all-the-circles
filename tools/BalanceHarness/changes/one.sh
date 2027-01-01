cd /home/user/all-the-circles; export BOT_BEST_TURN=3
while IFS='|' read -r n t; do [ -z "$n" ] && continue
for f in circle/start tuned/G17; do echo "1v1 $n v ${f##*/} | $(TRIAL="$t" dotnet /tmp/bin2/Arena.dll style P12@tools/Arena/circle/rx/a1.txt P12@tools/Arena/$f.txt --size 1 --seeds 150 --from 710001 | head -2 | sed 's/.*wins//' | tr '\n' ' ')" | tee -a /mnt/project-files/balance-changes/trained.txt; done; done < $1; echo DONE
