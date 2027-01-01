gen P12
start tools/Arena/tuned/TRX-a1.txt
against P12@tools/Arena/circle/start-xr.txt P12@tools/Arena/circle/start-xr.txt P12@tools/Arena/tuned/G15.txt P12@tools/Arena/tuned/G17.txt
jets R
size 2
people 14
seeds 2
seed0 204000000
minutes 45
step 0.12
out /tmp/w/trx2.txt
x TRX.SpeedWant 0.6 1.7
x TRX.WSpeed 0.3 22 log
x TRX.WEnergy 0.5 30 log
x TRX.WAngle 0.5 20 log
x TRX.WGun 2 30 log
x TRX.WThreat 1 40 log
x TRX.DefThreat 0.6 12 log
x TRX.PlanAhead 2.5 9
x TRX.PlanFade 2 9
x TRX.WCircle -2 2
x TRX.WStay -0.5 1
x TRX.GunFar 400 1300
x TRX.GunWide 2 25
x TRX.DarkMost 0.1 0.9
x TRX.BurnBelow 0.8 3
x TRX.PlanRange 2500 8000
x TRX.LagTime 0.3 3
x TRX.Rate.InFlight 1 3
x TRX.Rate.LooseLock 15 80
x TRX.TeamSave 0.3 2 log
x TRX.TeamFocus 0.5 2 log
x TRX.TeamRear 0.5 3 log
x TRX.TeamThreatRate 0.02 2 log
x TRX.TeamChooseRate 0 20
x TRX.TeamSort 0.7 4 log
x TRX.TeamStick 0.6 1.5
x OwnHighRate 300 5000 log
x OwnSpeedRate 250 450
x OwnCommitRate 6000 20000
