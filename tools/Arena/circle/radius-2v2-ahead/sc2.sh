# sc.sh LIST SEEDS FROM FOEFILE BASE : clean count
cd /home/user/all-the-circles; export TRIAL=rate.RollRate=5.24 DOTNET_ROOT=/usr/lib/dotnet BOT_GATES=1 ARENA_CLEAN=1
while read -r s; do case "$s" in -) a=$5;; @*) a=/tmp/w/${s#@}.txt;; *) a="$5:$s";; esac
r=$(dotnet ${DLL:-/tmp/bin/Arena.dll} vs "P12@$a" "P12@$4" --jets X --size 2 --seeds $2 --from $3 2>&1)
g(){ echo "$r"|grep -oP "$1"|head -1; }
echo "$(g '2v2: +\K[\d.]+ ±[\d.]+' || echo "$r"|head -2) out $(g 'left out \K\d+ of \d+') gun $(g 'by gun \K\S+') msl $(g 'missile \K\S+') ground $(g 'lost to ground \K\S+') air $(g 'mid-air \K\S+') $(g 'median \d+') behind $(g 'from behind \K\S+') front $(g 'nose to nose \K\S+') od $(g 'defensive \K\S+') | $s"; done < $1
