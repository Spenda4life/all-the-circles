#!/bin/bash
# beat-step.sh NAME PAIRING START.txt AXES MINUTES STEP SEED0 FOES...: one long evolution with small steps, writes tuned/NAME.txt
cd "$(dirname "$0")/../.."
export ARENA_SAM=0.5 ARENA_CRASH=0.5 ARENA_MIDAIR=0.5
n=$1 p=$2 s=$3 a=$4 m=$5 st=$6 sd=$7; shift 7
{ echo gen P12; echo start $s; echo against "$@"; echo jets $p; echo people 16; echo seeds $((14/$#)); echo seed0 $sd; echo minutes $m; echo step $st; echo out tools/Arena/tuned/$n.txt
  grep -v '^#' $a | sed "s/^/x $p./;s/@/$([ ${p:0:1} = R ] && echo Rate || echo Radius)/"; } > /tmp/r/$n.spec
dotnet ${ARENA_DLL:-tools/Arena/bin/Release/net8.0/Arena.dll} tune /tmp/r/$n.spec > /tmp/r/$n.log 2>&1
