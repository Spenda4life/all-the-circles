#!/bin/bash
# panel.sh DLL SET JET(X|R) SIZE SEEDS FROM [SETTINGS]: a set against the other jet's last four (night/panel-rate.txt, panel-radius.txt: a file name a line),
# with the mean and the worst. Judge a new set by these, not by the newest foe alone: one exact pass can be learned by heart.
export DOTNET_ROOT=${DOTNET_ROOT:-/usr/lib/dotnet} BOT_GATES=1 ARENA_CLEAN=1
D=$1 S=$2 J=$3 Z=$4 N=$5 F=$6; X=${7:+:$7}; n=tools/Arena/circle/night
sum=0; worst=100; out=
for f in $(cat $n/panel-$([ $J = X ] && echo rate || echo radius).txt); do
  w=$(dotnet $D vs "P12@$S$X" P12@$n/$f --jets $J --size $Z --seeds $N --from $F 2>&1 | grep -oP 'v\d:\s+\K[\d.]+' | head -1)
  out="$out ${f%.txt} $w"; sum=$(echo "$sum+$w" | bc -l); worst=$(echo "if ($w<$worst) $w else $worst" | bc -l); k=$((k+1))
done
printf '%s %dv%d: mean %.1f worst %.1f |%s\n' "$(basename $S .txt)${7:+ $7}" $Z $Z $(echo "$sum/$k" | bc -l) $worst "$out"
