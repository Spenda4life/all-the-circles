# What was run, and what it said

Practice runs, on main 8e5f876 plus PRs 299 (bot fix) and 300 (thrust), neither merged yet. None of them counts until rerun on
the main Michael approves. Win share of the first named, 95% range; a SAM kill that ends a fight counts as a win.

| Bot | What it is | v Gen1 | v the one before |
|---|---|---|---|
| Gen1 | today's bot | - | - |
| P2@P1a | flies 25 moves ahead in its head, picks the best | 66.4 ±4.1 | - |
| P3@P1a | the same with the limiter off when it pays | - | 71.3 ±4.7 |
| P3@P3 | the same, evolved for each jet against each jet | 87.9 ±2.8 (480) | - |
| P5@P5 | adds a guess at the enemy's best move, and rules for a rate jet v a radius jet | running | running |

- Rate jet v radius jet, both Gen1: rate jet wins 29.8 ±3.6 (600). Among bots that look ahead, 5 to 35.
- A rate jet that flies by rules (hold 1.3 to 1.6x best turn speed, don't reverse between passes, ease the pull) goes from 19 to 56 of 100
  against P3's radius jet (160 fights), but about half of those fights end by SAM.

Later practice runs (quick looks):

- Coming in low (600 m), straight and at 335 m/s, against the plans the match draws: 66.3 ±4.3 of 480 (same bot otherwise).
- P10@S2 (that, plus RR and XR evolved for half an hour each) v P10@S1: 70.7 ±3.8 of 600.
- Rate jet v radius jet is rock, paper, scissors. A rate jet that sets up by the rules until 45 degrees ahead beats Gen1 97 of 100 and our newest radius jet 17;
  one that plans all the time beats the newest 39 to 72 and Gen1 25. Handing over when level (PlanEdge 0) gets 75, 50 and 81 (v P8's numbers): S3.
- A judge of positions learned from 8 rounds of self-play (P9, learn.py, selfplay.sh; 2,400 fights a round): 46 to 53, no gain. Dropped.
- A second move thought of after the first (P6): 50.6 ±3.5 of 660. Dropped.
- S4 = S3 with a new rate jet v radius jet (25 min of evolving), XR missiles, and the fight begun from 13 km: v S3 64.2 ±4.4 of 480, v Gen1 90.3 ±3.1 of 360
  (RR 99, XX 95, RX 63, XR 90). Rate jet v radius jet, both S4: 53.5 ±6.4 of 200, one ended by a SAM.
- S5 = S4 plus three things: rate v radius both ways evolved again (looks 6 s ahead, stays fast), RR evolved again, and the hands and slow-flight
  safety numbers evolved for all pairings at once (hands.axes, 25 min). v S4 94.4 ±2.1 of 480, v Gen1 97.2 ±1.7 of 360 (RR 98, XX 99, RX 98, XR 90),
  1 lost to the ground of 480. Most of the hands' gain is the safety rules for slow flight, which levelled the jet off too early:
  alone they win 78 of 100 on S4 (XX and RR, 160 fights).
- Throwing every missile away at the start (D10@A10) wins 80 in XX and 78 in RR v S3, because the jet is lighter; with weightless missiles 55.
  Kept as a strategy to measure against, not used.
- S6 = S5 with RR plan numbers, the same in XX, RX and the XR missiles evolved again: v S5 63.5 ±3.7 of 600 (RR 51, XX 57, RX 74, XR 91), v Gen1 about 99.7 of 300.
  The numbers of rest.axes gave nothing (50.5 ±2.7 of 600). RR and XX are close to level now.
- Ladder on fresh block 1,000,000 (tools/Arena/ladder.sh, 3,000 fights v the one before, 1,200 v Gen1, 300 matches of 2v2 each; S4 to S6 still to do):
  P3 v Gen1 86.8 ±1.2; S3 v P3 71.8 ±1.6, v Gen1 91.7 ±1.6, 2v2 66.3 ±5.3 and 90.3 ±3.2; S4 v S3 61.1 ±1.7, v Gen1 89.6 ±1.7, 2v2 58.0 ±4.8 and 81.7 ±4.2.
- Exploiter of S6 in RR: 68.8 ±3.7 of 600, partly by playing chicken (a mid-air counts as even, and who dodges gives up the shot); 61.5 ±3.9 without.
- S7 = S6 with those RR numbers less the chicken, idle and speed brake as moves (RR, XX), RX and XR evolved again, and team numbers (own targets, chosen by
  looking ahead). V S6 67.8 ±2.9 of 900 (RR 65, XX 54, RX 87, XR 83), v Gen1 97.7 ±1.3 of 480, 4v4 v S5 80 ±13 of 50. Rate jet v radius jet 40.5 ±6.9.
- Missiles and defence on S5: 19,600 fights with 20 numbers drawn at random, no gain. A round for the stopping rule, though on S5.
- Ladder, fresh block 1,040,000 (3,000 / 1,200 / 300 / 300 fights as above): S5 v S4 94.0 ±0.9, v Gen1 97.8 ±0.9, 2v2 84.3 and 94.7; S6 v S5 63.9 ±1.7, v Gen1
  98.4 ±0.7, 2v2 70.0 and 94.7; S7 v S6 67.1 ±1.6, v Gen1 96.8 ±1.0, 2v2 62.3 and 94.7. Rate jet's share v radius jet (600): Gen1 29.0, P3 16.3, S3 43.3,
  S4 55.5, S5 15.8, S6 24.7, S7 35.2 (±3 to 4).
- S8 = S7, hands evolved again, RR evolved again, a better collision dodge: v S7 about 59 (600), v Gen1 99.2 (360).
- S9 on P12 = S8 with a ground watch in place of the old margins over the ground: every tenth of a second, flown on for 1 s, is there still a pull-up (straight or
  to a side) that clears it? V S8 76.2 ±3.3 of 600 (RR 81, XX 78, RX 65, XR 75), v Gen1 97.8 of 360, 2v2 v S8 64 ±8; ground losses 3 of 600 against S8's 7.
- S10 on P12 = S9 plus: the look ahead may leave the limiter with over 100 m of height under it (was 600; OverRoom), a collision dodge that may pull past the
  limiter and so wait longer (DodgeOver, never under 16 m), new RX and XR numbers, RR phase 8 without its three look ahead numbers (with them it lost 19 of 100 to
  S4's missiles). V S9 61.0 ±3.1 of 900 (RR 67, XX 53 = not proven, RX 75, XR 50); rate jet v radius jet between two S10 about 51 ±11 of 150.
  A first S10 with a 13 m dodge in RX looked better (64.7) but only because the other jet gave way: with 13 m on both sides 46 of 200 fights ended in a collision.
  Rule from now on: fly every new set against itself in each pairing and count the collisions. S10: RR 6, XX 14, RX 0 of 150.
- Room left in the numbers: S11 thinking 3x as often (every 0.05 s, faster than a person could) beats S11 only 55.1 ±3.6 of 450, and half as often (0.3 s) is level, 52.4 ±3.7.
- XX on S10: two tries (helper, and 20 minutes here) gave nothing over S10; the league here kept no new numbers.
- S11 = S10 with RR phase 9 (its hole against S4 closed, dodge 18 m / 0.18 s) and a ground watch in RR that may pull past the limiter (GroundOver, 40 m).
  RR v S10 59.0 ±5.6 of 300, v S6 93 (S10 was 78 there, it lost to missiles), v S4 and Gen1 100 of 120. Other pairings as S10.

## The new game (from 2026-12-30, 14:25 UTC)
Michael's calls this morning: PR 299 (bot fix) on main, PR 300 with less turn drag for the rate jet (InducedDrag 0.135, SuctionLost 0.64), and missiles with no weight
and no drag while they hang on the jet. The branch carries all three ahead of main, so still practice; Gen1 is frozen for good when all are on main. First numbers here:
- S11 v Gen1 99.2 ±1.2 of 240, v S9 66.9 ±4.4 of 360, v S7 82.9 ±4.6 of 240. The generations carry over.
- Rate jet's share v the radius jet: Gen1 48.7 ±8.0, S11 57.3 ±7.9 of 150.
- XR phase 4 (S12-xr4) v S11's radius jet: level within the noise (55.0 ±9.8 of 100).
- RX on the new game (bots-evolve-rx, tuned/rx-p1-hands.txt): S11 with the plan numbers evolved for 25 min against S11, S12-xr4, S8, P3 and Gen1 (their radius jets), plus the
  mixed-jet helper's hands (S11-rx5). The two add up. 400 fights each on block 210,000, S11's rate jet then this one: v S11 59.8 to 78.5, S12-xr4 47.0 to 72.0, S8 88.8 to 93.8,
  P3 89.0 to 99.0, Gen1 98.5 to 98.5 (±1 to 5). Against its own radius jet (S11's) 0 collisions in 300. One in 2,000 lost to the ground.
- Quick ladder on the new game (600 v the one before, 300 v Gen1; results/ladder-newgame-quick.txt): P3 89.0, S3 69.8, S4 59.2, S5 89.8, S6 58.3, S7 63.7, S8 54.3,
  S9 74.7, S10 63.5, S11 51.7; v Gen1 97 to 99 from S5 on. The ladder helper's 3,000 fights give S11 v S10 50.4 ±1.0 (RR 51.1 ±3.1 of 1,000) and 44.7 ±4.4 of 300
  in 2v2, so S11 is NOT a generation on this game. S10 stays the newest.

## Gen1 is final (2026-12-30, 15:10 UTC)
PRs 299, 300 and 301 are on main (62c654e). Gen1 is frozen from it: file for file the same as the one used all night, and `same sim Gen1` agrees in all 120 fights.
Everything flown from the commit of this line on counts; everything above it was practice.
- The sim's speed work agrees with main: BalanceHarness on main and on this branch give the same file.
- Offensive and defensive time is recorded in every `vs` (README, last section). First looks: Gen1 v itself 4:4 % of the time within 3 km (rate jet v radius jet 5:13);
  a bot of today's level v Gen1 25:1 (RR 37:0, XX 36:0, XR 15:2, but RX only 3:3: the rate jet beats the radius jet head on, not from behind).
- G11-mixed = S10 with new RX (own helper) and XR (xr4) numbers: v S10 RX 79.3 ±6.5, XR 50.0 ±8.0 of 150. But G11 against itself: rate jet 79.3, so XR needs an answer first.
- RX phase 2 (hands.axes from rx-p1-hands, step 0.22): the league kept it, but on block 220,000 it is level with G11-mixed's rate jet, 400 each (v G11's radius jet 77.0 and then 75.5,
  S10 84.5 / 82.3, S8 94.5 / 93.0, P3 98.5 / 98.8, Gen1 99.0 / 98.8). Dropped; the hands of the rate jet v the radius jet are done for now.
- XR against rx-p2 or G11-mixed's rate jet, quick looks of 200 fights: the radius jet's own lines of S4, S5, S8, S9 win 4 to 7, S10 15, S12-xr4 19 to 29, P8 17 to 21. The radius jet
  flying the RATE jet's new lines (plan, rules and hands of RX, own missile numbers; tuned/xr-from-rx.txt) wins 53.0 ±6.8 and is offensive 17:3; flying its XX lines with those hands
  43.5 ±7.3. So the balance gap was mostly in the numbers, not the jets.

### The ladder that counts, upper half (block 1,200,000, helper bots-ladder)
results/ladder-newgame.txt, table with ladder_table.py. Flown before Gen1 was frozen on the same sim: S6 to S10 v Gen1 (1,200 fights each) flown again on main 62c654e came out
identical to the digit. 3,000 fights v the one before, 1,200 v Gen1, 300 matches of 2v2 each; offensive:defensive % of the time within 3 km from the first 200 seeds
(ladder-newgame-shares.txt); collisions per 100 fights against itself, 100 fights a pairing (ladder-newgame-self.txt).

| Bot | v the one before (RR / XX / RX / XR) | off:def | 2v2 | v Gen1 | off:def | 2v2 v Gen1 | rate jet's share | collisions RR / XX / RX |
|---|---|---|---|---|---|---|---|---|
| S6 | 62.0 ±1.7 (51 / 57 / 66 / 90) | 11:6 | 59.3 ±5.6 | 97.8 ±0.9 | 23:2 | 94.3 ±2.5 | 33.2 ±3.8 | 7 / 7 / 0 |
| S7 | 64.0 ±1.6 (68 / 51 / 86 / 60) | 11:2 | 59.3 ±5.3 | 97.5 ±0.9 | 27:1 | 96.3 ±2.3 | 45.7 ±3.9 | 2 / 15 / 1 |
| S8 | 58.8 ±1.6 (62 / 59 / 50 / 61) | 5:3 | 50.3 ±5.1 | 97.7 ±0.8 | 30:1 | 96.7 ±2.0 | 53.2 ±3.8 | 4 / 7 / 0 |
| S9 | 72.7 ±1.5 (84 / 74 / 66 / 55) | 11:3 | 73.7 ±4.8 | 98.3 ±0.7 | 32:1 | 98.3 ±1.4 | 56.8 ±3.9 | 5 / 1 / 0 |
| S10 | 63.2 ±1.6 (69 / 55 / 83 / 48) | 14:4 | 62.3 ±4.9 | 98.8 ±0.6 | 23:1 | 98.0 ±1.6 | 53.3 ±4.0 | 6 / 4 / 1 |

- S11 v S10 50.4 ±1.0, 2v2 44.7 ±4.4: not a generation. S5 v S4 91.5 ±1.1, 2v2 85.0 ±4.2; the rest of the lower half is with the missile helper.
- S8 lost 39 of 3,000 to the ground v S7, 1.3 in 100: over rule 3's limit of 1. S9 and S10 are under it (8 and 16).
- Behind an enemy more often v Gen1 does not mean stronger: S10 is 23:1 where S9 was 32:1, and wins as much.

## Generation 11 (15:50 UTC)
P12@G11 = S10 with: RR PlanKeep 0.0043, PlanWary 0.256, PlanLeaves 0.067 (holds on to a move less; the exploiter's find); XX p2 (plan evolved again, PlanReserve 600 m);
RX from the RX and mixed helpers; XR plan evolved against that rate jet (xr-plan-q); in team fights S9's RX numbers (TRX).
V S10 65.8 ±2.9 of 900 (59.0 / 59.3 / 84.7 / 73.3), offensive:defensive 8:6; 2v2 60.5 ±6.6 of 200; 4v4 63.3 ±6.9 of 120. Against itself: collisions 6 of 240, rate jet's share 40 ±12.
XR candidates v G11-mixed's rate jet, S6 and Gen1 (200 each): xr-plan-q 58.5, 87.5, 99.0; beat-mixed-xr2 48.5, 56.5, 95.5; xr-from-rx 52.0, 39.0, 89.0.
- XR from its XX plan numbers and RX's hands, plan evolved 25 min with ARENA_POS=0.3 (tuned/xr-from-xx.txt): v G11's rate jet 50.0 ±6.4 of 200 where G11's own XR (xr-plan-q) wins 56.0 ±7.0
  on the same seeds. Not better; kept as another radius jet to train against.
- RX on G11, quick looks of 200 v G11's radius jet: G11's own 44.0, rx-p2 45.0, G11's XR lines in the rate jet 41.5, its RR lines 33.5 (±6 to 7). Swapping seats, which made XR, gives RX nothing.
- RX phase 3 (plan.axes from G11, 25 min, step 0.14, ARENA_POS 0.3; foes G11 twice, xr-from-xx, S10, S8): dropped by the league, [48, 47, 52, 76, 96] to [42, 41, 55, 78, 88].
- RX on G11, one change at a time v G11, 400 fights each on the same seeds: 32 changes to the way in, the look ahead, its weights, guns and missiles gave 31 to 45 where G11 as it
  is gave 40.0; the best three and three more flown on 1,200 fresh fights gave 42.7 to 46.0 against 46.4 for G11 as it is. Nothing. Worse for sure: coming in at 1,500 m (31.5), opening fire
  at 1,500 m (33.8), an 8 s look ahead (34.8). So G11's rate jet wins about 46 ±3 of 100 of its fights with G11's radius jet, and is offensive:defensive 2:15 in them.
- A cost on running straight away after the pass, or running with a harder turn, changes nothing (46.0 ±2.8 of 1,200): not kept.
- RX phase 4, old guns, from a second start (the rate jet on xr-from-xx's plan lines; plan.axes, 25 min, step 0.1, ARENA_POS 0.3): from [32, 34, 41] to [50, 47, 60] v G11, but on 600 fresh fights
  46.7 ±4.0 v G11 (PlanBrake set to 0.2), the same as G11's own rate jet (46.4 ±2.8), and 2 collisions in 100 fights. Another start ends in the same place. tuned/bots-evolve-rx-b.txt.

### Exploiter of G11, mixed jets (helper bots-beat-mixed)
All P12, final Gen1, no ARENA_ settings, the radius jet's side (XR). Kind: a real gain over G11, S10 and Gen1, with a hole against S6 (below).
- beat-mixed-xr4 (S11's XR evolved against S11, then G11-mixed and S10, then G11; 90 min) v G11's rate jet 73.2 ±3.5 of 600 (block 1,310,000); G11's own XR
  46.0 ±5.8 of 300 there and 53.5 ±4.1 of 600 on block 1,300,000. Off:def 16:2, ground losses 2 and collisions 4 of 600. v S10 90.0 ±5.6, Gen1 100 of 100. The step before it, xr3: 67.7 ±3.7 of 600 (block 1,300,000).
- What carries it, each group put back to G11's values (160 fights each, seeds 250,000, xr4 not flown there): PlanRange 1546 -> 50; speed (WSpeed, SpeedWant, DefSpeed, BurnBelow) -> 53; gun
  (PressOn 0, GunCone, GunRange, PlanShot, GunWide) -> 61; brake and gate are not used. The other way about, on G11: range alone 44, with speed 45, with speed and gun 65.
- beat-mixed-xr5 = xr4 with G11's ten look ahead numbers back (PlanAhead to ThenKeep): 76.0 ±4.3 of 400 v G11, fresh seeds 251,000; ground 2, collisions 2.
- The hole: v S6's rate jet xr4 57.0 ±9.3 of 100, xr5 60.0 ±11.9 of 60, where G11 gets 90.0 ±5.6 of 100. Most of those fights are ended by SAMs after about 670 s. PlanRange back to
  G11's helps only in part (71.7 ±11.2 of 60).
- The hole seen in a trace (seed 1,311,003): the radius jet sits 1.3 to 1.4 km behind S6's rate jet, nose 8 degrees off, both round and round at 1.5 and 1.66 x best turn speed for five
  minutes, just out of the gun's reach, until the SAMs come. A rule for it (after 5 or 15 s of that, want 0.6 or 0.75 of the speed and cut the burner) gave 53 to 65 of 40 fights against 62.5
  without: no gain, dropped.
## Generation 12 (16:40 UTC)
P12@G12 = G11 with RR from rr-k12 (plan evolved, dodge 18 m / 0.12 s), XR hands evolved again here, G11-2v2's team and way-in numbers. V G11 58.8 ±3.7 of 600 (62.5 / 54.5 / 48.0 / 71.0),
offensive:defensive 9:6, 2v2 55.0 ±5.2 of 300, 4v4 61.0 ±6.8 of 200, collisions against itself 6 of 200. XR v S6 81.7 ±7.0 (beat-mixed-xr5 there 63.3, so not taken, though it beats G12's
rate jet 78.5 v 65.0). XX: xx-a1 v G11 51.5 ±4.9 of 400, not taken; the fourth try in XX without a gain.
### Generation 11 measured (block 1,400,000, helper bots-ladder; results/ladder-G11.txt, ladder-S10-v-earlier.txt, ladder-G11-xx.txt)
P12@G11 passes all three rules. Offensive:defensive % of the time within 3 km in brackets.
- V S10, 1v1: 64.2 ±1.6 of 3,000 (RR 58.6, XX 58.1, RX 82.0, XR 69.6) [9:6]; ground losses 8 to 20. 2v2 57.0 ±5.6 of 300 [11:11]. 4v4 61.3 ±4.5 of 400 [18:16], 9 of its 1,600 jets lost to the ground, S10's 1.
- V Gen1: 98.8 ±0.6 of 1,200 [26:1]; 2v2 98.3 ±1.4 of 300 [25:4].
- Rate jet's share, G11 in both: 43.7 ±3.9 of 600. Against itself, 300 different fights a pairing, collisions in 100 fights: RR 2.0, XX 1.3, RX 0.7.
- V every earlier generation, 402 fights each on the same seeds, G11 then S10: P3 96.8, 93.8; S3 93.8, 86.6; S4 96.3, 93.8; S5 82.6, 84.3; S6 89.1, 81.1; S7 83.3, 75.4;
  S8 84.3, 77.9; S9 77.1, 66.4 (±2 to 4).
- In XX it looked weaker than S10 v S5 (71 v 81) and S3 (87 v 93), on 134 fights each. 600 fresh fights each: v S5 84.2 and 82.5, v S3 90.7 and 93.3 (±2 to 3). No hole.

## Generation 13 (17:10 UTC), the last on the old guns
P12@G13 = G12 with rr-g13 (evolve-rr phase 13), xx-p3 (evolve-xx: arms and plan), rx-g13 (plan evolved 22 min here from G12). XR as G12: the helper's phase 9 is level with it. V G12, three blocks:
58.5 ±2.7 of 1,200, 55.3 ±4.0 of 600; 2v2 52.5 ±8.6 of 80 (thin); v S6 88.0 ±4.0 of 300; against itself 4 collisions in 300. RX v G12's radius jet 46 (G12's own rate jet 36).
New guns merged. ARENA_GUN=old gives the old fights exactly (180 1v1 and 20 2v2 compared).
- RX on the new guns (newguns.axes from G13n, 25 min, step 0.14, ARENA_POS 0.3; tuned/rx-ng1.txt): league, 60 fights a foe, [55, 55, 39, 48, 99] to [68, 71, 59, 61, 92] v G13n twice, beat-mixed-xr5,
  xr-from-xx and S9. Before the 2 NM awareness was merged.
- On G14d's code (2 NM awareness), 400 fights v G14d's radius jet: rx-ng1 65.8 ±4.2, G14d's own rate jet 73.8 ±4.2. rx-ng1 is not better; new-guns has RX.
- XR v G14d's rate jet, 200 fights a try: the radius jet flying G14d's RX lines 15.0, rx-ng1's 10 to 17, G14d's XX lines 6.5, its own with RX's shot hands 23.0, xr-from-rx 17.5, xr5 12.0; its own
  about 22 to 26. What swapping the lines did on the old guns, it no longer does.
- How it loses: in four traced fights the radius jet left the first head-on pass with 30, 0, 35 and 14 health, the rate jet with 47, 100, 86 and 39. It is behind the enemy more than the rate jet is (3:1),
  but too late. The rate jet slows from 1.6 to 1.3 x its best turn speed for the pass, the radius jet goes through at 1.8.
- One change at a time in XR, 400 fights each v G14d's rate jet (24.5 ±4.3 with next to nothing changed): 28 changes to gun range, aim, threat, braking, shot hands, speed and height on the way in, dodge gave 0.8
  to 24.8. Nothing. Worse for sure: coming in slow (180 m/s 12.8) or high (3,500 m 8.3), a wider dodge (7.3), not firing head on (0.8).
- Why XR loses to RX (G14g, new guns): the collision dodge. Each bot breaks off a head-on pass at the last moment its own pull still makes DodgeMiss of room; at 6.5 g against 10.5 the radius jet's
  moment comes about 0.15 s sooner, after which the rate jet need not dodge and shoots at a target that no longer shoots. Radius jet's wins, 400 fights each on seeds 5,233,000 on: as it is 28.3 ±4.1;
  rate jet made to break 0.05 / 0.1 s sooner 38.5 / 45.3; radius jet with 12 m of room 55.0 (38 collisions), 8 m 71.3 (30 collisions), counting on the limiter-off pull 49.0 (43 collisions): chicken, not used.
  `Arena guns`: inside 300 m the rate jet gets 13.3 rounds and 7.9 hits away a fight, the radius jet 6.5 and 4.8.
- Coming in beside them so that the paths miss with no dodge (aim 15 to 1,000 m to the side from 3 to 9 km until 600 to 2,000 m, level, up or down; 17 versions): 3 to 30, none above the 27.3 without.
  It takes the nose off just as the gun comes into range. Code not kept.

## The new guns (helper bots-new-guns), 10 hits to kill at 500 ft, 25 at 2,000 ft, none beyond
Everything here belongs to the new guns only. 1v1, quick looks unless a block of 1,000,000 or more is named.
- **The order of the generations holds.** Matrix of G12, G11, S10, S9, S8, Gen1 (240 fights a pairing, seeds 60000, the same with either gun): ratings old gun 1000, 939, 872, 805, 695, 122;
  new gun 1000, 957, 897, 855, 742, 191. The steps are smaller: G12 v G11 59 -> 53, v S10 73 -> 67.
- **Head-on passes still decide it.** G11 v itself (200 fights a pairing, seeds 62000): head-on share of gun kills 85 -> 71% in RR, 71 -> 78 in XX, 82 -> 80 in RX. RR kills come nearer, median 261 -> 111 m.
  What changed is who wins them: the rate jet's share v the radius jet goes from 47 to 70.
- **Fire beyond 2,000 ft is wasted but costs nothing.** G11 with its old gun range fires about 45% of its rounds from over 610 m (RR 47 of 108 a fight), none of them hits. Holding fire inside 610 m:
  51.3 ±2.3 of 300 v the same bot, no worse and no proven gain (rounds are unlimited, the heat cools in time).
- **GunFar, GunFade, GunClose by hand on G13n** (402 fights each, seeds 67000; one change at a time): GunFar 700 / 900 / 1100: 48.8, 52.2, 48.8; GunFade 200 / 800: 53.5, 48.5; GunClose 0.75 / 1.5 / 3:
  49.3, 50.7, 46.8 (all ±4 to 5). The two best single cells did not hold on 400 new fights (GunFade 200 in RR 59.7 -> 52.0, in XR 52.2 -> 36.3; G13n there 39.3). The numbers as they stand are a sane start.
- **RX: tuned/newguns-rx.txt** = G13n with RX evolved 11 min on newguns.axes from G12. Block 4,000,000, 800 fights v G13n's radius jet: 70.1 ±3.1, G13n's own rate jet there 59.8 ±3.4. Offensive:defensive
  3:13 (3:8), ground losses 0, mid-airs 3. 200 fights each, then G13n's: v G12 76.0 / 64.5, beat-mixed-xr5 61.0 / 43.0, S9 95.0 / 96.0, Gen1 97.5 / 97.5 (±2 to 7). Against its own radius jet 1 collision in 300.
- RR and XR evolved the same way from G12 beat G12 (73, 57) but not G13n (48.3 ±5.9; XR 33.0 ±5.1, G13n's 40): dropped.
- **A start for XR:** beat-mixed-xr5's radius jet wins 57.0 ±7.5 of 200 v G13n's rate jet, G13n's own radius jet about 40.
### Mixed exploiter after G11 (helper bots-beat-mixed)
- Old guns: G12-xr5 v G12's rate jet 81.0 ±5.4 of 200 (seeds 260,000); G12's own radius jet about 65 there. Mixing G12's and xr5's numbers (a third, half, two thirds) trades one for the other: v G12 53, 57, 62,
  v S6 88, 88, 68. RX evolved against G11 for 25 min (beat-mixed-rx1): 36.0 ±7.2 v G12 where G12's own gets 34.5, no gain.
- XR.LateAt (P12, off by default): after so many seconds of a 1v1 the numbers under LXR take over. xr6 (G12's own radius jet from 240 s) v S6 75 ±13 of 60 where xr5 gets 55, v G12 78 (xr5 81).
  xr7 (LXR evolved 22 min against S6), first flown on the new guns: v S6 66.7 ±12.7 of 60 where xr5 gets 50, but v G13 39.5 ±7.0 of 200 where xr5 gets 48.5. Not kept.
- New guns, v G13's rate jet, 200 fights on seeds 270,000: G13's own radius jet 36.0 ±5.8, newguns 36.0 ±6.7, G13-xr5 48.5 ±7.4. xr5's losses are now half by missile (49 of 103).
### Missiles on the way in (helper bots-beat-mixed, on G14g with the auto aim)
- Why the radius jet loses: traces show both flying straight at each other to the first pass, locks at 25 to 30, no missile, and the rate jet winning the head-on guns. A bot never fired below the tone (35 lock);
  the game lets anyone fire on the growl. New number in P12: FireTone (x the tone, 1 as before, same fights).
- G14g-growl (by hand: XR fires all four from 2,500 m at 20 lock or more, two in the air, 0.5 s apart, any aspect) v G14g's rate jet: 50.5 ±5.2 of 400 (block 6,310,000), G14g's own radius jet
  26.5 ±6.0 of 200 there. No ground losses, 3 collisions, off:def 2:1; 26 kills by missile, the rest is guns: hits taken per fight 9.0, was 13.8. V S9 90.0 ±6.3 of 100.
- The same for the rate jet, v G14g-growl: 60.0 ±9.3 of 120 where G14g's gets 40.8 ±8.9. In RR 55.8 ±7.8 (9 collisions of 120) and XX 53.3 ±8.4, neither proven. From 24 lock 31, 28 lock 33, 15 lock 35, 20 lock 45 (120 each, seeds 290,000).
### Generation 12, first half (block 1,410,000, helper bots-ladder, results/ladder-G12.txt); the missile helper goes on with it
Script: tools/Arena/measure.sh. Offensive:defensive % of the time within 3 km in brackets.
- V G11: 56.0 ±1.7 of 3,000 (RR 59.6, XX 53.8, RX 45.6, XR 63.8) [9:6], ground losses 12 to 13; 2v2 52.0 ±5.5 of 300 [11:11], no proven gain.
- V Gen1: 98.5 ±0.7 of 1,200 [22:1]; 2v2 97.3 ±1.8 of 300 [26:4]. Rate jet's share, G12 in both: 36.5 ±3.7 of 600.
- Not flown: 400 of 4v4 v G11, collisions against itself, the earlier generations (with G11 on the same seeds, for rule 2).

## Generation 14 (18:08 UTC), the first for the new guns, 2 NM awareness and auto aim
Official on the old game (bots-missiles): G12 v G11 56.0 ±1.7 of 3,000, 9:6, 2v2 52.0 ±5.5, 4v4 52.5 ±4.7, v Gen1 98.5; G13 v G12 57.3 ±1.7, 8:4, 2v2 58.0 ±4.9, 4v4 50.3 ±4.8, v Gen1 98.8.
P12@G14 = G13n (G13 firing only inside the gun's reach) with rr-g15, xx-s1, newguns-rx and shot hands, xr-n2, H0-4v4's team rules, and missiles on the growl in every pairing. V G13n 71.0 ±3.6 of 600 (57/78/88/68), 4:5;
2v2 71.0 ±9.3 of 100, 8:9; 4v4 65.0 ±9.4 of 100, 14:14; v Gen1 99.2 ±1.2 of 240, 11:1; itself: 6 collisions in 360.
- XR with only the head-on pass evolved (tuned/pass.axes: 16 numbers of aim, trigger and what makes it aim; 20 min from G14g, step 0.15, ARENA_POS 0.3, foes G14g twice and S9): league [26, 24, 74] to [50, 49, 84].
  Its 16 numbers on G14 = tuned/G14-xrpass.txt. 600 fresh fights each, block 5,240,000, G14's radius jet then this one: v G14's rate jet 41.3 ±4.2 to 65.0 ±3.7 (offensive:defensive 2:1 both), v S9's
  87.7 to 93.0. 200 each: v S11 77.0 to 86.5, v Gen1 99.0 to 99.5. Against itself (400): 5 collisions, 1 lost to the ground. So few numbers with one job found what 30 to 60 at a time did not.
- A hole in G14's XR, not from this change: 200 fights each v S6's rate jet 39.0 ±7.6 (this one 38.5) and v P3's 41.5 ±7.0 (36.5). About 190 of 200 of them end by the SAM sites, not by a gun: neither side gets a kill.
- The same 16 numbers in the other pairings, 300 each: RX 38.7 (36.0 without), RR 60.0 ±5.9 but 15 collisions, XX 40.0. They don't carry over as they are.
- RX pass.axes v G14-xrpass: stopped unjudged after a part of its 18 min, because the gun changed again.
- The fights with no kill (G14 or G14-xrpass in the radius jet v S6 or P3 in the rate jet), three traced or partly: the radius jet sits 1,300 to 1,500 m behind the rate jet, 90 to 130 deg off its nose, both turning, and
  comes no closer until the SAM sites end it; all its missiles went in the first 80 s, beaten.
- G14-xr-k1 (XR of G14g-growl evolved 11 min on growl.axes, step 0.14, v G14g, G14g with growl in RX, and S9; MissileThink 0.5) on G14 v G14's rate jet: 51.7 ±3.9 of 600 (block 6,320,000), G14's own
  radius jet 41.7 ±4.0 on the same seeds. No ground losses, 1 collision, off:def 2:4 (G14 3:1). V S9 86 ±7 (G14 91 ±5), v Gen1 97 ±4 (G14 100), 100 each.

## The rate jet v the radius jet on the gun by distance with auto aim (helper bots-new-guns)
- r2 (plan.axes, hands.axes from newguns-rx, 20 min): level with G14g's (70.0 ±5.3 v 71.0 ±5.0 of 300). Dropped. r3 (newguns-shot.axes from G14g): 80.1 ±2.8 of 800 v G14g, G14g's own 72.1 ±3.1 (block 4,010,000),
  but on G14's missiles level v G14 (58.7) and weak v S9 (76.7, G14 88.3); only a start for the next.
- **tuned/newguns-rx4b.txt** = G14 with RX from r3, next.axes 11 min, plan.axes 10 min, foes G14 twice, S9, itself. V G14's radius jet, block 4,020,000, 800 fights: 86.3 ±2.3 (G14's own 61.6 ±3.4); offensive:defensive
  1:1; ground losses 0; mid-airs 2. Against itself mid-airs 1 in 400. 200 fights each, then G14's: G12 82.5 / 82.0, S9 90.5 / 91.5, xr5 81.0 / 75.0, S8 96.0 / 93.5, Gen1 97.0 / 98.0. No hole.
  2v2 v G14 54.7 ±4.3 of 300, 4v4 51.5 ±6.7 of 200.
- **The bots have become head-on duellers.** Gun kills head on, G14g v itself, 200 fights a pairing: RR 84%, XX 97%, RX 95%; offensive or defensive 0 to 5% of the time within 3 km. V Gen1 the same bot kills from behind
  (RR 76 of 120 gun kills from behind, 6 head on). Told not to fire within 60 deg of head on (BotNoHeadOn 60) it wins 13.3 ±4.0 of 240 v itself and still 97.3 of 150 v Gen1.
## Generation 15, base (18:45 UTC)
G14 + G14-xrpass (XR), FightOn 1 in RX and XR, TRR = G13n-shot's RR (teams). V G14 on the gun by distance: 54.5 ±2.3 of 600, 5:5; 2v2 54.3 ±5.3 of 300, 9:8; 4v4 55.5 ±6.4 of 200, 16:14; itself 10 collisions in 480.
On one-bullet-gun: v G14 55.3 ±3.0 of 300 (50/50/60/72), 4:4; v S9 92.9 ±3.3 of 240; v Gen1 99.6 ±0.8 of 240, 13:1; G14 v G13n 67.5 ±6.1 of 240.
My own second start in XX (S9's numbers, next.axes, 17 min) reached 43 mean v G14, G14, S9: below G14's own; stopped.
ARENA_GUN=old now also sets the old tight cone and no auto aim.
- One-bullet gun, RX with only the head-on pass evolved (pass.axes, 15 min from G15, step 0.15, wins alone, foes G15 twice and S9; tuned/G15-rxpass.txt): on 600 fresh fights each (from 5,251,000) v G15's radius jet
  G15's rate jet 34.3 ±3.9, this one 49.3 ±4.3, offensive:defensive 0:0 both. What it still loses to most is missiles: 137 of its losses against 40 of its own kills.
- S6 and P3 in the rate jet v G15's radius jet on this gun (120 each): 18.3 ±6.6 and 33.3 ±9.2, 115 and 104 of 120 ended by the SAM sites. Worse than on the gun before.
- One-bullet gun, G15: **newguns-rx7** (next.axes 15 min from newguns-rx5, G15's own RX kept in teams under TRX) v G15's radius jet 83.5 ±2.5 of 800 (block 4,040,000), G15's own 35.3 ±3.3. But mid-airs 43 in 800
  (5 for G15), 19 in 600 against itself, 100% of its gun kills head on, and v G13n 73.7 where G15 has 82.3 (300 each): not a clean step. Much of it is not giving way: with RX.DodgeMiss 18 and DodgeEarly 0.1 it falls
  from 79.7 to 61.3 of 300, with 20 / 0.15 to 33.3 (G15's own from 33.0 to 19.7 with 18 / 0.1). A second run at ARENA_POS=0.3 was the weaker one (60 to 68 v G15).
  newguns-rx8 (15 min more with G13n in the pool): wins the G13n side back at the price of the G15 side (league check, 75 fights each, 86 -> 72 v G15, 77 -> 87 v G13n).

## Generation 16 (19:32 UTC)
G15 + N0-4v4 (teams) + rr-g15b (RR) + XX, XR from pass.axes + RX fresh-rx-ra1 + XR.Radius.LooseLock 73.6, InFlight 1.12. V G15 63.7 ±3.0 of 900 (59/63/71/67), 5:3; 2v2 56.0 ±5.2 of 300; 4v4 63.0 ±9.6 of 100;
v Gen1 97.8 ±1.7 of 360, 16:1; itself 8 collisions, 0 ground losses in 600; rate jet's share with itself in the mixed pairings 74.
RX candidates v G15 (150 fights): ra1 74.7, ra3 82.7, rb1 64.0; v G16's XR 77.3 / 74.7 / 68.0; v G13n (60) 90 / 87 / 77; v S6 (30) 90 / 73 / 97. ra1 taken: no weak one among them.
XR v S6's rate jet (80): FireAspect 143: 21; FireFar 5,800: 9; LooseLock 73.6 + InFlight 1.12: 46. Cutting across the circle when stuck behind out of reach (code, dropped): 6 to 17 of 48.
### RX and the hole v S6, before and after G16 (helper bots-evolve-rx)
- RX missiles and growl (missiles.axes from G15-rxpass; tuned/G15-rx2.txt), 600 fresh fights each from 5,253,000 v G15's radius jet: G15-rxpass 49.0 ±4.2, G15-rx2 58.3 ±3.8; 10 collisions in 600, 0 ground. Overtaken by G16's ra1:
  v G16's radius jet G15-rx2 37.7 ±5.9, G16's own rate jet 77.3 ±4.6 (300 each, 5,257,000). Not taken further.
- Cut the corner (my own version: extrapolate the circle of an enemy we can't close on, fly for the first point we reach as soon as it does, after 3 s of stalemate): in G15's line v S6's rate jet 15.8 ±6.8 to 30.0 ±8.8 of 120,
  v P3's 29.2 ±8.5 to 42.5 ±8.3. On G16, whose missile habit is mended, nothing: v S6 37.5 ±6.4 without, 36.5 ±7.4 with (200 each, 5,256,000). Code dropped; it is in commit history of this branch. A clear no.
- G16's XR v S6's rate jet is 37.5 ±6.4 of 200 on fresh seeds (the 46 was of 80).
### Round 1 on G16, RX pass.axes (helper bots-evolve-rx): a find, and a floor G16 breaks
tuned/G16-rxpass.txt = G16 + RX pass.axes (20 min, step 0.11, foes G16 twice, S9, S6, SELF) + DodgeEarly 0.08 in RX, XR and XX. Seeds 5,261,000 to 5,284,000, all fresh.
- **G16 is under the board's floor of 0.08 for DodgeEarly in three pairings: RX 0.026, XR 0.012, XX 0.** Who dodges later wins the pass: G16's rate jet v G16's radius jet, 600 fights each: 75.5 as it is, 64.7 with RX at 0.08 alone,
  44.3 at 0.15. With both sides at 0.08 it is 76.0 ±3.5 and 0 collisions in 600 (13 before), so nothing is lost if everyone keeps the floor.
- The evolved RX as it came out: 84.0 ±3.0 of 600, but 43 collisions in 600 (over rule 3's 5 in 100). With both sides at 0.08: G16 76.0 ±3.5, evolved 83.7 ±2.9 (same 600), 5 collisions. Gun kills 453:145 to 499:97.
  V G16 as it is (its radius jet at 0.012) the evolved one at 0.08 gets 73.0 ±3.6, 40 collisions. RX.DodgeMiss 20 instead: 63, 24: 33 of 300.
- RX v older bots, G16 then this one: Gen1 92.3 ±2.1 and 93.7 ±2.1 (600 each; a first 200 said 96.0 and 90.5); 200 each: G15 74.0 / 81.5, S9 93.5 / 93.5, S6 85.0 / 85.5, P3 82.0 / 77.0 (±5 to 6, open).
- XR with the floor, 300 each, G16 then this: Gen1 92.7 / 92.7, S9 85.0 / 87.0, S6 40.7 / 41.0, but v bots under the floor G15 60.7 / 54.7, G16 23.0 / 16.0. XX v G16 50.5 ±4.1 of 400.
- Against itself, rate v radius: 86.5 ±2.7 of 600 to the rate jet, 5 collisions, 1 ground loss (0.08 on RX and XR). XR has still more to find.
- V Gen1 G16 has 92 to 93 in both mixed pairings on fresh fights: rule 1 asks 98 over all four.

### Rate jet v radius jet from starts of its own (helper bots-fresh-rx, 19:45 UTC)
Method: `Arena breed` (Breed.cs) crosses the lines of many bots, wild ones too, and keeps what does well; no RX line of a generation was among the parents. The start that worked: the RADIUS jet's
lines (S9's and G11's XX, XR) in the rate jet's seat. The best of the random starts won 18 of 100 v G11 and was dropped.
- **tuned/fresh-rx-g16.txt = G16 with new RX lines, DodgeEarly 0.08, DodgeMiss 16.** Rate jet's seat, one-bullet gun, fresh seeds (blocks 3,320,000 and 3,325,000), next to G16's RX with the same 0.08:

  | v | fresh-rx-g16 | G16's RX, DodgeEarly 0.08 |
  |---|---|---|
  | G16 (600) | 71.8 ±3.6 | 62.7 ±4.0 |
  | G15 / G14 (300 each) | 82.7 / 79.3 | 71.0 / 74.7 |
  | S9 / S6 / P3 | 94.0 / 96.0 / 95.3 | 90.0 / 75.0 / 79.7 |
  | Gen1 | 95.3 ±2.3 | 91.0 ±3.1 |

  Collisions v G16's radius jet 11 of 600 (the other 18), ground losses 0, offensive:defensive 0:1 v G16 (both). 2v2 v G16 48.0 ±6.4 of 200: level. 4v4 not flown.
- **Dodging late is worth about as much as all of this.** G16 as it stands has RX.DodgeEarly 0.026 and XR 0.012, under the board's 0.08. On one block (300 each): G16's rate jet v G16 77.3, with 0.08 66.3, v a radius jet with
  0.08 87.0, both 0.08 78.3. My own line with DodgeEarly 0.004 (fresh-rx-g15.txt) gets 87 v G15 and G16; with 0.08 it is 65 to 68. So look at 85s with that in mind, and set 0.08 in both seats of the final one.
- **Position: a clear no.** Of 92 gun kills v G15 all 92 are head on (median 204 m), 0 from behind; time offensive 0 %. A run with ARENA_POS=1.5 (18 min) still had 0 % and won 59 v G15. On the one-bullet gun the
  head-on pass still decides bot fights: 14 % of the rounds hit there. (fresh-rx-g15, the late dodger.)
- What carries it (ra3 v G15 85, groups put back, 120 fights each): the look ahead's weights and wanted speed -> 46, missiles and flares -> 66, the pass, hands and rules -> about level.
- XR from starts of its own: 26 to 44 of 100 v G14 where G14's own had 38, 53 to 58 v G15 where G15's had 65. No gain.
## Maneuvers, round 1: how Gen1 beats G16 in the mixed pairings (one-bullet gun)
Of 150 seeds a side (A on team 0), G16 lost 10 in the rate jet and 8 in the radius jet. All 8 radius jet losses are the same fight: after a pass or two it climbs steeply with the nose 80 to 130 deg off, falls to 0.35 to 0.65 of
its best turn speed, and Gen1 at 0.75 comes up from below and shoots it in 1 to 3 s. In the rate jet 7 of 10 are the same thing in a turn: 0.5 to 0.6 of best speed, 3 to 4 g, nose 95 to 150 deg off, Gen1 behind at 0.6 to 0.95.
Two died slow to a missile (after 2 were flared off), one in an even head-on pass.
**tuned/G16-fast.txt = G16 with RX.SpeedWant 1.25 (0.88) and XR.DefAngle 3 (1.62).** Fresh seeds, G16 then G16-fast, wins of 100:
| v | fights each | rate jet | radius jet | seeds |
|---|---|---|---|---|
| Gen1 | 600 | 93.8 ±2.0 / 95.8 ±1.6 | 95.8 ±1.8 / 98.5 ±1.1 | 3,600,000 |
| G16 | 600 | 78.8 ±3.4 / 82.2 ±2.9 | 21.2 (the other seat's 78.8) / 22.2 ±3.5 | 3,610,000 |
| S9 | 200 | 96.0 / 93.0 | 88.0 / 90.0 | 3,620,000 |
| S6 | 200 | 75.0 / 89.5 | 41.0 / 47.5 | 3,620,000 |
| G15 | 200 | 77.5 / 74.5 | 59.0 / 56.0 | 3,620,000 |

Margins at 200 are 4 to 7. Only S6 v the rate jet is a clear gain there; S9 and G15 are level within them. V G16 the rate jet's gain is 3.4, inside the margins of the two runs, but every look before it (100 to 150 seeds) had it too.
Mixed teams v G16: 2v2 49.7 ±2.3 of 600, 4v4 49.6 ±4.1 of 240 (TRX has its own SpeedWant 1.24 already). Collisions v G16: 7 and 8 in 600. Not run: the set against itself, ground losses 0 or 1 in every run above.
So rule 1's "v Gen1 at least 98" is met in the radius jet and not in the rate jet; its remaining losses are 20 gun, 6 missile of 600. The rate jet still takes about 80 of 100 off the radius jet between two of these.
No good: more weight on speed when losing (DefSpeed 3, 8: 85 to 92 v Gen1), XR.SpeedWant 1.3 (82), RX.SpeedWant 1.5 (62 v G16). Good v Gen1 only: XR.PlanAhead 6 and WAngle 8 (98, but 76 to 79 v S9, was 90).
## Generation 17 (19:55 UTC)
G16 + fresh-rx-g16 (RX, default missile defence) + rr-g17 (RR, TRR) + xx-b3 (XX, TXX) + XR.Radius.FightOnSam 0, T layers keep G16's numbers. V G16 55.3 ±3.4 of 720 (54/59/84/21), 3:2; 2v2 50.8 ±1.2 of 240; 4v4 50.0 ±3.5 of 80;
v Gen1 97.9 ±1.4 of 480, 16:1; itself 6 collisions, 2 into the ground in 600; XR v S6 53.3 ±9.0, v G15 66.7 ±7.2 (120 each).
With DodgeEarly at least 0.08 everywhere: v G16 48.9 ±3.2 of 720, 2v2 37.5 ±5.8, 4v4 43.8 ±10.6, 12 collisions in 600: dropped.
Official G16 v G15 (missiles): 64.2 ±1.7 of 3,000, 5:3; v Gen1 98.0 ±0.8 of 1,200.
### The same RX pass numbers on G17 (helper bots-evolve-rx): tuned/G17-rxpass.txt
G17 + the 16 pass.axes numbers above, except ShotRoll 2.47 (G16's; the evolved 1.75 gave 87.2 but 35 collisions in 600). DodgeEarly, flares and missile defence are G17's, untouched. V G17's radius jet, 600 each:
- 5,285,000 (picked here, best of 5): G17 79.3 ±3.3, this 85.8 ±2.7; collisions 6 and 9. New seeds 5,290,000: **77.5 ±3.3 and 81.3 ±3.1**, collisions 16 and 11. Both together (1,200): 78.4 and 83.6.
- 300 each, G17 then this: Gen1 96.0 / 99.3, G16 80.7 / 85.3, S9 94.7 / 96.3, S6 96.0 / 96.3, P3 95.3 / 94.7. No ground losses.
- Not flown: teams (their T layers don't see RX), the game's own two-missile flare test (no flare or missile defence number changed).
- The floor of 0.08 on DodgeEarly, for the record: on G17's rate jet it costs 79.3 to 75.0 and gives more collisions (6 to 15). G16-rxpass.txt, which has it, is overtaken.
### XR pass.axes on G17 (helper bots-evolve-rx): tuned/G17-pass.txt = G17-rxpass + XR from pass.axes (20 min, step 0.14, foes G17, G17-rxpass, S9, S6) + XR.DefAngle 3 (maneuvers' cure)
Fresh fights, G17's radius jet then this one: v G17's rate jet **17.8 ±3.0 and 31.5 ±3.8** of 600 (30.3 before DefAngle), collisions 21 and 3; v G17-rxpass's 15.7 ±2.9 and 20.5 ±3.2 of 600 (before DefAngle).
300 each: v Gen1 96.3 / 98.7 (93.0 before DefAngle), G16 25.0 / 36.7, S9 87.3 / 89.7; 200: S6 52.0 / 54.5 (before DefAngle). Ground losses 1 in 300 and 1 in 600, G17 none.
Against itself before DefAngle: rate jet 77.7 ±3.2 of 600, 4 collisions, 1 ground loss. About a third of the radius jet's losses are missiles, and it gets no kill by missile itself.
DefAngle 3 in RX on top of G17-rxpass: v G17 79.5 (81.3 without, same 600), v Gen1 99.7 (99.3): not taken there.
- **XR for generation 17: tuned/newguns-xr1.txt** = G17 with 35 of XR's plan numbers evolved (plan.axes, one phase of 20 min from G16, foes G16 twice, S9, S6, itself); G17's own kept in teams under TXR (2v2 v G17 identical,
  80 matches). V G17's rate jet, block 4,060,000, 600 fights: 39.3 ±4.1, G17's own 21.7 ±3.2; offensive:defensive 1:0; ground losses 1; mid-airs 4 (G17's 9). Against its own rate jet 42.0 ±4.7 of 400, mid-airs 3, ground 0.
  Then this and G17's own, 300 fights each unless named: G16 49.0 / 26.3 (block 4,061,000), S6 65.5 / 53.0 (200, 4,062,000), and on block 4,074,000 S9 85.5 / 88.5 (600), S10 75.0 / 87.3, G11 75.0 / 73.0, G13n 48.3 / 52.3,
  G14 60.3 / 61.7, G15 60.3 / 61.3, P3 74.0 / 72.7, Gen1 96.3 / 92.3. Open under rule 2: S10, 12 points down (G13n, 4 down, is within the noise). Half its fights v S6 still end by SAM.

## The same on generation 17: `tuned/G17-close.txt` (beat-mixed)
V G17, fresh fights (block 6,340,000): **62.1 ±2.7 of 900** (RR 47.7 ±5.7, XX 63.3 ±5.5, RX 79.3 ±6.5, XR 71.3 ±7.3), 2:2. RR gains nothing, so the file leaves RR as in G17 (that run still had it there too).
As filed: v Gen1 97.6 ±1.5 of 450; itself 600 fights: 16 collisions, 4 ground losses a side, XR 30 ±9 (G17: 14 to 21); 2v2 v G17 57.0 ±6.9 of 100.
G17 in brackets, same fights: RX v G17 82.0 (80.0) of 150, so all of the gain is XR and XX; XR v S6 52.5 ±11 (45.0) of 80; XR v G15 86.7 ±6 (65.0) of 120. Not run: 4v4 and the game's two-missile test (RX.Rate.Pre* changed).

**The radius jet's pass again, from there: `tuned/G17-close2.txt`** (one 9 minute run of pass.axes, foes G17-close twice and S9; only XR's numbers differ from G17-close: aims harder and earlier, PlanShot 8.9 to 24, WGun 11.8 to 16.7).
XR v G17-close's rate jet, fresh (6,350,000): **46.8 ±4.0 of 600** (29.0 ±3.8 before), so the mixed pairing is nearly even. In brackets G17-close on the same fights: v G17 82.7 (70.7), v G15 83.3 (83.3), v S9 94.0 (94.0), v Gen1 96.7 (92.7),
150 each, about ±6. **Cost: v S6 38.8 (51.3) of 80 and 45.6 ±8.4 (52.5 ±7.8) of 160**, about 9 lower over both. Itself in XR (200): 44.5 ±6.8, 3 collisions, no ground losses.
All four pairings v G17 61.0 ±3.1 of 600.
From G17-close2: plan.axes on XR, 8 minutes, step 0.1: **no** ([48, 48, 92] to [51, 47, 86], dropped). maneuvers' DefAngle 3 in XR on top (6,360,000): v Gen1 99.0 ±1.4 (96.5 ±2.5) of 200, v G17-close2 41.7 ±5.3 (45.7 ±5.3) of 300, v S6 42.5 (42.5) of 80:
helps v Gen1, the rest within the noise.
**Take: `tuned/G17-close3.txt`** = G17-close2 with maneuvers' DefAngle 3 in RX and XR. V G17 (6,390,000) **62.2 ±2.5 of 900** (RR 50.0, XX 61.0 ±5.5, RX 77.3 ±6.7, XR 74.0 ±7.0); v Gen1 **99.1 ±0.6 of 900** (RX 99.3, XR 98.0);
itself 600 fights: 10 collisions, 2 ground losses a side, **RX 53 to XR 47 ±10: the two jets even**; XR v S6 50.0 ±8.7 of 120; 2v2 v G17 57.5 ±6.9 of 120; 4v4 45.0 ±8.6 of 60, then 58.8 ±6.5 of 240.
Its missile numbers evolved once more (close.axes, 8 minutes, `G17-close2-arms.txt`): v G17-close2's rate jet 49.5 (44.7) and 50.7 (48.0) of 600 each, ±4, v S6 38.8 (47.5) of 80: not proven, left out.
XR's pass.axes once more from G17-close3 (7 minutes, ARENA_POS=0.3, `G17-close4.txt`): v close3's rate jet 50.4 ±2.9 (47.5 ±2.9) of 1,200, v S6 40.0 (48.3) of 120, Gen1 and S9 level: +2.9 with a doubtful S6, **not proven, left out**.

## Generation 16: a missile a second before the pass, and the flares that answer it (beat-mixed)

**Take: `tuned/G16-close.txt` with this branch's P12.** V G16 on fresh fights (block 6,330,000): **64.0 ±2.8 of 900** (RR 51.0 ±5.7, XX 59.3 ±5.6, RX 87.3 ±5.3, XR 76.0 ±6.9), 3:3 of the time within 3 km.
V G15 71.0 ±5.1 of 300, v S9 92.3 ±3.3 of 300, v Gen1 98.0 ±1.3 of 450 (RX 90.7 ±6.6), 2v2 v G16 61.7 ±5.9 of 120. Against itself (450 fights): 10 collisions, 1 ground loss a side, XR 37 ±11.

- A missile fired nose to nose at 600 to 800 m arrives in about a second and killed in about half the passes. G16 fires far out (2,500 m), where it is flared off, or in XR not at all v its own rate jet
  (LooseLock 73.6). XR v G16 by FireFar with LooseLock 20 (300 fights each): 600 m 67.7, 800 m 69.3, 1,000 m 55.0, 1,300 m 37.3, G16's own 22.7.
- Firing only from there cost the late fights v S6 (22.5 of 80), so it is a rule beside the others: `PointBlank` (m; 0 = off), `PointLock`.
- **It has an answer:** flares before it is fired, on the lock bar and the distance (`PreLock` 20, `PreRange` 1,500 m, `PreKeep` 10 pairs burning). The radius jet's missile kills v the rate jet went from 96 to 12 in 200 fights.
  With 6 pairs 62, so it takes a lot of them. Range (1,200 to 2,000) hardly matters. With both sides doing both, XR falls back to 24 to 37 of 100, the gun fight there was before.
- In RR it gives nothing (51.0), and keeping the far missiles is right there. XX also takes LooseLock 73.6 and InFlight 1.12.
- `SamFight=0` (now `FightOnSam=0`, evolve-xr's, the same rule): FightOn is for the enemy's missiles, every SAM gets a break. XR v S6: 30.8 to 47.5 and 28.3 to 47.5 of 120 each, nothing changed v G16. Keeping fast among the SAMs: no gain, dropped.
- V older ones (50 fights a line, G16 in brackets): XR v P3 74 (78), v S6 54 (52); RX v P3 92 (84), v S6 92 (90). All within the noise.
- Not tried: 4v4, the T layers, and Michael's view: before the answer, a head-on missile from 750 m was a coin toss, and a player who doesn't flare early meets it that way.

On G15, for the record: 82 numbers screened (16,608 fights) and two 12 minute evolutions of the 18 that mattered most (`sens-xr.axes`): no gain in XR.
## Generation 18 (20:52 UTC)
G17 + PointBlank 750 and PreLock 20 / PreRange 1,500 / PreKeep 10 (all but RR) + XR pass (G17-close2) + rr-g18 + RX G17-rxpass + DefAngle 3 (RX, XR) + R1's TRR. V G17 62.8 ±2.3 of 1,200 (61/52/82/70), 2:2; 2v2 57.7 ±5.9 of 300;
4v4 53.8 ±7.4 of 160; itself 16 collisions, 12 jets into the ground, in 900. V every earlier one (210 each): Gen1 99.0, P3 94.8, S3 92.4, S4 99.5, S5 91.9, S6 90.0, S7 94.8, S8 99.0, S9 91.4, S10 81.9, G11 85.2, G12 87.6, G13n 80.0,
G14 73.3, G15 72.9, G16 67.1, G17 58.1.
No head-on gun (BotNoHeadOn) on G18, 210 each, v G18 / G17 / G15 / S9 / Gen1: off 50 / 63 / 74 / 97 / 100; 40 deg 23 / 33 / 47 / 75 / 100; 60 deg 22 / 32 / 47 / 70 / 99.
Gun kills v itself, 120 fights, behind : head on : side, off then 60 deg: RR 3:44:7, 28:0:15; XX 1:26:1, 13:0:5; RX 0:48:2, 2:0:3; XR 0:24:3, 7:0:1. Inside 3 km a fight: 58, 42, 32, 33 s; 195, 110, 116, 109 s.
### Round 2 on G18 (helper bots-evolve-rx): the close missile and its counter, four numbers by hand
- weigh.axes in RX (18 numbers: what the look ahead weighs, and how much more when winning or losing; 20 min, step 0.12, MIX): dropped, mean of the 23 foes 86.7 to 84.7. A clear no.
- G18's rate jet v its own radius jet loses mostly to missiles (600, 5,310,000: 126 by gun, 146 by missile), from beat-mixed's missile at 750 m. The counter and the better shot, in <pairing>.<jet>:
  PreKeep 10 to 20 (pairs kept burning before a launch; 25 and up the same as each other), PreRange 1,500 to 2,000, PreLock 20 to 8 (start on the lock an enemy can shoot from), PointLock 20 to 10 (the shot inside 750 m goes at a lock of 10).
  One at a time in RX, 300 each: base 58.7, PreKeep 20 71.3, PointLock 10 65.3, PreRange 2,500 alone 43.3, 1,000 44.7, PreKeep 4 37.0, FightOn 0 57.7, PointBlank 500 58.7, 1,000 59.7. Without PreLock 8 the enemy's lock-10 shot gets through (60.7 to 77.7 with it).
- **tuned/G18-close10.txt** (RX and XR), 600 fresh fights each v G18: RX 54.0 ±4.1 to **86.2 ±2.7**, XR 44.2 ±4.2 to **64.7 ±3.9**; collisions 10 to 3 and 9 to 4. Itself v itself: rate jet 72.5 ±3.5 of 600 (54 for G18), 5 collisions, 0 ground.
- **tuned/G18-close10rr.txt** = that + the same in RR (with PointBlank 750, which RR hadn't): RR v G18 **59.0 ±3.6** of 600; v itself 26 collisions and 10 jets in the ground in 600 (G18 20 and 16). 200 each, G18 then this: S10 79.0 / 78.5, G17 50.0 / 63.5, S9 94.5 / 93.0.
- XX, the same four: 52.0 ±3.6 of 400, not proven, not in the file.
- everyone.py, 35 seeds from 5,330,000, G18-close10 (RX and XR only): worst v P3 to S6 -0.5, -2.9 (S3), 0, -0.9, -0.5; +2 to +4 v G14 to G17; Gen1 100. S3 and S5 in XR looked bad on 35 seeds (43 v 63, 66 v 77), but on 200 fights each 58.0 v 57.0 and 88.5 v 87.0.
- Not flown: teams (T layers), the game's two-missile flare test (nothing about flaring at a missile in the air changed), and the new missile rule of PR 312, where these four numbers must be found again.
- **XR on generation 18: tuned/newguns-xr3.txt, better v the newest, fails rule 2 (not a candidate as it stands).** G18 with XR's plan.axes evolved from G18 (20 min, pool MIX); G18's own kept under TXR (2v2 v G18 50.0 ±0.0 of 60).
  V G18's rate jet, block 4,100,000, 600 fights: 56.3 ±4.0, G18's own 46.5 ±4.0; ground losses 0:0; mid-airs 6 (G18's 11); offensive:defensive 1:0. Against its own rate jet 63.5 ±6.8 of 200, mid-airs 4 (2 per 100), ground 0:0.
  V all 17 earlier ones (100 each, blocks 4,110,000 up) the mean is level, 85.0 / 85.2. Drops beyond 3 flown again, 400 fights each, this / G18: P3 59.3 / 66.8 (jets into the ground 11 / 3), S5 78.8 / 85.5, G11 91.0 / 93.3,
  G12 92.8 / 94.3, G15 76.0 / 75.3, S9 92.8 / 95.3 (blocks 4,130,000 and 4,132,000). So P3 and S5 are 7 down, over the 3 allowed. The gun kills are still head on: 58 of 67, 1 from behind (200 fights, seeds 62,000).
  The same evolution from newguns-xr1's lines on G18 (dropped, file not kept): 57.3 ±4.0 v G18, but mean 82.7 v the earlier ones. Flown before the 21:52 fair play limits, so not yet measured with them.
## Maneuvers, the same on G17: tuned/G17-nose.txt (RX.DefAngle 3, was 1.17; XR.DefAngle 3, was 1.62)
DefAngle: how much the noses count while losing. On G17 it does the job in both seats; SpeedWant 1.25 does not carry over to G17's RX (73 v G17, was 82). Fresh seeds, G17 then G17-nose, wins of 100:
| v | fights each | rate jet | radius jet | seeds |
|---|---|---|---|---|
| Gen1 | 600 | 96.3 ±1.5 / 98.7 ±0.9 | 95.0 ±1.8 / 98.3 ±1.0 | 3,700,000 |
| G17 | 600 | 79.5 ±3.1 / 79.3 ±3.3 | 20.5 (the other seat's 79.5) / 19.2 ±3.2 | 3,710,000 |
| S9 | 200 | 94.0 / 94.0 | 85.5 / 87.5 | 3,720,000 |
| S6 | 200 | 92.0 / 92.0 | 55.0 / 52.0 | 3,720,000 |
| G15 | 200 | 88.0 / 90.0 | 57.0 / 52.5 | 3,720,000 |
| G16 | 200 | 69.5 / 79.0 | 17.0 / 24.0 | 3,720,000 |

Losses to Gen1's gun: 15 to 4 and 17 to 2 of 600. Margins at 200 are 3 to 7, so S9, S6 and G15 are level. TXR.DefAngle holds G17's 1.62, so teams fly as before. It does nothing for the 80:20 between the jets.
G16-fast v itself, rate v radius: 5 collisions, 0 ground losses in 400.

## The first pass from the other side: an answer to a gun head on that isn't one (beat-mixed, round 2)

**The radius jet has one: go wide.** `PassAngle` 60, `PassFrom` 3,500, `PassTo` 1,000 (maneuvers' code): whenever the two close nose to nose between 3,500 and 1,000 m it holds the enemy 60 deg off its nose, level, then turns in behind it.
On H0 (no head-on gun shots), radius jet v the rate jet, on this branch's P12, 100 fights a line, without the offset in brackets:
v G18 **88.0 ±6.6** (8.0), v G17 68.0 (41.0), v G16 71.0 (37.0), v G15 51.0 (54.0), v S9 39.0 (51.0), v Gen1 97.0 (92.0), v S6 25 (35) of 40. Behind the enemy 30% of the time inside 3 km, 9% in front;
**gun kills v G18 in 80 fights: 62 from behind, 8 from the side, none head on.** In G18 itself, still free to shoot head on: 80.0 ±6.7 v G18 (50.7) of 150. File `tuned/H0-wide.txt`.
- The shape matters: 120 fights each v G18: from 3,500 to 1,000 m 85.8, from 4,500 or 6,000 77.5, from 2,500 61.7, from 1,800 5.0; to 700 or 500 m 75.0; 45 deg 47.5; tilted up or down (from 2,500) 41 and 31, level 62.
- Weaker v S9 and S6, so it is an answer to the newest rate jets rather than to everyone yet.
- The other pairings with the same offset v G18, 120 each (without): RR 30.8, from 4,500 m 37.5 (20.0); RX 15.0 to 19.2 (6.7); XX 5 to 9 (23.3), worse.
- A fault in H0: BotNoHeadOn silenced the trigger only. The look ahead still paid for its own head-on gun, and the last aiming still flew down the enemy's. Fixed (nothing changes with BotNoHeadOn 0). That alone: 21.7 ±4.1 to 19.0 ±4.4 v G18
  of 300, and XR 24 to 4: it was living on missiles flown straight in.
- No gain v G18 on H0, 240 fights each (24.2 without): WThreat x3, x8, x20 (19.6, 22.5, 11.3); a full pull off the line from 300 to 1,400 m (14.6 to 19.2, dropped); 2 to 4 missiles close in (17.5 to 21.3); offsets of 15 to 40 deg (10.4 to 20.4).
### RX on the new rules (helper bots-evolve-rx), before the thrust cut
- On N0 (10 hits, new missiles and flares), RX v N0, 300 each: PointBlank 500 35.7, 750 48.3, 1,200 64.0, 1,800 55.7; PointLock 20 33.0; PreKeep, PreRange, PreLock, FlareMargin nothing. V a radius jet that fires from 1,000 to 1,400 m too, 1,200 keeps 50 to 59.
- missiles.axes in RX from there (20 min, MIX, the score with head-on kills at 0.3: since withdrawn; tuned/N0-rxmis.txt). On 25 hits its missile numbers in L2's RX are worse everywhere, 200 each, L2 then L2 with them: v L2 42.5 / 29.5, N0 71.5 / 63.0,
  G18 77.5 / 64.0, S9 79.8 / 61.5. A clear no. The whole N0-rxmis wins 1.5 v L2.
- Two rate jets into the ground, L2 against itself, jets of each side lost to it in 300 RR fights: 7:7. GroundLead 1.4 8:8, 1.8 7:7; GroundMiss 80 6:6, 120 5:5; PlanFloor 150 6:6, 300 4:4; DarkMost 0.4 7:7. Wider margins hardly help; the cause is not found.

**Trained from there against MIX: `tuned/H1-wide.txt`** (wide.axes, 12.5 minutes; only XR's numbers differ from H0; PassAngle 55, from 2,850 to 720 m). Radius jet, fresh seeds: v G18 **92.7 ±3.0 of 300** (block 6,621,000), v Gen1 100 of 120, v S9 54.2 ±8.5 of 120, v S6 40 of 40.
100 fights v G18: 71 gun kills from behind, 21 from the side, 0 head on; offensive 36% of the time inside 3 km, defensive 6%. V S9: 32 behind, 23 side, 0 head on; 164 s a fight inside 3 km.
Radius jet's wins of 100 v every generation's rate jet, 80 fights each (about ±10), H1-wide / H0-wide / H0 (with the planning fix):
G18 95/81/3, G17 90/74/28, G16 91/76/35, G15 81/53/44, G14 85/66/59, G13n 69/59/68, G12 83/51/51, G11 79/53/61, S10 75/69/83, S9 61/40/54, S8 74/74/83, S7 90/70/76, S6 38/41/46, S5 74/83/86, S4 100/100/100, S3 48/34/11, P3 56/61/58, Gen1 98/98/88.
The same XR numbers in G18, head-on shots allowed (`tuned/G18-wide.txt`): v G18 93.7 ±3.0 (46.3 ±5.7 without) of 300, but **v S9 62.5 ±7.9 (96.7 ±3.2) of 120**: too much lost to an old one to go into the G line as it is.

## Generation 19, radius jet v rate jet from L2 (beat-mixed; 25 hits, new missiles)
**L2's hole v S9 was the close missile fired from behind.** L2 gets behind S9 as it does behind the others, but PointBlank (1,250 m) had no word on direction, so all four missiles went at a lock of 13 to 26 in the first 15 s, and the fight became a long turning one S9 wins.
`PointNose` (deg, 180 = as before): the close missile only while their nose is this near us. XR.Radius.PointNose 45, 80 fights each (L2 in brackets): v S9 **61.3 ±11.9 (35.0 ±10.2)**, v G15 70.0 (72.5), v N0 93.8 (93.8). File `tuned/L2-nose.txt`.
With it: LooseLock 110 the same (62.5), 50 worse (45.6), Reserve 4 with FireLock 100 worse (50.0, and G15 50.0). In the other pairings it makes no difference beyond noise (v S9, G15, N0: RR +1 +4 +3, XX -4 -3 -1, RX 0 +3 +1).
Going wide itself on these rules (PassAngle 55 in L2, 0 in brackets), same fights: v N0 93.8 (28.1), v L2 55.0 (23.1), v G18 87.5 (60.0), v G15 72.5 (48.1), v S9 35.0 (83.1).
### RX with 20% less thrust (helper bots-evolve-rx): tuned/L2-rxenergy.txt closes the hole v the new radius jet
energy.axes (18 numbers: what speed and energy are worth, minding a lock, looking ahead, PointBlank, FightOn), 20 min from L2 with FightOn 1 and WLocked 3, step 0.12, MIX + N0 x2 + L2 x3, plain wins. League: mean of 28 foes 71 to 85.
- 600 fresh fights each (5,440,000): v M1's radius jet L2 19.2 ±3.5, M1 22.8 ±3.4, **this 62.9 ±3.8**; v L2's 26.5, 23.0, **80.2 ±3.1**.
- **How it wins: it stays fast and outlasts.** V L2's radius jet 283 of that jet's 481 losses are to the SAM sites, 124 by gun, 73 by missile; v M1's 178 SAM, 129 gun, 70 missile. Its own losses to M1 are mostly missiles (162) and SAMs (59). Offensive 1%, defensive 24 to 27% of the time inside 3 km.
  `style`, this set in every seat (80 fights): 1v1 rate jet 77.5 ±9.2, 72 of 80 fights last over 60 s; gun kills behind:head on:side 4:0:10. 2v2 (team layers L2's) 67.5 ±10.3.
- What it gives back, 200 each, M1 then this: Gen1 96.0 / 89.3, G18 77.0 / 67.5, N0 70.5 / 66.5.
- Single changes from it (120 each v M1, G18, Gen1; mean 79.4): PointBlank 1,100 79.4, 1,250 76.6; WThreat 3 71.5; WLocked 1 75.5; PlanFade 4.5 70.5; DefSpeed 2 79.0; WSpeed 2.5 73.7; SpeedWant 1.1 66.2 (v M1 27.5: speed is what does it);
  BurnBelow 1.1 70.2; LagTime 0.8 71.6; FightOn 0.8 78.6; the old early flares 67.8. None better.
- By hand on L2 before it (150 each v L2, N0; base 48.0): FightOn 1 52.3, WLocked 4 51.6; PointBlank 900 42.3, 1,600 37.7, 2,200 40.3; the rest 41 to 49.
### RX against M3 and the harder radius jet (helper bots-evolve-rx): tuned/M3-rxenergy.txt
M3 with L2-rxenergy's RX. pass.axes after it (25 min, 17 rounds, MIX + M1 x4 + L2-nose x2) gave tuned/L2-rxpass.txt, no better overall.
- 400 fresh fights each (5,465,000), M3 / energy / energy then pass: v M3's radius jet 54.1 / **67.5 ±4.9** / 77.3; v L2-xr's 46.4 / **72.8 ±5.0** / 62.8. V 18 older (100 each, mean): 88.9 / 89.7 / 89.3. Under M3 by more than 3: S8 98.0 / 81.0,
  S9 97.0 / 91.5, S10 99.5 / 94.0, G11 97.0 / 85.0, G12 97.5 / 90.0, G13n 91.5 / 87.0, G15 83.0 / 79.0, G16 92.0 / 87.5; over: Gen1, P3, S3, S4, S6 (+8 to +19), N0 52.0 / 65.0. +-6 to 9 each.
- `style`, 100 fights, M3 / this: **2v2 rate jets 36.0 / 54.0 ±9.8** (goal 50), 1v1 52.0 / 60.0 ±9.6. In 1v1 86 of 100 fights last over 60 s, and most of the enemy's losses are to the SAM sites (146 of 270 v M3).
- M3's way in (PassAngle 30, PassMin 25) on top of it: 77.0 to 70.6 over M3, L2-xr, S8, G11, N0. Not for this set.
- **Trap in mix.py**: a source without Pass* numbers leaves BASE's in place, so M3 + this RX first flew with PassAngle 30 (59.0 instead of 68.5). RX.PassAngle and PassMin are set to 0 in the file.

**Trap: an 18 minute run (L2-nose, wide-finish.axes, old thrust) thrown away.** The axis file searched WRange on a log scale, L2's XR.WRange is -0.087, and the log of a negative number made it nan in every candidate. The run's own score still rose (59 to 70) and it beat L2 96 of 100 and N0 98, but fell to 53.5 v S9 and 71 v G15 (100 fights each, new thrust). Fixed: WRange is linear in wide-finish.axes, and Tune.cs starts a value at or under 0 from the axis' low end. Check a result file for nan before believing it.
**20% less rate jet thrust, XR, 100 fights each (seed 6,730,000), N0 / L2-nose:** v L2 35.0 / 82.0, v N0 46.0 / 93.0, v G18 62.0 / 94.0, v G15 85.0 / 92.5, v S9 97.0 / 85.0. The S9 hole is mostly gone there.

**L2-xr (radius jet v rate jet): L2-nose + 15 minutes of wide-finish.axes, 20% less thrust, pool MIX, N0 twice, S9.** Kept. Fresh fights, 80 a foe, mean over all 18 generations, N0 / L2-nose / L2-xr: 83.4 / 93.7 / **96.8** (S3 20 / 80 / 94, S6 54 / 91 / 99, S5 66 / 98 / 99, G18 76 / 94 / 99). Against itself 3 mid-airs and no ground in 100 fights.
Fails the rule of at most 3 under N0 v S9: 86.1 ±3.4 v N0's 96.8 ±1.7 (400 each); G12 passes, 95.9 v 97.9.
**Beside bots-evolve-xr (the one taken):** M1's rate jet wins 40.5 ±4.8 of 400 v bots-evolve-xr but only 21.9 ±4.2 v L2-xr. V old rate jets (100 each; S9 200), bots-evolve-xr / L2-xr: G18 98 / 96, G17 98 / 99, G15 91 / 90, S9 88 / 86, S6 93 / 97, S3 84 / 94.
**Which rate jets do best v these two radius jets** (80 each, bots-evolve-xr / L2-xr): M1 44 / 18, S9 16 / 12, L2-nose 15 / 6, S3 10 / 11, G15 8 / 5, G18 5 / 5, S6 5 / 3, N0 3 / 6. So G15's and N0's rate jets are nothing to copy here.

## Generation 19, rate jet v the new radius jets (beat-mixed)
**Why M1's rate jet loses to L2-xr (traces, 4 fights):** the radius jet turns wide at 2,000 m, the rate jet chases it across the turn, gets about 2 s of shots while closing at 200 m/s and more, flies past, and has the radius jet behind it 5 s later.
**Going wide itself: M1 + RX.PassAngle 55, PassFrom 2,850, PassTo 720 (tuned/M1-rxwide.txt).** 400 fresh fights each: v L2-xr **67.0 ±4.7 (M1 21.9 ±4.2)**, v bots-evolve-xr **51.4 ±4.7 (M1 40.5 ±4.8)**. PassAngle 30 or 75 about the same. By hand on M1, 120 each v L2-xr, no help: LagTime 0.6 or 2.5, SpeedWant 1; SpeedWant 1.6 35 there but 25 v bots-evolve-xr.
**PassMin (wide only v the wide) does not help M1's rate jet,** 60 each, v L2-xr / bots-evolve-xr / G18 / G15 / S9 / N0: M3 43 55 58 82 97 53 (mean 65); M1-rxwide always wide 60 55 65 77 70 95 (**70**); with PassMin 25 40 30 83 67 80 80 (63); PassMin 12 30 28 82 60 83 82 (61).

- **RR for generation 19: tuned/newguns-rr2.txt** = M1 + 40 minutes of RR from L2 (missiles, plan with the ground watch's numbers, pass; pool MIX, N0 twice), team layers pinned to M1's (2v2 v M1 50.0 ±0.0 of 40, all four pairings and RR alone;
  the other 1v1 pairings identical). New in P12: **GroundSpare**: the ground watch pulls out with the limiter off, counts only on the limited pull, and only above GroundSpareSpeed (0.42) x best turn speed: with it off at any speed jets hung at 0.25 to 0.35 just over
  the ground, stalled and fell in (20 to 40 of 600). By itself, v L2, 1,400 fights: 56.5 ±2.0, jets into the ground 3:18 (seeds 67,000).
  On the settled rules, 600 fresh fights each (blocks 4,140,000 to 4,142,000): v M1 67.8 ±3.7 (ground 1:7), v N0 69.3 ±3.8 (M1 49.6 ±3.5), v G18 81.6 ±3.2. Against itself, 400: 12 collisions, 2 jets into the ground.
  Offensive:defensive 12:3 (% of the time within 3 km) v M1, gun kills behind 35, head on 2, side 13 (120 fights). V every earlier one, 120 each, this / N0: Gen1 99.6 / 99.2, P3 98 / 93, S3 98 / 92, S4 97 / 92, S5 93 / 83, S6 93 / 87, S7 99.6 / 99.2, S8 100 / 100, S9 98 / 98,
  S10 98 / 94, G11 98 / 90, G12 98 / 95, G13n 94 / 83, G14 87 / 81, G15 90 / 81, G16 87 / 79, G17 83 / 66: none under N0.
### RX for C1 (helper bots-evolve-rx): tuned/C1-rxplan.txt, plan.axes on top of the energy set
plan.axes (35 numbers), 31 min from M3-rxenergy, step 0.1, MIX + M3 x3 + L2-xr x4, plain wins; 25 rounds, still climbing (77 to 91 in training) when it stopped. C1-rxplan = C1 with that RX, PassAngle and PassMin 0; checked fight for fight against M3-rxplan.
- 100 fresh fights each (5,510,000), C1's rate jet / this: Gen1 93 / 100, P3 71 / 97, S3 68 / 91.5, S4 99 / 96, S5 94 / 100, S6 87 / 99, S7 97 / 99, S8 100 / 98, S9 97 / 97.5, S10 98 / 100, G11 96 / 97, G12 100 / 93, G13n 99.5 / 94,
  G14 73.5 / 80, G15 70 / 80, G16 84 / 98, G17 82.5 / 95, G18 58 / 71, N0 42 / 59, L2-xr 85 / 99, M5 91 / 98. **Mean 85.0 / 92.5.** Only G12 and G13n fall by more than 3.
- 200 each: v C1's radius jet 46.8 / 44.5 ±7 (level), v M3's 85.5 / 93.0 ±3.7. Now by its own weapons: v M3 115 by gun, 59 by missile, 11 by SAM (the energy set: 41, 27, 72). `style` 1v1, C1 / this: 46 / 44 of 100; 74 of 100 fights end within 15 s of the pass, by close missiles.
- Collisions 0 and ground 1 in those 400.
- **2v2: RX doesn't reach it** (C1's T layers hold everything: 38.0 with either RX). My "54 in 2v2" for M3-rxenergy was not the energy set: M3's RX.PassAngle 30 leaked into 2v2 where TRX.PassMin is 0, so always wide. M3 39.0 ±6.8 of 200, M3 with RX.PassAngle 0 60.0, M3-rxenergy 60.0.
  C1 has it written in (TRX.PassAngle 30, PassMin 0): TRX.PassAngle 0 takes the rate pair from 38 to 60.0 ±7.8 of 150, TRX.PassMin 25 to 42.7 ±7.9. As a team it is no stronger: 44.8 ±6.1 of 200 v C1, v G18 58.0 ±6.9 (55.0 without). Not in the file.
- **tuned/C1-rxplan1250.txt** = the same with RX.Rate.PointBlank 1,250 (was 964): v C1's radius jet, 600 fresh fights each (5,550,000), 49.2 ±4.2 to **61.3 ±3.8** (1,100: 54.3); 100 each v M3, L2-xr, S9, G15, S6, G13n, Gen1: mean 93.9 to 91.3 (L2-xr 92 to 100; S9 97 to 91, S6 100 to 95, G13n 93 to 86).
  A trade: better v the newest, a little worse v the old. 150 each, nothing or worse from C1-rxplan: the old early flares, FlareFirst 4, WLocked 5, InFlight 3, Reserve 0, FireLock 20; PointBlank 800 48.9 and 1,500 61.1 where base 58.9 and 1,250 65.3 (mean v C1, N0, G18).
- plan.axes again from C1-rxplan1250 (29 min, 22 rounds, MIX + C1 x5 + N0 x2 + L2-xr): a no. V C1 400 each: C1-rxplan 50.0, 1250 62.4, this 60.5 ±5 (57 of its 242 wins by the SAM sites); over the 15 foes Gen1 to G15, 100 each, mean 95.1 / 91.6 / 90.4. Dropped.

**M3-rx: M3-rxwide + 18 minutes of rx-wide.axes** (pool MIX, bots-evolve-xr x3, L2-xr x4). 200 fresh fights each, M3 / M3-rxwide / M3-rx: v L2-xr 38 / 63 / **85**, v bots-evolve-xr 58 / 53 / **73**.
Beside M5's rate jet, 120 each, M5 / M3-rx: L2-xr 87 / 77, bots-evolve-xr 88 / 75, N0 48 / **94**, G18 63 / **77**, S3 76 / **98**. Over all 18 generations (60 each) M5 is better: 87.4 v 79.0; M3-rx is weak v G11 to G13n and S9, S10 (58 to 65, M5 95 to 98). Against itself: no mid-airs, no ground in 200.
**Putting groups of M3-rx's RX numbers into M5's: a clear no.** 80 each, sum over N0, G18, S3, G13n, S9, L2-xr: M5 468, all of M3-rx 490, only missiles 470, plan 446, steering 440, weights 234, pass 118. M5 goes straight at those who come straight, M3-rx always wide; the numbers belong together.

**M5-rx: M5's rate jet, 18 minutes of wide-answer.axes, holes weighted (MIX, N0 x4, G18 x3, S3 x2, P3, L2-xr x4).** 200 each, M5 / M5-rx: N0 46 / 62, G18 60 / 73, S3 67 / 73, but L2-xr 87 / 72, bots-evolve-xr 85 / 75; all 18 generations (80 each) 87.6 / 89.6.
**M5-half: each RX number halfway between M5 and M5-rx.** 200 each, M5 / C2 / M5-half: C2 41 / 46 / 52, N0 46 / 54 / 52, G18 63 / 65 / 68, L2-xr 87 / 80 / 86, S3 64 / 60 / 64, G15 75 / 82 / 80. All 18 generations (80 each): C2 89.4, M5-half 89.8. So level with C2's rate jet but for L2-xr; no proven gain. Itself v itself: 1 ground, no mid-airs in 200. tuned/C2-half.txt = C2 with this RX, team layers pinned.

## Generation 19, team layers (beat-mixed)
**C2 in 2v2, 400 fresh fights: 58.6 ±4.8 v G18.** By line-up (200 each): two rate jets v two radius jets 48.5 ±6.5 v G18, 42.5 v C2 itself; two radius jets v two rate jets 52.5 v G18.
**Dropping a radius layer (its 1v1 numbers in teams): no.** 120 fights said 62 v 50 for TXR and TXX, 400 fresh ones 59.8 (no TXR), 57.0 (no TXX), 61.6 (neither) v 58.6, and neither v C2 itself 52.0 ±4.3. Dropping TRR or TRX, or only TRX's pass numbers: 42, 47 and 40 v C2 (120 each).

**C2-trx: TRX of C2, 15 minutes of wide-answer.axes evolved in 2v2 (size 2, jets R; C2 x3, G18 x2, G17, N0, L2-xr).** Two rate jets v two radius jets, 200 fresh fights each, C2 / C2-trx: v C2 46.5 / **85.5**, v G18 49.8 / **80.5**; 80 each: G17 45 / 81, G15 81 / 99, S9 51 / 71, N0 56 / 96.
All 2v2 line-ups (300 each): 58.0 ±4.8 v C2, 60.2 ±5.3 v G18. 4v4 v G18, 50 fights: C2 56 ±12, C2-trx 50 ±13, no gain seen.
**Caution 1: it wins by running.** SpeedWant and PassSpeed 1.7: 2% offensive, 27% defensive (C2 7 / 10), median fight 5 minutes instead of 2, 58 enemy and 19 own losses to SAMs in 200.
**Caution 2: two radius jets chasing a runner fly into each other,** C2's in 45 of 200 fights (90 jets), G18's in 65 of 200; when the rate jets don't run it is 1 of 200 or none. Without the fights with a collision and their mirror: 84.2 (C2 45.4) v C2, 72.7 (C2 50.0) v G18, so most of the gain is not that.

**TeamDodgeMiss (m, 0 = off): the last-moment dodge for teammates too.** TeamAvoidMiss flies both jets straight on, and misses two that turn onto one enemy; a longer or wider TeamAvoid still left 10 to 12 jets lost in 60 fights (16 before), TeamDodgeMiss 20 two, 40 and 80 none. With 40 (tuned/C2-apart.txt): none v C2-trx in 220 fights (C2: 90 jets in 200). Costs nothing: 49.8 ±1.3 v C2 in 2v2 (400), 57.2 v G18 (C2 57.5, same 300 seeds), 49.2 ±2.8 v C2 in 4v4 (120).
So C2-trx's gain does not come from the collisions: its two rate jets win 86.0 ±6.9 of 100 v C2-apart's radius jets with no mid-air at all (median fight 9 minutes, 51 of the losses to SAMs). tuned/C2-trx-apart.txt = both.

**The same two on generation 19.** G19 + TeamDodgeMiss 40 (tuned/G19-apart.txt): two radius jets v the running rate pair lose no jet to each other (G19: 50 jets in 80 fights). G19-apart + C2-trx's TRX (tuned/G19-trx.txt), v G19-apart: two rate jets v two radius jets 85.8 ±6.2 of 120 (G19's own TRX 40.8 ±9.5), **but over all 2v2 line-ups 50.0 ±5.7 of 200 and in 4v4 50.0 ±8.6 of 80.** So what it wins as a pure pair it loses in the mixed line-ups. Not a generation as it is; useful in the pool. (C2-trx was 58.0 ±4.8 over all line-ups v C2, but 24 of C2's jets there were lost to each other.)


### RX against generation 19, and the last word of bots-evolve-rx (closed 02:45 UTC 2026-12-31): not for V1
**With the game as it is** (close head-on missile allowed), RX v G19's radius jet: G19's own rate jet 57.3 ±4.1 of 600, C1-rxplan 37.5, **tuned/C1-rxpass2.txt 70.2 ±3.7** (seeds 5,640,000). Mean over Gen1 to G18, 100 each (5,650,000): G19 89.5, C1-rxpass2 89.5; by foe it is down more than 3 v S4 (97 to 83.5), S7, S8, G12 and G18 (74 to 67.5), at ±10 a foe. Made from C1-rxplan with pass-missile.axes (the 16 pass numbers + PointBlank), 28 rounds in 25 min, step 0.12, pool MIX + G19 x3 + C1 x2.
**With the training rule of 02:35 (no missile nose to nose inside 1 NM) the gain is gone**, 200 each (5,670,000), V1's rate jet / C1-rxpass2: v V1's radius jet 53.5 / 56.0 (±7), v G18 48.0 / 38.5, v S9 97.3 / 74.0. V1's wins there are guns; C1-rxpass2 also loses 19 to 27 of 200 to SAM sites. **Do not take it, nor C1-rxplan or C1-rxplan1250: all three were trained with the trick.** Use them at most in the pool with ARENA_TRICKS=1.
Open: V1's rate jet is only level with G18's radius jet (48 ±6.5), with 16 of 200 fights ending in a mid-air collision each.

## Generation 19, fixed 01:18 UTC 2026-12-31 (tuned/G19.txt)
Fresh blocks 12,000,000 to 12,300,000. V G18: 1v1 75.8 ±1.5 of 3,000 (RR 85.1, XX 69.7, RX 67.1, XR 78.4), 2v2 64.4 ±2.9 and 4v4 67.7 ±2.8 of 1,000 each; v Gen1 98.9 ±0.6 of 1,020. Offensive:defensive within 3 km v G18 6:3, 2v2 9:7, 4v4 16:14.
Against itself, 300 fights a row (150 seeds): collisions RR 2, XX 6, RX 1, 2v2 4; into the ground XX 1, the rest 0. Every seat G19, 500 fights: the rate jet wins 44.0 ±4.4 in 2v2 and 53.8 ±4.4 in 1v1.
In the game's code: 400 of 400 fights the same.

## Generation 18 (tuned/G18.txt), for the ladder
V G17: 1v1 62.3 ±1.5 of 3,000, 2v2 59.1, 4v4 53.6, v Gen1 99.5 (old rules).
