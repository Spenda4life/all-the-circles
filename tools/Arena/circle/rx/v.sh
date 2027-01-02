# v.sh SEEDS FROM FOE FILE [settings,with,commas]: one line; export ARENA_CLEAN=1 BOT_GATES=1 first
a=P12@$4; [ -n "$5" ] && a="P12@$4:$5"
r=$(dotnet /tmp/bin/Arena.dll vs "$a" P12@$3 --jets R --seeds $1 --from $2 --threads 1)
echo "$(echo "$r" | grep -oP "1v1:\s+\K[\d.]+ ±[\d.]+ ?% of \d+") | $(echo "$r" | grep -oP "left out \d+") | $(echo "$r" | grep -oP "gun \d+:\d+  missile \d+:\d+") | $(echo "$r" | grep -oP "SAM \d+:\d+") | $(echo "$r" | grep -oP "median.*") | $(echo "$r" | grep -oP "defensive \K\S+" | head -1) | $(basename $4 .txt) v $(basename $3 .txt) $5"
