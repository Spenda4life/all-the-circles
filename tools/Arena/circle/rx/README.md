# Rate jet 1v1 on the gates: b3.txt is the set to use (2027-01-02)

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
