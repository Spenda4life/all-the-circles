# radius pair, round 2: aim, closing and cutting across, from txr-v1.txt
gen P12
start tools/Arena/circle/txr-v1.txt
against P12@tools/Arena/tuned/R22.txt P12@tools/Arena/circle/rate-best-2v2.txt
jets X
size 2
people 14
seeds 3
seed0 320000000
minutes 20
step 0.15
out /tmp/w/v2.txt
x TXR.GunFar 500 1800
x TXR.GunFade 100 1400
x TXR.GunClose 0 12
x TXR.GunWide 3 30
x TXR.WGun 1 25 log
x TXR.OffGun 0.5 8 log
x TXR.OffSpeed 0.2 4 log
x TXR.OffEnergy 0.1 4 log
x TXR.PlanWary 0 1
x TXR.PlanFade 2 10
x TXR.CloseTime 0 6
x TXR.Fast.GunFar 500 1800
x TXR.Fast.GunFade 100 1400
x TXR.Fast.WGun 0.7 20 log
x TXR.Fast.OffGun 0.5 8 log
x TXR.Fast.WZone 0 20
x TXR.Fast.PlanFirst 0.8 4
x TXR.Fast.CloseTime 0 6
x TXR.Fast.CutFrom 0 2000
x TXR.Fast.CutAfter 1 12
