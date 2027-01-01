# scanf.sh LIST SEEDS FROM FOE BASE
cd /home/user/all-the-circles; export DOTNET_ROOT=/usr/lib/dotnet BOT_BEST_TURN=3
while read -r s; do case "$s" in -) a=$5;; @*) a=/tmp/w/${s#@}.txt;; *) a="$5:$s";; esac
r=$(dotnet /tmp/bin/Arena.dll vs "P12@$a" P12@tools/Arena/tuned/$4.txt --jets X --size 1 --seeds $2 --from $3 2>&1)
echo "$(echo "$r"|grep -oP 'radius v rate\s+\K.*'||echo "$r"|head -2) | $(echo "$r"|grep -oP 'kills by.*\d(?= \|)') $(echo "$r"|grep -oP 'SAM \d\S+') $(echo "$r"|grep -oP 'median.*') behind $(echo "$r"|grep -oP 'from behind \K\S+') od $(echo "$r"|grep -oP 'defensive \K\S+') | $s"; done < $1
