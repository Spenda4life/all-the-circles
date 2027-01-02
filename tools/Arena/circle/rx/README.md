# Rate jet 1v1 on the gates: b4.txt is the set to use (2027-01-02, second round)

The answer to the radius jet's r2 (foe-r2.txt, copied from branch radius-1v1). BOT_GATES=1 ARENA_CLEAN=1: draws and SAM kills left out.
Seeds 540000000 on, nobody trained on them, both sets on the same ones.

| Foe | b3 | b4 |
|---|---|---|
| r2, 300 fights | 42.0 of 255 counted (45 left out) | **55.7 +-5.7 of 287 (13 left out)** |
| r1, 100 fights | 63 of 92 | 63 of 97 |
| untrained (start.txt), 100 | 82 of 97 | 90 of 96 |
| G17, 100 | 86 of 96 | 84 of 98 |
| G15, 100 | 82 of 84 | **64 of 72 (28 left out): a likely loss** |

Rows of 100 fights are +-7 to 11, worked out from the printed kills (ground crashes not split by side, so a point either way).
r2 chases it and shoots it from behind (36 of 42 kills); with b4 it is chased 13% of the time within 3 km, not 20%.
How: 14 numbers, 27 minutes (b4.spec, b4.log). Against b3: less fear of the gun (WThreat 79 to 19), more weight on angles and on gun shots
(WAngle 8.5 to 13.7, WGun 8 to 13), more energy (WEnergy 5 to 7.6) and a turn the same way round as theirs (WCircle 0.23 to 0.56: two circles).
No single idea did it: about 25 by hand, 80 fights each. WThreat 12 to 40 looked 12 to 17 better on those fights and was 41 of 174 fresh: luck.
Worse or nothing: every RX.Tail number tried, ThreatFar 1000, WCircle -1 (much worse), WSpeed 4, WEnergy 10, PlanAhead 6, SpeedWant 1.6 (stalls).

# The round before: b3.txt

Flown with BOT_GATES=1 after the burner fix (radius-tight 168807f). Same seeds for both rows (520000000 on, 300 fights a cell), nobody
trained on them. Clean: draws and fights with a SAM kill left out (ARENA_CLEAN), worked out from the same fights' printed kills.

| Foe | Set | Wins, clean | Fights counted | Left out | Wins, all fights |
|---|---|---|---|---|---|
| circle/start.txt (= R22's radius jet) | start | 78.6 | 243 | 57 | 75.2 |
| | **b3** | **84.5** | 291 | 9 | 83.5 |
| circle/radius-best.txt (r1) | start | 58.7 | 208 | 92 | 52.3 |
| | **b3** | **56.5** | 290 | 10 | 56.8 |

About +-5 to 7 a cell. So b3 is probably better against the untrained radius jet, LEVEL in clean wins against r1, and it stalls far less
(10 fights left out, not 92) in about half the time (median about 200 s, not 350). b3 never trained against r1.
Two circles, position gained by the rate jet (`merge`, 100 fights, only a hint): v start 30 -> 42%, v r1 63 -> 70%.
Teams: TRX takes the RX numbers it doesn't set itself (RX.Ahead too). b3 is not counted in 2v2.

Tried by hand on the gates, 80 fights each, all fights: GateCool 1.05 loses (v xs 32.5 against start's 74; on b2 42 against 75), 1.3 too (48);
ColdMerge 12000 no clear difference. b2 (old pull) 77.3 v start's 79.3 of 300: no gain.

Files: b3.spec, b3.log. foe-better-start.txt is a copy from branch radius-1v1. NOTES.md is the story from before the gates.
State: holding as the radius jet's opponent. Small batches of one idea at a time (Michael, 2027-01-02) only once a radius set beats b3.
