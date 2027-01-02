# On the gates with the burner fix (radius-tight 168807f). From b2; foe-better-start is the radius jet thread's best hand-set one.
gen P12
start tools/Arena/circle/rx/b2.txt
against P12@tools/Arena/circle/start.txt P12@tools/Arena/circle/xs.txt P12@tools/Arena/circle/xs.txt P12@tools/Arena/circle/rx/foe-better-start.txt P12@tools/Arena/circle/rx/foe-better-start.txt P12@tools/Arena/tuned/G17.txt
jets R
people 14
seeds 3
seed0 240000000
minutes 65
step 0.06
out tools/Arena/circle/rx/b3.txt
x RX.GunFar 400 1400
x RX.GunFade 100 1000
x RX.WGun 2 25 log
x RX.WThreat 8 120 log
x RX.WLock 0.1 6 log
x RX.WLocked 0.3 10 log
x RX.WAngle 0.5 14 log
x RX.SpeedWant 0.6 1.8
x RX.WSpeed 0.3 22 log
x RX.WEnergy 0.5 25 log
x RX.PlanAhead 2.5 10
x RX.PlanFade 2 9
x RX.PlanWary 0 1
x RX.WCircle -1 2
x RX.WStay -0.3 1
x RX.CashRange 0 1600
x RX.MergeAfter 0 60
x RX.MergeFrom 1500 8000
x RX.MergeSoft 0.05 3 log
x RX.MergeWant 0.6 2.2
x RX.MergeSpeed 0 2
x RX.MergeEnergy 0 3
x RX.MergeAngle 0 70
x RX.DodgeMiss 16 40
x RX.DefSpeed 0.3 8 log
x RX.DefThreat 0.6 10 log
x RX.AheadAt 0.1 0.9
x RX.AheadRange 600 5000
x RX.Ahead.WEnergy 0.5 20 log
x RX.CashAngle 5 60
x RX.Ahead.CloseTime 0 8
