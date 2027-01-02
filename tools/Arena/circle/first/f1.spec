# 2v2 radius pair, the first kill only (ARENA_FIRST=1). Flown on several machines with a seed0 of each one's own; the answer is the mean of their answers.
# BOT_GATES=1 ARENA_CLEAN=1 ARENA_FIRST=1 ARENA_MIDAIR=0.5 ARENA_CRASH=0.5
gen P12
start tools/Arena/circle/radius-best.txt
against P12@tools/Arena/circle/rate-best.txt P12@tools/Arena/circle/rate-best.txt P12@tools/Arena/circle/rate-fixed.txt
size 2
jets X
people 16
seeds 4
seed0 SEED0
minutes 32
step 0.15
out OUT
x TXR.SpeedWant 0.7 2.2
x TXR.WSpeed 0.5 30 log
x TXR.WAngle 1 16 log
x TXR.WGun 2 30 log
x TXR.WThreat 0.1 8 log
x TXR.WEnergy 0.1 5 log
x TXR.WZone 0 15
x TXR.PlanRange 1500 9000
x TXR.PlanShot 3 30
x TXR.BurnBelow 0.8 2.5
x TXR.CashRange 300 2000
x TXR.CashAngle 3 30
x TXR.TailPick 0 3000
x TXR.TailAt 0.05 0.8
x TXR.Tail.WThreat 0.1 10 log
x TXR.Tail.SpeedWant 0.4 2
x TXR.Fast.SpeedWant 0.7 2.2
x TXR.Fast.WThreat 1 30 log
x TXR.Fast.WZone 0 20
x TXR.TeamSave 0.05 1.2 log
x TXR.TeamChoose 0 30
x TXR.Radius.LooseLock 30 160
x TXR.Radius.AlertLock 20 200
x TXR.Radius.FlareMargin 1 6
