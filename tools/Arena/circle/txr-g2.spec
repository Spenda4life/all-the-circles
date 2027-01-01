# radius pair, slopes for many numbers at once (Grad.cs, slope.py). t0 = start.txt + txr-team.txt; cold = R22 + trx-tail.txt
gen P12
start /tmp/w/t0.txt
against P12@tools/Arena/tuned/R22.txt P12@/tmp/w/cold.txt
jets X
size 2
step 0.18
x TXR.PlanRange 3000 11000
x OwnSideVRate -2000 3000
x TXR.Radius.FireFar 1500 8000
x TXR.Radius.PointBlank 0 1500
x TXR.WThreat 0.3 12 log
x TXR.DefThreat 0.6 10 log
x TXR.ThreatFar 300 1400
x TXR.ThreatWide 0.5 10
x TXR.WGun 2 25 log
x TXR.OffGun 0.6 9 log
x TXR.GunFar 500 1700
x TXR.GunFade 200 1100
x TXR.GunClose 0 14
x TXR.GunWide 4 30
x TXR.WZone 0 20
x TXR.ZoneAt 100 600
x TXR.WAngle 0.6 10 log
x TXR.DefAngle 0.8 9 log
x TXR.SpeedWant 0.8 1.7
x TXR.WSpeed 3 40 log
x TXR.WEnergy 0.2 10 log
x TXR.PlanAhead 4 10
x TXR.PlanFade 3 10
x TXR.PlanFirst 1 4
x TXR.PlanWary 0 1
x TXR.FoeThinks 0.5 5
x TXR.DarkMost 0.1 1
x TXR.WCircle -0.8 0.8
x TXR.WStay -0.4 0.6
x TXR.BurnBelow 0.8 2
x TXR.PlanShot 6 40
x TXR.Level.GunCone 2 10
x TXR.ShotGain 2 9
x TXR.ShotAhead 0.1 0.5
x TXR.TurnGain 2 9
x TXR.MergeWant 0.6 1.8
x TXR.MergeOnto 20 100
x TXR.MergeLead 1 6
x TXR.TailPick 300 2400
x TXR.TailAt 0.2 0.7
x TXR.Radius.LooseLock 50 130
x TXR.Radius.FireLock 30 130
x TXR.Radius.Reserve 0 4
x TXR.Radius.DryAt 0 80
x TXR.Radius.FireAspect 50 180
x TXR.Radius.PreLock 10 200
x TXR.Radius.FlareMargin 1.5 5
x TXR.Radius.FlareOver 0.5 4
x TXR.Radius.BreakTime 1 8
x TXR.Radius.FightOn 0 1.5
x TXR.Ahead.SpeedWant 0.8 1.7
x TXR.Ahead.WThreat 0.3 12 log
x TXR.Ahead.WGun 2 25 log
x TXR.Ahead.PlanAhead 3 10
x TXR.Ahead.ZoneAt 100 600
x TXR.Ahead.WZone 0 20
x TXR.Ahead.WEnergy 0.2 10 log
x TXR.Ahead.WAngle 0.6 10 log
x TXR.Tail.SpeedWant 0.5 1.7
x TXR.Tail.WThreat 0.5 15 log
x TXR.Tail.PlanAhead 2.5 10
x TXR.Tail.DarkMost 0.1 1
x TXR.Tail.WSpeed 1 40 log
x TeamDry 0 5
x TeamChoose 2 24
x TeamRear 0.5 3
x TeamAngle 0.5 5
x TeamStick 0.5 1.6
x OwnHighVRate 500 5500
x OwnSpacingVRate 600 4000
x OwnSpeedRadius 220 400
