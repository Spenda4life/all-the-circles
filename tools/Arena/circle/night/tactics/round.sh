#!/bin/bash
# round.sh NAME START FROM SEEDS "FOES" [toggle lines file]: grad on the thinking and missile numbers, then start and two steps counted on fresh seeds
cd /home/user/all-the-circles; export DOTNET_ROOT=/usr/lib/dotnet BOT_GATES=1 ARENA_CLEAN=1 SIZE=1; D=${DLL:-/tmp/c1/Arena.dll}
N=$1 S=$2 F=$3 K=$4 O="$5" T=$6; export SPEC=/tmp/w/$N.spec
python3 tools/Arena/circle/all.py $S XR 1 X ${STEP:-0.13} $O > /tmp/w/$N.all
grep -v '^x' /tmp/w/$N.all > $SPEC
grep '^x' /tmp/w/$N.all | grep -E '^x XR\.(Fast\.)?(W[A-Z]\w*|ZoneAt|ZoneWide|Off\w+|Def\w+|SpeedWant|GunWide|ThreatWide|GunClose|PlanAhead|PlanFade|PlanFirst|PlanWary|PlanNear|PlanShot|PlanBrake|PlanDeep|PlanEdge|Out\w+|Cut\w+|Close\w+|Cash\w+|BurnBelow|LagTime|YoYo|TurnGain|TrailBack|Merge\w+|TurnShare) |^x XR.Radius.(LooseLock|FireLock|FlareMargin|FlareFar|PreLock|PreRange|PreKeep|Cold\w+|Break\w+|DefendTime|FightOn|SureShare|PointBlank|PointLock|PointNose|AlertLock|LateTime|LateNose) ' >> $SPEC
[ -n "$T" ] && cat $T >> $SPEC
echo "$(grep -c ^x $SPEC) numbers"; dotnet $D grad $SPEC --seeds $K --from $F --csv /tmp/w/$N.csv
C="$S"; for L in ${LENGTHS:-0.15 0.35}; do python3 tools/Arena/circle/slope.py $S /tmp/w/$N-$L.txt $L /tmp/w/$N.csv > /tmp/w/$N-$L.log; C="$C /tmp/w/$N-$L.txt"; done
head -3 /tmp/w/$N-$L.log; tail -1 /tmp/w/$N-$L.log; sed -n 4,20p /tmp/w/$N-$L.log
for f in $O; do for c in $C; do echo "$(basename $c) v $(basename $f): $(dotnet $D vs P12@$c P12@$f --jets X --size 1 --seeds ${CONFIRM:-150} --from $((F+500000)) 2>&1 | grep -oP 'v\d:\s+\K[\d.]+ ±[\d.]+|left out \d+ of \d+|kills by gun.*' | tr '\n' ' ')"; done; done
