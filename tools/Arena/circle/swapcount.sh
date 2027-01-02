# gr.sh FOE SEEDS FROM FILES...: wins of each rate set v FOE, four at a time
F=$1 S=$2 B=$3; shift 3; printf '%s\n' "$@" | xargs -P 4 -I{} sh -c 'echo "$(echo - | T=1 tools/Arena/circle/ideas.sh '$S' '$B' {} '$F' | cut -c1-85) $(basename {})"' | sort -rn
