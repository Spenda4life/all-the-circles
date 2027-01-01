# v.sh SEEDS FROM FOE FILE
r=$(dotnet /tmp/bin/Arena.dll vs P12@$4 P12@$3 --jets R --seeds $1 --from $2 --threads 1)
echo "$(basename $4 .txt) v $(basename $3 .txt): $(echo "$r" | grep -oP "1v1:\s+\K[\d.]+ ±[\d.]+") | $(echo "$r" | grep -oP "gun \d+:\d+  missile \d+:\d+") | $(echo "$r" | grep -oP "ground \d+:\d+  SAM \d+:\d+  mid-air \d+:\d+") | $(echo "$r" | grep -oP "median.*")"
