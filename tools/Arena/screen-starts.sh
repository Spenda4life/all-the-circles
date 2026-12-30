# screen.sh SEEDS FROM FOE files... : prints share, 4 at a time
n=$1; at=$2; foe=$3; shift 3
printf '%s\n' "$@" | xargs -P4 -I{} sh -c 'r=$(dotnet ${ARENA:-/tmp/arena/Arena.dll} vs P12@{} '$foe' --jets RR --seeds '$n' --from '$at' --threads 1 | tr -s " " | tr "\n" ";"); echo "$(basename {} .txt) $(echo "$r" | sed "s/.*1v1: \([0-9.]*\) \(±[0-9.]*\).*/\1 \2/") | $(echo "$r" | grep -o "lost to ground.*mid-air [0-9:]*") $(echo "$r" | grep -o "RR [0-9]*:[0-9]*")"' | sort -k2 -nr
