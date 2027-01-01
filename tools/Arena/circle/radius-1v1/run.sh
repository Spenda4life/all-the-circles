# run.sh SEEDS FROM FOE SET...  : each set's radius jets v FOE's rate jets, 1v1
cd /home/user/all-the-circles; export DOTNET_ROOT=/usr/lib/dotnet BOT_BEST_TURN=3; n=$1 f=$2 o=$3; shift 3
for s in "$@"; do r=$(dotnet /tmp/bin/Arena.dll vs P12@$s P12@tools/Arena/tuned/$o.txt --jets X --size 1 --seeds $n --from $f 2>&1)
echo "$(basename $s .txt) v $o $(echo "$r"|grep -oP 'radius v rate\s+\K.*') $(echo "$r"|grep -oP 'kills by.*\|') $(echo "$r"|grep -oP 'lost to.*SAM \S+ +mid-air \S+') $(echo "$r"|grep -oP 'median.*') behind $(echo "$r"|grep -oP 'from behind \S+') $(echo "$r"|grep -oP 'defensive \S+')"; done
