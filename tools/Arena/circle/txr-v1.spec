# radius pair: speed, and what it does with one coming in behind; from txr-bfm2.txt (txr-bfm with r2's 1v1 numbers)
gen P12
start tools/Arena/circle/txr-bfm2.txt
against P12@tools/Arena/tuned/R22.txt P12@tools/Arena/circle/rate-best-2v2.txt
jets X
size 2
people 14
seeds 3
seed0 310000000
minutes 20
step 0.15
out /tmp/w/v1.txt
x TXR.SpeedWant 0.7 2
x TXR.WSpeed 1 40 log
x TXR.WEnergy 0.1 8 log
x TXR.BurnBelow 1 2.5
x TXR.Fast.SpeedWant 1 1.8
x TXR.Fast.WSpeed 5 60 log
x TXR.Fast.WEnergy 0.3 8 log
x TXR.Fast.WThreat 1 25 log
x TXR.TailPick 0 2500
x TXR.TailGive 0 40
x TXR.TailAt 0.1 0.6
x TXR.TailRange 1500 4500
x TXR.Tail.SpeedWant 0.3 1.6
x TXR.Tail.WEnergy 0.05 5 log
x TXR.Tail.WSpeed 1 40 log
x TXR.Tail.WThreat 0.2 20 log
x TXR.Tail.PlanBrake 0.3 1.2
x TXR.Tail.PlanAhead 2.5 10
