# go.sh LINES N SEED OUT
export TRIAL_DIR=/home/user/all-the-circles/tools/BalanceHarness/bots BOT_BEST_TURN=2
while IFS='|' read -r n t; do [ -z "$n" ] && continue
TRIAL="$t" dotnet /tmp/lab/BalanceHarness.dll lab $2 seed=$3 name="$n" out=/mnt/project-files/balance-changes/$4.tsv; done < $1
echo DONE
