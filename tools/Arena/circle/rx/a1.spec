# Attack: the rate jet behind the radius jet. Starts behind it, and whole matches beside them.
gen P12
start tools/Arena/circle/start.txt
against P12@tools/Arena/tuned/R22.txt P12@tools/Arena/tuned/R22.txt P12@tools/Arena/circle/xs.txt P12@tools/Arena/tuned/G19.txt P12@tools/Arena/tuned/G17.txt P12@tools/Arena/tuned/G15.txt
jets R
perch 4 1
people 14
seeds 1
seed0 210000000
minutes 28
step 0.14
out tools/Arena/circle/rx/a1.txt
x RX.AheadAt 0.1 0.7
x RX.AheadRange 1000 6000
x RX.Ahead.GunFar 400 1400
x RX.Ahead.GunFade 100 1000
x RX.Ahead.GunClose 0 12
x RX.Ahead.GunWide 1 25
x RX.Ahead.WGun 2 25 log
x RX.Ahead.WThreat 1 40 log
x RX.Ahead.ThreatFar 0 1400
x RX.Ahead.WZone 0 14
x RX.Ahead.ZoneAt 120 600
x RX.Ahead.ZoneWide 100 600
x RX.Ahead.WLock 0.1 6 log
x RX.Ahead.WAngle 0.5 12 log
x RX.Ahead.SpeedWant 0.45 1.6
x RX.Ahead.WSpeed 0.3 22 log
x RX.Ahead.WEnergy 0.1 15 log
x RX.Ahead.CloseTime 0 8
x RX.Ahead.PlanAhead 2.5 10
x RX.Ahead.PlanWary 0 1
x RX.Ahead.PlanFade 2 9
x RX.Ahead.WCircle -1 2
x RX.Ahead.WStay -0.3 1
x RX.Ahead.DarkMost 0.1 1
x RX.Ahead.CashRange 0 1600
x RX.Ahead.CashAngle 5 60
x RX.Ahead.CashFloor 0 1.1
x RX.Ahead.PlanTrail 0 1
x RX.Ahead.WPast 0 2
x RX.Ahead.PlanBrake 0 1.3
