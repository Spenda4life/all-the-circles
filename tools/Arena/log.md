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

## Generation 15, base (18:45 UTC)
G14 + G14-xrpass (XR), FightOn 1 in RX and XR, TRR = G13n-shot's RR (teams). V G14 on the gun by distance: 54.5 ±2.3 of 600, 5:5; 2v2 54.3 ±5.3 of 300, 9:8; 4v4 55.5 ±6.4 of 200, 16:14; itself 10 collisions in 480.
On one-bullet-gun: v G14 55.3 ±3.0 of 300 (50/50/60/72), 4:4; v S9 92.9 ±3.3 of 240; v Gen1 99.6 ±0.8 of 240, 13:1; G14 v G13n 67.5 ±6.1 of 240.
My own second start in XX (S9's numbers, next.axes, 17 min) reached 43 mean v G14, G14, S9: below G14's own; stopped.
ARENA_GUN=old now also sets the old tight cone and no auto aim.

## Generation 16 (19:32 UTC)
G15 + N0-4v4 (teams) + rr-g15b (RR) + XX, XR from pass.axes + RX fresh-rx-ra1 + XR.Radius.LooseLock 73.6, InFlight 1.12. V G15 63.7 ±3.0 of 900 (59/63/71/67), 5:3; 2v2 56.0 ±5.2 of 300; 4v4 63.0 ±9.6 of 100;
v Gen1 97.8 ±1.7 of 360, 16:1; itself 8 collisions, 0 ground losses in 600; rate jet's share with itself in the mixed pairings 74.
RX candidates v G15 (150 fights): ra1 74.7, ra3 82.7, rb1 64.0; v G16's XR 77.3 / 74.7 / 68.0; v G13n (60) 90 / 87 / 77; v S6 (30) 90 / 73 / 97. ra1 taken: no weak one among them.
XR v S6's rate jet (80): FireAspect 143: 21; FireFar 5,800: 9; LooseLock 73.6 + InFlight 1.12: 46. Cutting across the circle when stuck behind out of reach (code, dropped): 6 to 17 of 48.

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
## Generation 17 (19:55 UTC)
G16 + fresh-rx-g16 (RX, default missile defence) + rr-g17 (RR, TRR) + xx-b3 (XX, TXX) + XR.Radius.FightOnSam 0, T layers keep G16's numbers. V G16 55.3 ±3.4 of 720 (54/59/84/21), 3:2; 2v2 50.8 ±1.2 of 240; 4v4 50.0 ±3.5 of 80;
v Gen1 97.9 ±1.4 of 480, 16:1; itself 6 collisions, 2 into the ground in 600; XR v S6 53.3 ±9.0, v G15 66.7 ±7.2 (120 each).
With DodgeEarly at least 0.08 everywhere: v G16 48.9 ±3.2 of 720, 2v2 37.5 ±5.8, 4v4 43.8 ±10.6, 12 collisions in 600: dropped.
Official G16 v G15 (missiles): 64.2 ±1.7 of 3,000, 5:3; v Gen1 98.0 ±0.8 of 1,200.

## Generation 18 (20:52 UTC)
G17 + PointBlank 750 and PreLock 20 / PreRange 1,500 / PreKeep 10 (all but RR) + XR pass (G17-close2) + rr-g18 + RX G17-rxpass + DefAngle 3 (RX, XR) + R1's TRR. V G17 62.8 ±2.3 of 1,200 (61/52/82/70), 2:2; 2v2 57.7 ±5.9 of 300;
4v4 53.8 ±7.4 of 160; itself 16 collisions, 12 jets into the ground, in 900. V every earlier one (210 each): Gen1 99.0, P3 94.8, S3 92.4, S4 99.5, S5 91.9, S6 90.0, S7 94.8, S8 99.0, S9 91.4, S10 81.9, G11 85.2, G12 87.6, G13n 80.0,
G14 73.3, G15 72.9, G16 67.1, G17 58.1.
No head-on gun (BotNoHeadOn) on G18, 210 each, v G18 / G17 / G15 / S9 / Gen1: off 50 / 63 / 74 / 97 / 100; 40 deg 23 / 33 / 47 / 75 / 100; 60 deg 22 / 32 / 47 / 70 / 99.
Gun kills v itself, 120 fights, behind : head on : side, off then 60 deg: RR 3:44:7, 28:0:15; XX 1:26:1, 13:0:5; RX 0:48:2, 2:0:3; XR 0:24:3, 7:0:1. Inside 3 km a fight: 58, 42, 32, 33 s; 195, 110, 116, 109 s.

### H line, rate jet v radius jet: no head-on gun, and it wins more (helper bots-fresh-rx, 22:10 UTC)
**tuned/G18-rxh.txt = G18 with new RX lines (tuned/H-rx1.txt: the same on H0).** RX.BotNoHeadOn=60, DodgeMiss 21, DodgeEarly 0.09 (H-rx1's), so it is no chicken. The TRX lines hold G18's values: 2v2 is G18 fight for fight.
- V G18's radius jet, 600 fresh fights (block 5,600,000): **89.2, G18's own rate jet 55.2.** Ground losses 2, collisions 0; 12 lost to SAMs, 48 won by them (counted as wins). Median fight about 210 s.
- How it kills (300 other fights v G18, `advantage`): 85 from behind, 132 from the side, 0 head on; G18's own: 0, 1 and 136. Time offensive:defensive 2:6 %, G18's 0:0; inside 3 km 215 s a fight against 27. So it does not sit on
  the tail: it is chased more than it chases, and shoots as the other one crosses.
- New code, off by default (30 fights each pairing the same as before): PlanNoHeadOn. H0's look ahead still flew for head-on shots the gun would not take; now it counts none of its own there, and doesn't aim there.
  Alone, untuned, it wins no more (9 v G18) but between two H0 it takes the rate jet's gun kills from 3 to 37 of 120.
- Evolved 26 min on the mix of all generations (`breed` with "draw 6"), ARENA_POS 0.3. The board's missile defence numbers for RX were not touched.
- V every earlier generation, this then G18, 120 each (±4 to 8): Gen1 100 100, P3 100 99, S3 98 100, S4 98 97, S5 92 88, S6 95 91, S7 93 95, S8 95 97, S9 93 97, S10 94 96, G11 94 95, G12 94 93, G13n 94 93, G16 92 89, G17 91 89.
  **It fails rule 2 on G14: 76.3 ±4.9 against 93.3 ±2.7 (300 each).** G15 80.7 against 81.7. Those fights drag on: SAMs end 124 of 300 v G14 and 117 v G15.
  S9 is 4 under, inside the noise of 120. Not flown: 4v4, everyone.py's full table, the new missile rule (PR 312).
