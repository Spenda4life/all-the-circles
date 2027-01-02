#!/bin/bash
# par.sh SEEDS FROM BASE FOE < lines of settings: ideas.sh, four ideas at a time on one core each, best first. Env: DLL, J, SZ (1 or 2).
H=$(cd "$(dirname "$0")" && pwd); W=$(mktemp -d); export T=1
grep -v '^$' > $W/in; xargs -d '\n' -P 4 -I{} sh -c 'echo "$1" | "$2"/ideas.sh "$3" "$4" "$5" "$6" > $(mktemp "$7"/o.XXXX) 2>&1' _ {} "$H" "$1" "$2" "$3" "$4" "$W" < $W/in
cat $W/o.* | grep '%' | sort -rn; rm -r $W
