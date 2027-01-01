# radius pair, round 2: one set of numbers for the whole fight (XR., inherited by TXR.), from txr-h1.txt; cold = R22 + trx-tail.txt
gen P12
start tools/Arena/circle/txr-h1.txt
against P12@tools/Arena/tuned/R22.txt P12@tools/Arena/tuned/R22.txt P12@/tmp/w/cold.txt
jets X
size 2
step 0.18
x XR.PlanRange 3000 11000
x OwnSideVRate -2000 3000
x XR.Radius.FireFar 1500 8000
x XR.Radius.PointBlank 0 1500
x XR.WThreat 0.3 12 log
x XR.DefThreat 0.6 10 log
x XR.ThreatFar 300 1400
x XR.ThreatWide 0.5 10
x XR.WGun 2 25 log
x XR.OffGun 0.6 9 log
x XR.GunFar 500 1700
x XR.GunFade 200 1100
x XR.GunClose 0 14
x XR.GunWide 4 30
x XR.WZone 0 20
x XR.ZoneAt 100 600
x XR.WAngle 0.6 10 log
x XR.DefAngle 0.8 9 log
x XR.SpeedWant 0.8 1.7
x XR.WSpeed 3 40 log
x XR.WEnergy 0.2 10 log
x XR.PlanAhead 4 10
x XR.PlanFade 3 10
x XR.PlanFirst 1 4
x XR.PlanWary 0 1
x XR.FoeThinks 0.5 5
x XR.DarkMost 0.1 1
x XR.WCircle -0.8 0.8
x XR.WStay -0.4 0.6
x XR.BurnBelow 0.8 2
x XR.PlanShot 6 40
x XR.Level.GunCone 2 10
x XR.ShotGain 2 9
x XR.ShotAhead 0.1 0.5
x XR.TurnGain 2 9
x XR.MergeWant 0.6 1.8
x XR.MergeOnto 20 100
x XR.MergeLead 1 6
x XR.TailPick 300 2400
x XR.TailAt 0.2 0.7
x XR.Radius.LooseLock 50 130
x XR.Radius.FireLock 30 130
x XR.Radius.Reserve 0 4
x XR.Radius.DryAt 0 80
x XR.Radius.FireAspect 50 180
x XR.Radius.PreLock 10 200
x XR.Radius.FlareMargin 1.5 5
x XR.Radius.FlareOver 0.5 4
x XR.Radius.BreakTime 1 8
x XR.Radius.FightOn 0 1.5
x XR.Ahead.SpeedWant 0.8 1.7
x XR.Ahead.WThreat 0.3 12 log
x XR.Ahead.WGun 2 25 log
x XR.Ahead.PlanAhead 3 10
x XR.Ahead.ZoneAt 100 600
x XR.Ahead.WZone 0 20
x XR.Ahead.WEnergy 0.2 10 log
x XR.Ahead.WAngle 0.6 10 log
x XR.Tail.SpeedWant 0.5 1.7
x XR.Tail.WThreat 0.5 15 log
x XR.Tail.PlanAhead 2.5 10
x XR.Tail.DarkMost 0.1 1
x XR.Tail.WSpeed 1 40 log
x TeamDry 0 5
x TeamChoose 2 24
x TeamRear 0.5 3
x TeamAngle 0.5 5
x TeamStick 0.5 1.6
x OwnHighVRate 500 5500
x OwnSpacingVRate 600 4000
x OwnSpeedRadius 220 400
x XR.Fast.WEnergy 0.2 12 log
x XR.Fast.SpeedWant 0.7 1.7
x XR.Fast.WZone 0 20
x XR.Fast.OutSlow 0 1
x XR.Fast.WThreat 0.3 12 log
