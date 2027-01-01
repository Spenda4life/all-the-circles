# Rate jet, 1v1 against the radius jet: where it stands

STOPPED 2027-01-01 21:28 UTC at Michael's word: no bot training until the new pull is settled. Everything here was trained on the
pull of 0.9.2 (`BOT_BEST_TURN=3`); if the pull changes, measure again before building on it.

Files, oldest first (each `.spec` is the run, `.log` its rounds, `.txt` the numbers):
- `a1`: attack (RX.Ahead), trained from starts behind the radius jet, whole matches beside them.
- `b1`: whole matches. DON'T USE: see ThreatFar below.
- `b2start`: b1 with RX.ThreatFar back at 0.
- `b2`: whole matches from b2start, stopped at about its end (62 minutes planned). NOT COUNTED on fresh seeds: its own number
  (mean of the candidates, SAM endings worth 0.15) went from about 66 to 75, which proves nothing.

Counted (rate jet's wins of 100, v R22's radius jet unless said):
- Start, 150 fights a foe, seeds 300000000: R22 67, G20 90, G19 79, G17 84, G15 88. About 3 in 10 of the R22 fights end by SAM sites.
- Drill, 300 a distance, seeds 310000000, start -> a1: kills from 2,000 ft 82 -> 90, 3,000 ft 61 -> 78, 4,500 ft 34 -> 33 (flies past in 8 of 10).
- a1 in whole matches, 300 fights, seeds 310100000: start 67.3 +-5.2, a1 61.5 +-5.9. No gain from the drill alone.
- b2start, 120 a foe, seeds 300600000: R22 65 +-9, xs 68 +-8, G15 88 +-5, G19 81 +-7. It was picked on these seeds. About as many wins as
  the start (other seeds), but SAM sites end about 1 in 10 (13 of 120 v R22), not 3 in 10.

Learned:
- Defence isn't the hole: with the enemy on its tail it gets out in 95 of 100 (120 fights). Attack is: it overshoots.
- RX.ThreatFar (from how far it counts their gun; 0: as ours) is a trap: 266 m gave 29 of 100 v G15, whose missiles then got it;
  back at 0, 88. 750 and 1,000 m end among the SAM sites. Leave it at 0.
- A first step of 0.12 on 38 numbers wrecks a good start (25 of 100); 0.07 or less.
- Time-outs in training: ARENA_LONGEST=800 with ARENA_STALL=0.15.

Next, if training starts again: count start and b2 on the same fresh seeds (300 fights v R22, xs, G20, G19, G17, G15; `v.sh`), then
train RX.Tail, then hand the set to the lead thread.

## Restart (Michael, 2027-01-01 22:12 UTC: on the new main, gates and heavier radius jet)
1. Merge radius-tight once the lead has moved it. 2. `count.sh` start.txt and b2.txt on the same fresh seeds. 3. Train whole fights from
the better one (step 0.06, 3 seeds a foe). Attack and defence sets alone gave whole fights nothing, here and in the lead's helpers' hands
(rx-ahead, rx-tail, rx-merge: no gain), so they go in as part of whole-fight training, not as drills.
