#!/usr/bin/env bash
# everyone2.sh DLL SEEDS FROM SET.txt...: 2v2 against every generation, wins of 100
D=$1; S=$2; F=$3; shift 3; T=$(cd "$(dirname "$0")" && pwd)/tuned; i=0
for g in Gen1 P3 S3 S4 S5 S6 S7 S8 S9 S10 G11 G12 G13n G14 G15 G16 G17 G18 G19 G20 G21 R22; do i=$((i+1)); foe=$g; [ $g = Gen1 ] || foe=P12@$T/$g.txt; l="$g"
for s in "$@"; do l="$l $(dotnet $D vs P12@$s $foe --size 2 --seeds $S --from $((F+1000*i)) | grep -oP '2v2:\s+\K[\d.]+')"; done; echo "$l"; done
