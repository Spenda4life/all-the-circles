# radius pair, round 3: who to go for, from txr-save.txt (radius-best, and the free jet goes for the one attacking its teammate)
gen P12
start tools/Arena/circle/txr-save.txt
against P12@tools/Arena/circle/rate-best.txt P12@tools/Arena/circle/rate-best.txt P12@tools/Arena/tuned/R22.txt
jets X
size 2
people 14
seeds 2
seed0 330000000
minutes 19
step 0.15
out /tmp/w/v3.txt
x TXR.TeamSave 0.000000001 1 log
x TXR.TeamSaveRange 1000 6000
x TXR.TeamChoose 1 25 log
x TXR.TeamChooseRear 0 1
x TXR.TeamRear 0.5 5 log
x TXR.TeamAngle 0 6
x TXR.TeamThreat 0.005 2 log
x TXR.TeamThreatRange 1000 5000
x TXR.TeamStick 0.3 1.3
x TXR.TeamSort 0.5 3 log
x TXR.TeamFocus 0.3 3 log
x TXR.TeamMissile 0.3 4 log
x TXR.TailPick 0 1500
x TXR.TailGive 0 40
