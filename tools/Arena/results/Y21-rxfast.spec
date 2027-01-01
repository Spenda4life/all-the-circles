gen P12
start /tmp/ev/rxbase.txt
against P12@tools/Arena/tuned/Y21-far2.txt P12@tools/Arena/tuned/Y21-far2.txt:DarkPays=1 P12@tools/Arena/tuned/G20.txt P12@tools/Arena/tuned/G19.txt P12@tools/Arena/tuned/G17.txt P12@tools/Arena/tuned/G16.txt P12@tools/Arena/tuned/G13n.txt P12@tools/Arena/tuned/G12.txt P12@tools/Arena/tuned/S9.txt P12@tools/Arena/tuned/S6.txt P12@tools/Arena/tuned/S5.txt
jets R
people 12
seeds 2
seed0 80000000
minutes 24
step 0.1
out /tmp/ev/rx1.txt
x RX.WEnergy 1 14 log
x RX.SpeedWant 0.8 1.6
x RX.WSpeed 0.5 15 log
x RX.DarkMost 0 0.6
x RX.PlanWary 0 1
x RX.PlanAhead 3 7
x RX.PlanFade 3 10
x RX.WThreat 3 20 log
x RX.DefThreat 0.8 6 log
x RX.DefEnergy 0.4 6 log
x RX.OffEnergy 0.05 3 log
x RX.DefSpeed 0.4 6 log
x RX.WAngle 1 12 log
x RX.WGun 3 20 log
x RX.GunFar 500 1200
x RX.GunFade 100 800
x RX.GunClose 0 6
x RX.GunWide 3 18
x RX.WLock 0.2 5 log
x RX.WLocked 0.5 10 log
x RX.CloseTime 0 5
x RX.BurnBelow 0.9 1.8
x RX.PlanFirst 1 5
x RX.MergeSoft 0 1
