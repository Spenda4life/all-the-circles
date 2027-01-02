# V the rate jet's answer (rate-1v1 b4.txt), 2027-01-02: about even, stopped there

Clean counts, 300 fights: r2 44.4 +-5.8 (from 1020000000), 46.5 +-5.8 (1040000000). Nothing beats r2 by more than the error:
- `r3.spec`, 22 minutes v b4, b4, b3, G17 with the lead turn to learn: 40.4 v 44.4. Dropped; head-on deaths 32 to 57. Without its lead turn 42 (120 fights).
- No head-on gun wanted (`Fast.BotNoHeadOn` 45) 46.2, earlier dodge (`DodgeEarly` 0.3) 48.6, both 49.5 v 46.5: head-on deaths 23 to 12, a gain not proven.
- 120 fights a row, r2 48: forcing one circle 47 and 37, two circles 37, an offset pass 42 and 41, more fear of the gun 41 to 50, more energy 39, generation 15's numbers 29.

# Radius jet, 1v1, clean counts (draws and SAM kills left out, `ARENA_CLEAN=1`, `sc.sh`), 2027-01-02

| Radius jet | v the trained rate jet (rate-1v1 b3.txt), 300 fights from 1010000000 | v R22, 200 from 1011000000 |
|---|---|---|
| r1 | 40.5 +-5.8, 21 left out | 45.8 +-8.6, 69 left out |
| **r2** | **66.3 +-5.7**, 36 left out | 57.1 +-10.2, **109 left out** |

r2 = r1 and 29 more numbers, 30 minutes (`r2.spec`): gun range, closing, cutting across, missiles. R22 stalls with everybody; b3 doesn't.

Moves tried on r2 v b3, 100 fights a row, same seeds (r2 62.9 +-10):
- Lead turn by the merge planner from the first pass: advice 60, strong advice 53, flown as planned 49, with 25 deg offset 47, slower in 54. No gain.
- Lead turn as its own move (`LeadTurn.cs`, `LeadTime`, off at 0: pass them to one side, start the hard turn 1 to 2 s before the pass), first pass only, same 100 fights: toward them 59 (1 s), 53 (2 s), limiter off 60; away, for one circle, 54, limiter off 57; 600 m aside 57; nose low 48, nose high 60. At every pass 19 (53 head-on deaths) and 53. No gain. With it off the 100 fights are the same.
- Lag: fly to a place behind on their circle (`PlanTrail`) 60 at 400 m and 54 at 700 m; `LagTime` 2.5 54. No gain.
- Make it overshoot (barrel rolls, idle and brake with them behind; slow break): 66 and 62; on 300 fights 62.3 and 61.6 v 66.3. Fewer deaths from behind, no more wins. Dropped.
- Looking 10 s ahead: 40. One circle as a habit (`WCircle` -1.5): 62.

# Radius jet, 1v1 (XR), on the fixed gates (`BOT_GATES=1`, d1be96e)

V the fixed R22, fresh seeds from 990000000, 400 fights each: start.txt 23.9 +-4.2 (20.2 +-3.2 of 600 elsewhere), **r1.txt 42.1 +-4.8**. SAM sites ended 131 of r1's 400, evenly (65:66); median fight 446 s, was 356.
- r1 = start, `PassAngle=0` and faster (`Fast.SpeedWant` 1.35), then 26 numbers trained 36 minutes (`r1.spec`; `ARENA_HITS=0.3`: that share of a fight's worth goes by whose gun hit more).
- The team numbers flown in 1v1: 13.9 +-3.4. Burner off in the turn, slower passes, slow only for the shot: no gain (`scan-gates.txt`).

# Before the gate fix

Restarted 2027-01-01 22:13 UTC on the gates; long runs wait for the gate fix (burner never cut).
Before that fix (ea287ae, `BOT_GATES=1`), v the fixed R22: start.txt **64.5 +-3.8** of 600 (SAM sites end 329 of them, median 572 s). 200 fights a row, `scan-pass-before-gate-fix.txt`:
- Slowing down before the pass (`ArriveSpeed`, x best turn speed): none 63.5, 1.2 44, 1.0 42, 0.85 42, 0.7 34. Straight in (`PassAngle=0`) as well: 1.0 58, 0.85 58.
- Slow only close behind, for the shot: 55.5 to 60, no gain.

# The old pull (stopped 2027-01-01 21:28 UTC)

All counts: radius jet v the fixed `tuned/R22.txt` rate jet, `BOT_BEST_TURN=3`, jets of 0.9.2. They will not carry over to another pull or jet as they stand.

- `../start.txt`, untrained: **34.8 +-4.0** of 600 (seeds from 900000000). Killed by guns 210 times, 154 of all its losses from behind.
- `better-start.txt` = start + `XR.Fast.WEnergy=10`, `XR.Fast.WZone=3`, picked by hand: 47.0 +-6.9 v 36.5 +-6.7 for the start on the same 200 fights (from 940000000). Provisional: never counted on 300 or more fresh fights, and it was the best of eight rows.
- `unfinished.txt`: 24 neutral numbers trained from there, stopped at 29 of 55 minutes. No gain in its own count (about 30 of 100 all through, SAM endings at 0.15). Not counted on fresh seeds. Don't use it.
- First attack and defence training (`t1.spec`, 31 minutes): 21.9 +-4.0 v 32.8 +-4.6 for its start, 400 fresh fights. Dropped. With its attack numbers alone 19.5, its defence numbers alone 31.5 (200 each).

What the hand settings say (`scans.txt`, 200 fights a row, 300 in scan1):
- Slow as a habit loses: `XR.Fast.SpeedWant=0.75` 5.8. Never flying out for speed (`OutSlow=0`) 12.5. `WSpeed=8` on the better start 14.5.
- Ahead and Tail sets switch the Fast set off where they apply. Give both a full copy of the XR.Fast numbers first; with the plain ones attack is at 12.3, defence at 23.0.
- Too much is worse too: `SpeedWant=1.45` 26, `WEnergy=25` 32.
- Not tried: slow only close behind for the shot (Ahead = copy of Fast, `AheadRange` about 700, lower `Ahead.SpeedWant`); the way into a one-circle fight.

Tools: `scanf.sh LIST SEEDS FROM FOE BASE`, `tune.sh NAME`, `run.sh`; they and the specs expect files in /tmp/w.
