# the radius pair on today's jets, its one-circle gains in the score: ARENA_GAIN=0.6 ARENA_GAIN_KIND=-1 ARENA_CLEAN=1
gen P12
start tools/Arena/change2/today0.txt
against P12@tools/Arena/circle/rate-best-2v2.txt P12@tools/Arena/tuned/R22.txt
jets X
size 2
people 14
seeds 3
seed0 330000000
minutes 44
step 0.13
out /tmp/w/today1.txt
x TXR.WAngle 0.5 20 log
x TXR.WThreat 0.3 30 log
x TXR.WGun 2 30 log
x TXR.WCircle -2 2
x TXR.WStay -1 1
x TXR.Fast.WAngle 0.5 20 log
x TXR.Fast.WThreat 0.5 30 log
x TXR.Fast.WGun 0.5 30 log
x TXR.Fast.WCircle -2 2
x TXR.Fast.WStay -1 1
x TXR.GateCool 0.9 2.1
x TXR.MergeAfter 0 30
x TXR.MergeWant 0.6 2
x TXR.MergeOnto 20 100
x TXR.CashRange 300 2000
x TXR.CashAngle 5 45
