# the radius pair on the three jet changes (rate g 11, radius fast turns cost speed, radius switch 1); run with TRIAL, ARENA_GAIN=0.6
gen P12
start tools/Arena/change2/txr0b.txt
against P12@/tmp/w/trx1.txt P12@tools/Arena/change2/trx0.txt P12@tools/Arena/tuned/R22.txt
jets X
size 2
people 14
seeds 2
seed0 320000000
minutes 48
step 0.13
out /tmp/w/txr1.txt
x TXR.SpeedWant 0.6 1.8
x TXR.WSpeed 0.3 22 log
x TXR.WEnergy 0.5 40 log
x TXR.WAngle 0.5 20 log
x TXR.WThreat 1 50 log
x TXR.WGun 2 30 log
x TXR.WCircle -2 2
x TXR.WStay -1 1
x TXR.PlanAhead 2.5 9
x TXR.MergeAfter 0 30
x TXR.MergeWant 0.6 2
x TXR.MergeOnto 20 100
x TXR.GateCool 0.9 2.1
x TXR.BurnBelow 0.8 2
x TXR.CashRange 300 2000
x TXR.CashAngle 5 45
x TXR.Fast.SpeedWant 0.7 1.7
x TXR.Fast.WSpeed 1 40 log
x TXR.Fast.WCircle -2 2
x TXR.Fast.WStay -1 1
