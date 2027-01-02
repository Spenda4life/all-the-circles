gen P12
start tools/Arena/circle/radius-best.txt
against P12@tools/Arena/circle/rate-best.txt P12@tools/Arena/circle/rate-best.txt P12@tools/Arena/tuned/R22.txt
size 2
jets X
people 14
seeds 3
seed0 401000000
minutes 30
step 0.12
out /tmp/w/p1.txt
x TXR.AheadAt 0.1 0.7
x TXR.AheadRange 800 5000
x TXR.Ahead.PlanAhead 3 10
x TXR.Ahead.SpeedWant 0.6 1.8
x TXR.Ahead.WSpeed 1 40 log
x TXR.Ahead.WAngle 0.5 15 log
x TXR.Ahead.WEnergy 0.1 12 log
x TXR.Ahead.WGun 2 30 log
x TXR.Ahead.WThreat 0.3 15 log
x TXR.Ahead.WZone 0 20
x TXR.Ahead.ZoneAt 150 800
x TXR.Ahead.CashRange 0 1500
x TXR.Ahead.CashAngle 5 45
x TXR.PlanAhead 2.5 10
x TXR.PlanWary 0 1
x TXR.PlanFade 2 10
x TXR.PlanFirst 0.8 4.5
x TXR.MergeFrom -2000 7000
x TXR.MergeSoft 0 1.5
x TXR.MergeLead 0.3 4
x TXR.MergeWant 0.5 1.7
x TXR.MergeOnto 15 90
