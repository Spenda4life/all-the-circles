# swapcount.sh FOE SEEDS FROM FILES...: each set v FOE, four at a time, best first (env DLL, J, SZ, TRIAL)
F=$1 S=$2 B=$3; shift 3; printf '%s\n' "$@" | xargs -P 4 -I{} sh -c 'echo "$(echo - | T=1 tools/Arena/circle/ideas.sh '$S' '$B' {} '$F' | cut -c1-85) $(basename {})"' | sort -rn
