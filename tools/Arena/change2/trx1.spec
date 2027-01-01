# the rate pair on the three jet changes (rate g 11, radius fast turns cost speed, radius switch 1); run with TRIAL, ARENA_GAIN=0.6
gen P12
start tools/Arena/change2/trx0.txt
against P12@tools/Arena/change2/txr0.txt P12@tools/Arena/circle/start.txt P12@tools/Arena/tuned/R22.txt
jets R
size 2
people 14
seeds 2
seed0 310000000
minutes 48
step 0.13
out /tmp/w/trx1.txt
x TRX.SpeedWant 0.6 1.8
x TRX.WSpeed 0.3 22 log
x TRX.WEnergy 0.5 40 log
x TRX.WAngle 0.5 20 log
x TRX.WThreat 1 50 log
x TRX.WGun 2 30 log
x TRX.WCircle -2 2
x TRX.WStay -1 1
x TRX.PlanAhead 2.5 9
x TRX.MergeAfter 0 30
x TRX.MergeWant 0.6 2
x TRX.MergeOnto 20 100
x TRX.GateCool 0.9 2.1
x TRX.BurnBelow 0.8 2
x TRX.CashRange 300 2000
x TRX.CashAngle 5 45
