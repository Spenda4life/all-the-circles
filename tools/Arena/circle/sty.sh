# sty.sh FOE SEEDS FROM SET...: wins, two-circle, one-circle
export DOTNET_ROOT=/usr/lib/dotnet BOT_GATES=1 ARENA_CLEAN=1; F=$1; S=$2; B=$3; shift 3
printf '%s\n' "$@" | xargs -P 4 -I{} sh -c 'dotnet ${DLL:-/tmp/binN1/Arena.dll} style P12@{} P12@'$F' --seeds '$S' --from '$B' --size ${SZ:-1} --threads 1 2>&1 | grep -E "rate jet wins|position gained|inside 3 km \(" | sed -E "s/.*(the rate jet wins [^,]*).*/\1/; s/position gained by the rate jet://; s/flown in //" | tr "\n" "|" | sed "s|^|$(basename {}) |"; echo'
