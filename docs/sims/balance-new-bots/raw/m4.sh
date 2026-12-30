cd /home/user/all-the-circles; T=tools/Arena/tuned; A="dotnet ../b4/ar/Arena.dll"; B="dotnet ../b4/bh/BalanceHarness.dll simrun tools/BalanceHarness/sims/balance-benchmark.json"
G=P12@$T/G15.txt
TRIAL_HOLD=1 TRIAL_CSV=../r/h15.csv $B --fights 3000 --out ../r/h15.md >/dev/null 2>&1
TRIAL_LEVEL=1 TRIAL_CSV=../r/med15.csv $B --fights 1000 --out ../r/med15.md >/dev/null 2>&1
{ for t in "" both=rate both=radius swap; do echo "== $t"; TRIAL=$t $A balance $G --seeds 500 --from 5810000; done
for m in RR RX XR XX; do $A balance P12@../r/minds/F$m.txt --seeds 500 --from 5820000; done; } > ../r/sep15.txt 2>&1
{ for g in Gen1 P12@../r/minds/FRR.txt P12@../r/minds/FXX.txt $G; do for s in 2 4; do $A balance $g --size $s --seeds $((600/s)) --from 5840000; done; done;
for t in both=rate both=radius; do echo "== 4v4 $t"; TRIAL=$t $A balance $G --size 4 --seeds 150 --from 5840000; done; } > ../r/teams15.txt 2>&1
