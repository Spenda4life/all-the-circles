# The answer to r2, which chases and shoots it from behind. By hand: fearing their gun less (WThreat 79 to 12-40) 38 -> 51 to 55 of 80, twice.
gen P12
start tools/Arena/circle/rx/b4start.txt
against P12@tools/Arena/circle/rx/foe-r2.txt P12@tools/Arena/circle/rx/foe-r2.txt P12@tools/Arena/circle/rx/foe-r2.txt P12@tools/Arena/circle/radius-best.txt P12@tools/Arena/circle/start.txt
jets R
people 14
seeds 3
seed0 250000000
minutes 27
step 0.1
out tools/Arena/circle/rx/b4.txt
x RX.WThreat 4 80 log
x RX.DefThreat 0.6 10 log
x RX.WEnergy 0.5 20 log
x RX.WAngle 1 20 log
x RX.WGun 2 25 log
x RX.WLock 0.3 8 log
x RX.WSpeed 0.3 15 log
x RX.SpeedWant 0.9 1.7
x RX.PlanAhead 2.5 7
x RX.WCircle -0.5 1.5
x RX.WZone 0 10
x RX.MergeAfter 0 40
x RX.MergeWant 0.8 2
x RX.GunFar 400 900
