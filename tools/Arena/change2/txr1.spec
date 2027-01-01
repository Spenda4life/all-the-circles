# the radius pair on the three jet changes (rate g 11, radius fast turns cost speed, radius switch 1); run with TRIAL, ARENA_GAIN=0.6
gen P12
start tools/Arena/change2/txr0.txt
against P12@/tmp/w/trx1.txt P12@tools/Arena/change2/trx0.txt P12@tools/Arena/tuned/R22.txt
jets X
size 2
people 14
seeds 2
seed0 320000000
minutes 48
step 0.13
out /tmp/w/txr1.txt
x XR.SpeedWant 0.6 1.8
x XR.WSpeed 0.3 22 log
x XR.WEnergy 0.5 40 log
x XR.WAngle 0.5 20 log
x XR.WThreat 1 50 log
x XR.WGun 2 30 log
x XR.WCircle -2 2
x XR.WStay -1 1
x XR.PlanAhead 2.5 9
x XR.MergeAfter 0 30
x XR.MergeWant 0.6 2
x XR.MergeOnto 20 100
x XR.GateCool 0.9 2.1
x XR.BurnBelow 0.8 2
x XR.CashRange 300 2000
x XR.CashAngle 5 45
x XR.Fast.SpeedWant 0.7 1.7
x XR.Fast.WSpeed 1 40 log
x XR.Fast.WCircle -2 2
x XR.Fast.WStay -1 1
