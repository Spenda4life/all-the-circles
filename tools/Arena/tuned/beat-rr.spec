gen P12
start tools/Arena/tuned/beat-rr.old.txt
against P12@tools/Arena/tuned/S11.txt
jets RR
people 16
seeds 14
seed0 20126300
minutes 25
step 0.2
out tools/Arena/tuned/beat-rr.new.txt
x RR.PlanRange 1000 9000 log
x RR.PlanAhead 2 8
x RR.PlanFirst 0.4 4
x RR.PlanFade 1 10 log
x RR.PlanWary 0 1
x RR.PlanKeep 0.001 0.2 log
x RR.PlanNear 300 8000 log
x RR.WAngle 0.1 10 log
x RR.WRange -0.6 0.6
x RR.WGun 0.3 20 log
x RR.WThreat 0.3 20 log
x RR.WLock 0 4
x RR.WLocked 0 4
x RR.WEnergy 0 6
x RR.WSpeed 0 4
x RR.SpeedWant 0.4 1.6
x RR.GunWide 2 20 log
x RR.BurnBelow 0.7 2.5
x RR.LagTime 0.1 2
x RR.YoYo 0.1 1.5
x RR.PlanShot 2 25 log
x RR.PlanLeaves 0 1
x RR.ThenKeep 0 1
x RR.DarkMost 0.05 0.7
x RR.OffAngle 0.3 3 log
x RR.OffThreat 0.1 3 log
x RR.OffEnergy 0.1 3 log
x RR.DefGun 0.3 3 log
x RR.DefThreat 0.3 5 log
x RR.DefEnergy 0.1 3 log
x RR.DefSpeed 0.1 3 log
x RR.FoeThinks 0 4
x RR.PlanEdge -1 0.6
x RR.PlanFast 0 1.2
x RR.PlanBrake 0 1.2