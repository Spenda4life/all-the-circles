# Radius pair, 2v2: attack numbers, look ahead and merge (2027-01-02)

p1.txt = circle/radius-best.txt with 22 TXR numbers trained 31 minutes (`p1.spec`), rate jet at 300 deg/s roll (`TRIAL=rate.RollRate=5.24`, main 028733b).
V circle/rate-best.txt, draws and SAM kills left out:

| Seeds | radius-best | p1 |
|---|---|---|
| 1050000000, 300 fights | 25.0 +-5.6, 68 left out | 29.0 +-5.8, 62 left out |
| 1060000000, 260 fights | 20.1 +-5.7, 66 left out | 25.8 +-5.8, 43 left out |
| together | 22.8 | 27.5 |

4.7 better, +-5.7: likely small, not proven. Gun kills hardly move (54:253 to 61:260, 44:216 to 38:244); more missile kills, fewer losses nose to nose. Merge planning stayed off (`MergeFrom` below 0). Not counted in 4v4, or v R22.
