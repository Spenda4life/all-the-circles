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
- One-bullet gun, G15: **newguns-rx7** (next.axes 15 min from newguns-rx5, G15's own RX kept in teams under TRX) v G15's radius jet 83.5 ±2.5 of 800 (block 4,040,000), G15's own 35.3 ±3.3. But mid-airs 43 in 800
  (5 for G15), 19 in 600 against itself, 100% of its gun kills head on, and v G13n 73.7 where G15 has 82.3 (300 each): not a clean step. Much of it is not giving way: with RX.DodgeMiss 18 and DodgeEarly 0.1 it falls
  from 79.7 to 61.3 of 300, with 20 / 0.15 to 33.3 (G15's own from 33.0 to 19.7 with 18 / 0.1). A second run at ARENA_POS=0.3 was the weaker one (60 to 68 v G15).
  newguns-rx8 (15 min more with G13n in the pool): wins the G13n side back at the price of the G15 side (league check, 75 fights each, 86 -> 72 v G15, 77 -> 87 v G13n).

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

## Generation 19, fixed 01:18 UTC 2026-12-31 (tuned/G19.txt)
Fresh blocks 12,000,000 to 12,300,000. V G18: 1v1 75.8 ±1.5 of 3,000 (RR 85.1, XX 69.7, RX 67.1, XR 78.4), 2v2 64.4 ±2.9 and 4v4 67.7 ±2.8 of 1,000 each; v Gen1 98.9 ±0.6 of 1,020. Offensive:defensive within 3 km v G18 6:3, 2v2 9:7, 4v4 16:14.
Against itself, 300 fights a row (150 seeds): collisions RR 2, XX 6, RX 1, 2v2 4; into the ground XX 1, the rest 0. Every seat G19, 500 fights: the rate jet wins 44.0 ±4.4 in 2v2 and 53.8 ±4.4 in 1v1.
In the game's code: 400 of 400 fights the same.

## Generation 18 (tuned/G18.txt), for the ladder
V G17: 1v1 62.3 ±1.5 of 3,000, 2v2 59.1, 4v4 53.6, v Gen1 99.5 (old rules).


## Offense: getting behind and staying there (bots-offense, 2026-12-31)
**offense-1 = V1 with RR, XX, RX, XR evolved 44 minutes on the behind-the-enemy sets (perch 2) beside whole fights.** V V1: 54.9 ±3.7 of 600, then 52.3 ±2.7 of 1,200 on a new block (kills from behind 156:100, then 264:236). The second is the one to go by; both together about 53.
V G19 57.8 ±4.5 (V1 51.2 ±4.9), v Gen1 97.9 ±1.3 (V1 97.4), 390 each on the same seeds: the two foes that looked worse at 84 fights are not. Mean over 19 generations 84.2 v 80.2, 84 fights each (results/offense-1-everyone.txt).
**A second phase from it (offense-2-no-gain.txt): nothing.** 50.4 ±4.7 v V1, 50.1 ±4.8 v offense-1, 420 each.
Yo-yos, a bot v itself without any, 780 fights: G19 53.3 ±2.8, offense-1 51.9 ±3.0; on the sets no difference.
Still open: from 3,000 ft XX and RX fly past in 74 to 100% of the sets, trained or not.
## Defence: starts with an enemy already behind (bots-defense, 2026-12-31, hands and 0.25 s delay on)
**New: `Arena perch A B`**: A starts with B 450 to 2,750 m behind it, 10 to 45 deg off its tail, nose on: wins, alive after 15/30/60 s, gets out, gets behind. `perchpaths` + draw/perch_clip.py draw one. ARENA_PERCH=front|behind|mix does the same for vs and tune, ARENA_LONGEST caps a fight while evolving.
**New in P12: `Tail.x`**, a second set of a pairing's numbers, flown only with an enemy on the tail (TailAt, TailOut, TailRange), so defence is evolved without touching the rest.
**Why they defended badly:** PlanEdge -0.64 (RR, RX, XR) switched the look ahead off just when someone was on the tail; the old rules then flew one steady turn. Tail.PlanEdge=-1 alone: RR v V1 12 -> 37.
**tuned/D2.txt = V1 + Tail numbers for RR, RX, XX** (8 minutes of tail.axes each; pool V1 x2, G17, S9, G13n, S6; RX then by hand TailRange 1000, Tail.WLocked 1.5: without them it forgot the missiles and lost whole fights, 62 v 77). XR stays V1's: its evolved defence was no better (58.5 v 61.6).
Enemy behind at the start, fresh block 1,310,000, all 18 generations and V1 behind it, 570 fights a pairing, V1 / D2: RR 59.7 / **74.4**, RX 28.9 / **61.1**, XX 50.2 / **55.1** (+-4). From 450-900 m: 19 / 51, 26 / 66, 33 / 47.
Whole fights: 1v1 mean over Gen1 to G19 (96 a foe) V1 80.8, D2 81.5: level. But P3 lower in RX (84 -> 56 of 32) and XX lower v G17 to G19 (-9 there on 32 a foe; on 140 each v V1, G19, G17: 56, 51, 41 v V1's 50, 45, 43). XX is killed from behind half as often (v V1, G19, G17: 39, 43, 44 -> 20, 18, 16). RR v V1 48.3 +-4.5 of 200. RX v V1 72.5 +-7.6 (V1 itself 75.4).
2v2, 120 each: v V1 50.0, v G18 49.2 (V1 50.0), v G15 60.0 (60.4).
**No gain:** barrel rolls to either side, with the limiter off or at idle, and a spiral down at idle (TailMoves; RR and RX v V1 and G15, 160 each: 32 and 65 without, 36 and 61 with; left in, D2 was evolved with them). Holding the limiter-off break until they are within 800 or 1,200 m: 59 and 63 v 64 (270 each); taken out again. GunsDCone, ScissorRange (old rules): nothing.
Watch: with G17 behind it the RX defence lost 8 of 80 to SAM sites (V1 4): it lives longer, so more fights reach them.

**XR's defence: tuned/D3.txt = D2 + XR.Tail.PlanEdge -1, PlanAhead 3, PlanFade 2, XR.TailRange 1000.** The radius jet v a rate jet behind it dies in the first 5 s or not at all (alive at 15 s = alive at 60 s, and then it is behind them), mostly from 450-900 m, flying the old rules at 4 to 6 g.
Looking 3 s ahead in place of 6.7: alive after 15 s 79.8 -> 87.2 (480 fights, V1, G17, G13n, S9 behind it), again 73.8 -> 82.8 on 720 other seeds, from 450-900 m 59 -> 82. 2 s, other fades, GunWide, WThreat, PlanWary, PlanStep, barrel rolls: no better.
Fresh block 1,320,000, all 18 generations and V1, 570 whole fights: V1 72.7, D3 74.5 (+-4, so within the error); from 450-900 m 64 -> 72. Normal starts, D2 / D3: 1v1 (120 each) v V1 22.5 / 23.3, G19 34.6 / 33.8, G15 76.7 / 79.2, S9 85.8 / 84.2; 2v2 v V1 57.5 / 59.2, G18 50.0 / 48.8, G15 57.9 / 55.4: level.
What XR loses v V1 and G19 is not defence: 67 to 78 of 120 fights go to the rate jet's gun nose to nose, 1 to 4 to a gun from behind. From 1,800 m and more the losses in a perch are missiles (12 to 29 of 100).
RX with PlanAhead 3: worse (57 -> 51 of 160), not taken.

## Offense: getting behind and staying there (bots-offense, 2026-12-31)
**offense-1 = V1 with RR, XX, RX, XR evolved 44 minutes on the behind-the-enemy sets (perch 2) beside whole fights.** V V1: 54.9 ±3.7 of 600, then 52.3 ±2.7 of 1,200 on a new block (kills from behind 156:100, then 264:236). The second is the one to go by; both together about 53.
V G19 57.8 ±4.5 (V1 51.2 ±4.9), v Gen1 97.9 ±1.3 (V1 97.4), 390 each on the same seeds: the two foes that looked worse at 84 fights are not. Mean over 19 generations 84.2 v 80.2, 84 fights each (results/offense-1-everyone.txt).
**A second phase from it (offense-2-no-gain.txt): nothing.** 50.4 ±4.7 v V1, 50.1 ±4.8 v offense-1, 420 each.
Yo-yos, a bot v itself without any, 780 fights: G19 53.3 ±2.8, offense-1 51.9 ±3.0; on the sets no difference.
Still open: from 3,000 ft XX and RX fly past in 74 to 100% of the sets, trained or not.

## The overshoot (bots-offense, 2026-12-31): CloseTime
Why they fly past: from 2,000 and 3,000 ft behind, the attacker keeps its speed (1.1 x best turn speed) while the turning enemy falls to 0.55 x, and comes in at 160 m/s and more. The moves that brake are only looked at above PlanBrake (1.13 to 1.15 in XX and RX), which it never reaches; lowering that alone does nothing.
**CloseTime (off at 0): behind them inside CloseFar and closing faster than (d - CloseAt) / CloseTime: idle and the speed brake whatever the move, down to CloseSlow x best turn speed.** tuned/closure.txt = W0 with 8 / 0.5 in RR, XX, XR and 1.5 / 0.6 in RX; teams pinned at 0 (12 of 12 fights the same; with it on 42.5 ±9 v G19 in 2v2, W0 50).
Sets v W0's defence, 100 each on fresh seeds, W0 / closure, kills: XX 2,000 ft 82 / 100, 3,000 59 / 89 (from behind 3 / 59), 4,500 68 / 65; RX 55 / 95, 33 / 25, 0 / 1; RR 94 / 98, 95 / 100, 79 / 88. XX and RR gain the same way on G19 and S9, less on D2. RX tried against S3: none kills there with or without.
Whole 1v1s: 49.3 ±2.2 of 1,200 v W0, kills from behind 200:202; mean of 19 generations 78.7 (W0) and 78.5 (66 fights each, with 8 / 0.5 in RX too). So no harm and no wins: two equal bots are behind each other 3 to 5% of the time.
Pulling up with it (CloseUp, a high yo-yo) helps XX as much, ruins RX.
Seen on the way: W0's radius jet v radius jet is weak against G14 (14 to 23 of 44), G16, G17 and G19.

## The merge (bots-merge, 2026-12-31): MergePlan.cs
Before the lock-tone rule: V0 in both seats, 194 of 200 rate v radius fights ended by a missile fired nose to nose, 47% before the first pass.
Turns: the radius jet has the smaller circle only below about 170 m/s (30 deg/s on 240 to 270 m); the rate jet turns 30 deg/s on 380 to 410 m at 200 to 220. It came to the pass at 1.7x its best turn speed or more, where its circle is the wider one.
**On V1: tuned/merge-xr3.txt**, 60 fresh fights each, V1 / merge-xr3: V1 14 / **49**, G19 32 / 63, G18 76 / 98, G17 52 / 97, G16 66 / 98, G15 79 / 89, S6 89 / 92 and G13n 96 / 91 (260 each). No gun kill nose to nose by it. 2v2 level.
RX (merge-rx1, as advice): about +1 over nine foes. RR and XX: flying the plan wide of the line hands an equal jet the turning room (17 to 20 of 100).
**On B0 (new missile rule, hands, delay) the first two sets were no better than B0's own XR over nine foes.** Fresh fights, B0's XR / merge-xr5: B0 13.3 / 26.7, V1 90 / 86, G19 88 / 86, G18 96 / 94, G17 99 / 97, G15 89 / 65, G13n 98 / 47, S9 84 / 94, S6 92 / 91. merge-xr4: mean 76.6 v 82.7.
The hole v G15 and G13n is SpeedWant 1.28, BotTightArrive 1.54 and LagTime 0.74, not the plan: those alone on B0 49 and 48 of 100, xr5's Merge lines alone 95 and 94.
Why B0's rate jet still beats it: the radius jet gains position in 97% of the first passes, then sits 850 to 950 m back, 13 to 21 deg off, with the burner's heat full and about 4,000 m less energy, and never gets inside the 600 m gun range. FireLock and LooseLock 36, InFlight 2, PlanTrail 1, LagTime 0: no better.

**tuned/merge-xr6.txt: the plan as advice (MergeSoft 0.7) in place of orders,** evolved 13 minutes on B0 x2, V1, G19, G15, G13n. Fresh, B0's XR / merge-xr6: B0 7.5 / **43.8**, G19 76 / 89, but V1 87 / 72, G18 100 / 87, G17 100 / 77, G13n 100 / 88, S6 91 / 82 (90 fights each, B0 120): it gives up the quick kill of the first pass.
**New: MergeAfter (s after the two first met, 0 = at once): the first pass flown the old way, the plan from the next one on.** 5 to 60 s all give about the same.
**tuned/merge-xr7.txt = B0 + merge-xr6's Merge lines + XR.MergeAfter=30. Taken.** Fresh block 9,301,000 on, B0's XR / merge-xr7, 100 fights each, B0 200:
B0 14.5 / **30.3**, V1 87 / 95, G19 77 / 95, G18 98 / 100, G17 100 / 98, G15 94 / 95, G13n 100 / 99, S9 85 / 94.5, S6 100 / 99. Mean 83.9 / 89.5, worst change -2.
V B0 it meets in one circle twice as often (278 -> 543 passes) and comes out ahead in 43 of 100 of them, behind in 20 (31 and 40 before).
Caution: v B0 42 of its 60 wins still come from SAM sites (27 of 29 before), and 69 of its losses; gun and missile wins 2 -> 16. The rate jet still wins 70.
2v2, two radius jets v two rate jets, 60 fights each, B0 / merge-xr7: v B0 58 / 60, V1 60 / 60, G19 55 / 57, G18 55 / 61: no harm, no proven gain. The other pairings are B0's.

## Cutting across (bots-merge, 2026-12-31): CutAcross.cs, `Arena behind`
**Why the radius jet never closed the last 900 m** (`Arena behind A B --jets X`, 80 fights v B0): both turn at about 14 deg/s, the rate jet at 8.5 g and about 325 m/s on a circle of some 1,280 m, the radius jet at 5.3 g and 220 m/s on about 860 m. With its nose on them a slower jet on the same turn rate settles sqrt(1280² - 860²) = 950 m back, however long both like. It was on the burner 97% of that time, so it could not go faster, and it had no missile left in 80 to 90% of it. (Corrected 09:50 UTC: a count of its shots stood here that came from `Arena shots`, which ignores --jets and had mixed in the other pairings.)
**TurnShare (0 = off):** no missile with less lock than their turn would take off it. Alone 22.5 -> 37 to 44 of 60 fights' 100 v B0, but by SAM sites; adds nothing to the cut. Left off.
**The cut (CutFrom, 0 = off):** behind them and stuck for CutAfter s, outside CutFrom m, they turning at CutPull g or more and CutFast x our speed: straight to where they will be on their circle, CutBack m behind, until CutEnd s before the meeting; then the look ahead again.
At once and from 4 g (cut-1): v B0 SAM sites decide 13 of 200 fights, 89 before, but S6 95 -> 72, S9 86 -> 74, G17 98 -> 87.5: those turn at about 5 g and the chase gives a good missile. Trained 12 minutes (cut-2): it nearly turns the cut off, nothing gained.
**Taken: CutFrom 650, CutBack 300, CutPull 7, CutAfter 5** (cut-3 = merge-xr7 with it, G20-cut = G20 with it, TXR.CutFrom=0 so team fights are G20's).
On merge-xr7, before / after, 100 fresh fights each, B0 200: B0 31.8 / **43.8**, V1 98.5 / 96, G19 95 / 96, G18 97.5 / 97.5, G17 100 / 99, G15 94.5 / 92.5, G13n 100 / 100, S6 94 / 93, S9 90.9 / 87.2 (340).
On G20, 80 to 200 fresh fights each: G20 19.5 / **40.8**, B0 21 / 37.5, V1 81.5 / 82.5, G19 78.8 / 78.1, G18 98.8 / 97.5, G17 100 / 97.5, G15 83.1 / 92.5, G13n 97.5 / 97.5, S9 92 / 88, S6 91.3 / 92.5. Mean 76.3 / 80.4.
V G20 of 200: its gun and missile wins 6 -> 63, fights settled by SAM sites 121 -> 56. On 120 more: 42.9, with 10 missile kills from behind, 9 head on, 6 from the side, all with the tone.
S9 is the one to watch: -4 both times, each inside the error.
Unpinned in 2v2 (two radius v two rate, 320 fights): 53.8 / 53.4.

## The rate jet v the radius jet without the stall (bots-merge, 2026-12-31): tuned/G20-circles.txt
G20's rate jet wins by keeping away until the SAM sites fire: v G20's own radius jet, 80 fights, 54 ended by SAM. Honest sets on G20 (V1's, offense-1's RX) win 12 to 23 of 60 fights' 100: they slow to 0.9 to 1.0 x best turn speed and 10 to 12 g, the radius jet's fight.
**Trap: ARENA_STALL with ARENA_LONGEST.** A fight cut short counted half a win, more than a stall (0.15), so under about 550 s it paid for stalling. Core.cs now counts it as a stall.
**rx-merge1: RX of G20 with merge-rx1's plan as a start,** 16 numbers evolved 14 minutes, ARENA_STALL 0.15, ARENA_LONGEST 400, v G20-cut x3, G20, G19, G15, S9. G20-circles = that, G20-cut's XR and TRX.MergeFrom=0 (2v2: the same 30 fights as G20-cut).
V G20-cut's radius jet: 71.3 and 75.0 on two blocks of 80 (G20's RX 59.4 on the first), SAM sites end 2 of the 160 (G20's 22 of 80). Its gun kills there: 27 from behind, 60 from the side, 22 nose to nose. V G20's radius jet 76.3, as G20's, but SAM sites end 7 of 80, not 54.
Older radius jets, 80 fresh fights each, G20 / this: B0 86.3 / 92.5, V1 and G19 (the same radius jet) 68.1 / 86.9, G18 71.3 / 85.0, G17 68.1 / 86.3, G15 63.8 / 90.0, G13n 71.9 / 78.1, S6 86.3 / 86.9, S9 79.4 / 63.1 and on a second block 74.4 / 78.1. Mean of the eight about 75 / 85.
It still stalls against some: SAM sites give it 36 of 80 v G15, 23 v G13n, 16 v G18.
**It isn't the merge plan:** without it (RX.MergeFrom=0) 72.5 v G20-cut and 81.9 v S9, with it 75.0 and 78.1. The weights do it: WEnergy 3.8, WThreat 7.9 (2: 54), WAngle 4.4, SpeedWant 1.06.
Side effect: the 1v1 between the two jets, same set in both seats, is now about 73 to the rate jet.

## The radius jet v G20's rate jet (bots-merge, 2026-12-31): tuned/G20-gun.txt
G20 in both seats, radius jet: 25.7 of 100 (480 fights). `Arena behind` now shows where gun hits come from: 93% of the damage it takes comes with the rate jet's nose already within 60 deg of it 3 s before, from about 1,230 m, itself at 0.8 x best turn speed, 37 deg off, at 2 to 4 g. It gains position in 9 of 10 first passes and is behind for 21 s a fight at 600 to 900 m, but nearly all its kills are missiles.
**Taken: G20-gun = G20 with 18 XR numbers evolved 14 minutes** (mostly GunWide 1.8 -> 9.2: the look ahead sees a shot coming that isn't lined up yet), team layer pinned (60 2v2s the same as G20's).
Fresh, G20 / G20-gun: v G20 25.7 / **32.5** (480), G20-stall 40.6 / 46.1, B0 41.7 / 44.4, G19 90.6 / 90.6, G18 97.8 / 96.7, G17 97.8 / 97.8, G13n 98.9 / 100, S9 87.2 / 90.6 (90 each), G15 88.9 / 89.5 (330).
By hand GunWide 9 and CloseTime 1 (xr-gun0): 34.2 v G20, but G15 92 -> 76 and S9 87 -> 76.
**No gain, 120 fights each v G20:** the merge plan off, softer, narrower or from the first pass; other angles and ranges for the wide way in (PassAngle 0 or 30, or PassTo 500, 1,000 and 1,300 lose 8 to 24); ThreatWide and ThreatFar (feel their gun from farther off its lead); FireNear, FireNose, FireFast, TurnShare, LooseLock; InFlight 2 or 3 (30 -> 15 and 9); CloseTime 0 (26.8 of 480). GunsD and BotJink numbers do nothing at all with the look ahead on, and FireLock nothing while Reserve is under 1.
**60 fights mislead:** GunWide 6 showed 22 -> 40 on its first block.

## Generation 21, first round (2026-12-31): nothing taken
From Y0 (G20 with T14's PassMin). RR and XX, eight phases of 9 minutes in two runs (small and big steps): best +0.9 (RR), +0.2 (XX). That XX won only 39.0 ±4.8 of 400 v G20's: SELF once in 28 foes hides a loss to the newest. That RR 55.8 ±4.6 v G20's, mean over 12 foes 88.8 both.
G20-gun's XR: 38.5 v G20's rate jet (28.5 for G20's own there), but v S6 46 where G20 has 94 (50 fights): mean over 12 foes 91.6 v 95.2. Not taken.
T15 (target choice, 2v2): 54.3 v Y0, mean v all level, S4 down 3, the extra kills all nose to nose. Not taken.

## The radius jet's time behind the rate jet (bots-offense, 2026-12-31): tuned/behind-1.txt
**Why it sat behind at 600 to 900 m and never hit:** the look ahead counted a gun shot from GunFar 768 m, nose within GunWide 9 deg. Bullets end at 610 m. So the best place it knew was just out of reach, nose on, 14 s a fight within 2 deg of the aim point at 610 to 800 m.
**Taken: behind-1 = G20-gun with 23 XR numbers evolved 27 minutes** (12 people, G20 three times, G20-stall, G15, S9; collisions 0.5, SAM endings 0.15). What moved: WZone 10.7 at ZoneAt 342 m, GunClose 8.4, GunFar 660, PlanWary 0.62 -> 0.08, WEnergy 1.7, WSpeed 15. No new code. Teams pinned (12 of 12 2v2s the same as G20-gun).
XR v G20, fresh, ARENA_STALL=0.15, wins at full worth. G20-gun: 38.1 (480), 38.9 +-6.0 (240). behind-1: 69.4 (480, another block), 72.9 +-5.6 (240, the same block as the 38.9): **about 70.6 +-3.5 of 720**. (On the first block only a set from just before the last round was flown: 73.5, and 76.5 without ThreatFace.)
That 240 block: gun hits 1336 : 4195 / 3032 : 2539; kills from behind 77:20 / **164:36**, side 12:72 / 7:17, nose to nose 0:35 / 2:8; SAM deaths 9:13 / 2:1; mid-air 0 / 1; median 255 / 77 s.
Older ones, 200 fights each, G20-gun / behind-1: G20-stall 38.8 / 49.8, B0 43.8 / 56.5, G19 94.3 / 96.8, G18 99.5 / 99.0, G17 99.0 / 99.5, G15 84.3 / 87.8, G13n 100 / 99.5, S9 87.3 / 89.8, P3 81.5 / 90.0. None worse than 0.5.
Taken out of behind-1 one at a time (480 each, 69.4 whole): WZone 0 59.1; PlanWary 0.62 58.3; GunFar 768 with GunClose 0 65.9; WEnergy 0.79 72.6 (does nothing).
**What it is not:** a way out of being stuck. Put behind the rate jet (`perch --jets XR`, 60 each) it still finishes only 3 to 7%, and is killed from there 8 to 17% (before 0). It wins by not settling out there: it closes in the first turns.
**Dodge, no gain:** the look ahead told that a jet seen edge on is a quarter of the target (ThreatFace, commit before this one, for rolling out of plane of a gun pass): 45.6 v 42.1 on the first 240, but in the evolved set 73.5 with it and 76.5 without (480 each). Taken out again. ThreatFar 1,000 with WThreat 2: 40.6. The side passes that killed it (72 kills of 240) fall to 17 by themselves, since it is no longer slow and far out.
**60-fight look at a trap:** GunClose 10 by hand loses (34.6), GunFar 500 too (30.0), SpeedWant 1.4 circles 75 s a fight (30.8).

## Why a jet that starts behind doesn't finish (bots-offense, 2026-12-31): no set taken
**It is speed, not flying.** `perch` starts each jet near its own best turning speed: the radius jet at 175 m/s, the rate jet at 303. The rate jet then turns at 9 to 10 g at 290 to 330 m/s without slowing or sinking; the radius jet holds 5 to 6.5 g at 170 to 205, so it settles 700 to 900 m back, 60 to 70 deg off the tail.
New: **ARENA_PERCH_SPEED=1**, the attacker as fast as the other jet in m/s (as real drills start). behind-1's radius jet on G20's rate jet, kills of 120 sets, own speed / same speed, from 2,000, 3,000 and 4,500 ft: 6 / **63**, 4 / **28**, 3 / **72** (the last all missiles); killed 9 to 13 / 0 to 4.
The rate jet behind the radius jet (84, 28 and 20 kills of 100, killed 3, 18 and 24) has the opposite trouble: it flies past in 73 to 84% from 3,000 ft and out. Slowed to the radius jet's speed it does worse (51, 12, 5).
**Tried from there, radius jet on rate jet:**
- Leaving to come back fast (PlanLeaves, BotPatience 8 or 15): killed in 66 to 95 of 100 sets, mostly by missiles in whole fights; 1v1 6 to 33 of 100.
- No cut across their circle (CutFrom 0): never killed, never kills (0 to 1). The cut is where both its few kills and its deaths come from. PlanTrail, PlanAhead 11, WLock 4 with no WZone: 0 to 3.
- 34 numbers evolved on the drill alone, 11 minutes: kills 7, 5 and 15 (behind-1 on the same sets 4, 3 and 8), offensive 26 to 38% of the time (13 to 16). Whole 1v1s 49.8 v 70.0 (200 each).
- The same numbers only while behind (code, taken out again): 72.5, 67.5 and 72.3 with 0, 3 and 7 s before they come in, v 70.0 (200 each): no difference.
**The rate jet's own, 29 numbers on the drill:** 48 kills v 29 from 3,000 ft but 7 v 17 from 4,500; whole 1v1s 67.0 v 68.5, and only while behind 67.0 and 65.5. No gain. RX is in training on whole fights anyway.
What pays for the radius jet is what behind-1 does: get in during the first turns, while it still has the speed it came with.

## The S6 hole, and how far off the radius jet counts a gun shot (XR.GunFar)

- **G20-gun lost to S6** (46 of 100 where G20 wins 94, found by the campaign). Of its 18 changed XR numbers, put back one at a time (50 fights each), only GunFar did it:
  768 -> 1300 gives 92. S6 then no longer keeps away until the SAM sites fire. Retrained with GunFar held at 1300 (xr-gun3, pinned as G20-gun3), it lost to S9, G15 and G12;
  a smaller GunWide (gun3a 3.5, gun3b 9) cures most of that, but then only about 30 of 100 is left v G20's rate jet over 960 fights (G20 itself 25 to 27). Superseded by behind-1.
- **Y21 (behind-1) has the same hole**: about 57 of 100 v S6 over 260 fights, G20 81 to 86. Its GunFar is 660.
  - GunFar v S6, same 60 fights: 660 57, 800 70, 1000 85, 1300 98. Over 260 fights 1000 gets about 75.
  - V G20's rate jet, 480 fights: 660 72, 1000 81, 1300 57 (and 28 with GunClose 0 as well). 900 is as good as 1000 v G20 and worse v S6; 1080 and 1150 lose the gain.
  - Kills v G20 on 240 more fights (behind : side : nose to nose), 660: 149:16:1, lost 36:13:16; 1000: 177:12:0, lost 28:18:3.
  - All 19 older generations, 80 fights each, G20 / Y21 / GunFar 1000 (Y21-far): mean 94.4 / 92.9 / 92.8. Up on Y21: S6, P3. Down: S9 (88 to 73), G15 (86 to 74), G11 (94 to 84).
  - Eleven second changes on top of 1000 (fade, zone, weights) moved S6 by at most 10 of 100 in 60 fights: nothing proven.
- **Y21-far2** (handed to the campaign for generation 21): 17 more minutes of training from Y21-far, G20 x3, S6 x2, S9, G15, G11, P3 as foes. GunFar 1205, GunFade 844, GunWide 20.7, WGun 6.7,
  PlanAhead 9.0; numbers only, 17 of them, TXR pins as in Y21 (60 2v2s identical).
  - V G20's rate jet, 240 fresh fights: 85.0 +-4.5 (Y21 74.4). Behind : side : nose to nose 198:6:0, lost 23:10:3 (Y21 162:13:0, lost 34:13:11). SAM deaths 0:0. On 320 others 86, Y21-far 84.
  - V all 19 older generations, 120 fights each, G20 / Y21-far2: mean 94.6 / 95.2. S6 87.5 / 98.3, P3 90 / 99, G19 89 / 99; lower v S9 86 / 79, S7 95 / 89, S3 97 / 90, S8 98 / 92.

## A rate jet that keeps its speed (bots-offense, 2026-12-31): tuned/Y21-rxfast.txt, taken into Y22
**Why RX lost to Y21-far2's radius jet:** after the first pass it pulls 12 to 15 g, falls from 1.35 to 0.6-0.8 x its best turn speed in 8 s and ends in a slow scissors within 250 m, the radius jet's own game. 14 to 16 of 100, median 73 s.
Single changes v Y21-far2, 120 fights each (base about 16): WEnergy 3.8 -> 8: 80.8; DarkMost 0 (never past the limiter): 85.8; SpeedWant 1.3 with WSpeed 8: 83.3 but 17 fights ended by SAM sites or the ground; CloseTime 0: 48.3; most others nothing.
**Taken: 24 RX numbers evolved 24 minutes from WEnergy 6.5** (results/Y21-rxfast.spec). WEnergy 8.75, WThreat 13.3, SpeedWant 1.17, WSpeed 1.3, GunFar 542, PlanWary 1. No new code; TRX pinned (12 of 12 2v2s the same).
V Y21-far2 95.5 (200), 95.0 (200), 93.3 (120): old 14.3 (120). V G20's radius jet 90.8, 93.0 (200 each), 85.6 (120): old 69.6 (120).
SAM endings at 0.15, 60 fights each, old / new: mean of 16 older ones 76.8 / **82.2**. Up most: G13n 55.8 / 80.8, G11 52.3 / 73.8, S9 70.3 / 91.9. **Down: G14 63.8 / 38.6, G15 56.2 / 35.8** (120 more on each: G14 57.3 / 46.9, G15 54.0 / 35.8). Both fights last about 10 minutes and end at the SAM sites; new loses 20 to 30 of 60 there.
(With SAM endings at full worth the same table reads 81.7 / 88.6 over 18, which flatters both.)
G15 is the gun group: GunFar, GunFade, GunClose, GunWide, WGun back to the old ones gives 91 v 68 (120, SAM endings counted full), but Y21-far2 82 for 95, G13n 74 for 91, G11 67 for 88. GunFar 716 alone: G15 90, Y21-far2 77; 620: 79 and 91.

  - V all 19 older generations, 120 fights each, G20 / Y21-far2: mean 94.6 / 95.2. S6 87.5 / 98.3, P3 90 / 99, G19 89 / 99; lower v S9 86 / 79, S7 95 / 89, S8 98 / 92. Again with 200 fights each: S9 88 / 77 (missiles), S8 98 / 92, S7 98 / 93, S3 level at 95.5.
  - One more pass aimed at S9's missiles (Y21-far3, 11 minutes, not taken), same fresh fights, far2 / far3: S9 77 / 83 and G20 84 / 88 of 360 each, but S6 94 / 82 of 120, G11 96 / 92, G15 84 / 81.

## Radius v radius with the same numbers (bots-merge, 2026-12-31): tuned/xx-v1.txt

- 24 changes by hand on Y21-far2 (100 fights each v G20's XX): GunFar, WZone, PlanWary's neighbours and the rest are level; looking further ahead (PlanAhead 7, 8.5) is much worse (41, 31).
  The best, 62, was 52.5 +-4.8 on 400 fresh fights.
- 25 minutes of training (17 numbers, G20 x3, G19, G17, G13n, S9, S6, four fights a foe): xx-u, 50.3 +-4.8 of 400. More gun kills (172:137), but missiles 12:45: it had cut WLock from 1.67 to 0.93.
- WLock put back or raised: 52 to 59 in all seven variants of 200, missile losses halved. **xx-v1 = xx-u with WLock 2.5 and DefThreat 2.6**: 59.3 and 59.0 (+-4.8) of 400 fresh fights each v G20's XX.
  Gun kills 372:231, missiles 53:50, ground 20:22, mid-air 34:34. Behind 154:130, side 109:41, nose to nose 162:110: much of the gain is from the side and head on, not from behind.
- All 19 older generations, 100 fights each, G20 / xx-v1: mean 77.6 / 77.2, its own ground losses 26 / 26, mid-airs 49 / 44. Up: G15 59 / 70, G11 61 / 70, G14 62 / 70. Down: G18 70 / 56, G19 70 / 59, S9 93 / 87, G16 63 / 57, G17 70 / 65.
- 2v2 pinned (TXX.WLock added), same result on 60 fights. xx-v4 (WLock 3.5) is no better: 59.4 then 54.6, mean 75.4.
- **xx-w** = 14 more minutes from xx-v1 with G20 x3, G19, G18, G17, S9, S7 as foes; the pick, by a little. Same 400 fresh fights v G20's XX, xx-v1 / xx-w: 54.3 / 58.4 (xx-v1 is 57.5 over all 1,200).
  All 19 older, 100 each, G20 / xx-v1 / xx-w: mean 77.6 / 77.2 / 77.0, own ground losses 26 / 26 / 28, mid-airs 49 / 44 / 36: level, no gain on the older ones.
  300 fights each (the 100 above and 200 fresh): G19 73 / 61 / 61, G18 69 / 53 / 62, G17 68 / 56 / 61, S9 91 / 87 / 88, G16 56 / 57 / 58, S7 87 / 83 / 87. Still open: G17 to G19, lost by missile. 2v2 same result on 60 fights.

## Generation 21, second round (2026-12-31): tuned/Y22.txt is the base
Y22 = Y0's RR and XX + Y21-far2's XR + Y21-rxfast's RX + Y0-T19's team targeting; 2v2 pinned to T19 (24 fights the same).
RX over 18 foes, 50 fights each: old 68.8, Y21-rx2 72.8, **Y21-rxfast 80.2** (96 v far2, 94 v G20; the only one lower is G15 51 to 38, G17 and G16 81 to 70). Kills from behind : side : nose 291:348:45 v lost.
RR: three passes, best mean 86.6 v 84.9 on 24 fights a foe but 38 v the newest; a 25 minute run 82.4. Kept Y0's.
XX: xx-v1 and xx-w beat G20's (57 to 58) but lose 7 to 12 to G17 to G19, mean level. Kept Y0's.
One fight a foe in league.py's passes was luck: it now trains on a draw of 7 foes, 4 fights each.

## The radius jet v the rate jet that keeps its energy (bots-merge, 2026-12-31): Reattack.cs, Arrive.cs, Point.cs

- Y22's rate jet v Y22's radius jet: 95 of 100 (200 fights). The radius jet wins the first turn (position in 69% of one circle, 96% of two circle passes), then has bled from 1.8 to 0.75 of its
  best turn speed in 10 s and hangs 750 to 850 m behind, nose 15 to 20 deg off, no lock, all four missiles aboard, until it is killed.
- Arrive.cs (ArriveSpeed, off at 0): idle and speed brake before a nose to nose pass. More position (100% of one circle passes), no more wins by itself: 3 to 7 of 100, 80 fights each, 11 without.
- Point.cs (PointFrom, off at 0): limiter off to bring the nose on for a lock or the gun. It gets the lock (to 110 in one traced fight), 6 to 18 of 100: nothing proven.
- The old radius jets v this rate jet, 60 fights each: G15 33, G14 27.5, the rest 3 to 18. G15 and G14 owe much of that to the SAM sites. But G15 also leaves: stuck and slow it flies out straight,
  is back at 1.2 x best turn speed in 6 to 10 s, and comes in again.
- **Reattack.cs (OutSlow, off at 0) is that as a move.** By hand, with the merge plan from the first pass (MergeAfter 0) and no cut across: 30.6, then 19.4 on fresh fights (80 each). The plan alone 15 to 18, the move alone 6 to 8.
- The plan at the first pass is what wins there (missiles in the first turn), and it gives up the quick entry's wins v G20: 87.5 to 25 (40 fights). The move costs nothing v G20, S6, G15. OutPlan 1 (planned only
  after the first way out) keeps G20 but not the gain: 5 to 10 of 60. The two rate jets come in alike (1.42 to 1.47 and 1.38 to 1.46 x best turn speed), so no rule on the way in can tell them apart.
- With the campaign's Y22-xr2 (quick entry, more energy): 24 without the move, 38 with it (50 fights each), but **29 on 160 fresh fights** (tuned/xr2-out.txt), and 27 after 17 more minutes of training (xr2-out2).
- **Bar of 35 not met; nothing offered to take.** V all 20 generations, 40 fights each, Y22 / xr2-out2 / xr-out3 (= out2 with GunFar 1320): mean 94.8 / 91.4 / 92.6. S6 95 / 60 / 100, G20 85 / 68 / 84.
  160 fresh fights each, Y22 / xr-out3: v Y22's rate jet 5.0 / 20.6 (median 182 / 315 s, SAM kills 0 / 6), v G20 82.5 / 70.0. More energy buys fights against the fast jet and costs quick kills against the slow ones.
- Teams: TXR.OutSlow=0 must be pinned with OutSlow, done in xr2-out2 and xr-out3.

- **Reattack.cs (OutSlow, off at 0) is that as a move.** By hand, with the merge plan from the first pass (MergeAfter 0) and no cut across: 30.6, then 19.4 on fresh fights (80 each). Either half alone 15 to 18.

## What the bots do differently in 2v2 and 4v4 (bots-teams, 2026-12-31): Y0-T19, in Y22, and what came before it
In plain words, for the docs (generation 20 v 19, then generation 21 v 20):
- **How they come in (generation 20).** Teammates fly side by side, about 1,600 m apart, low (about 500 m up) and without the burner. Radius jets do something else against a team of only rate jets: they come in 3 km high and 3 km off to one side. They know the enemy's jets from the start.
- **The first pass (generation 20 and 21).** In team fights too, a radius jet now plans its whole merge with a rate jet, the pass and the turn after it, and passes with more room to the side. In generation 21 it does the wide pass only on an enemy that isn't already pointing almost straight at it.
- **Who to go for (generation 21).** Each jet still picks its own enemy and mostly leaves alone the one its teammate is nearer to. New: it thinks a few seconds ahead against each enemy near it, and goes much more readily for the one that looks easiest, but only if that enemy's nose points away. One that is aiming at it comes first. Radius jets do this in full, rate jets about half as much, which keeps the two jets even.
- **What that changes in fights.** More kills from behind (507 v 423 in 800 2v2s v generation 21's start). In 2v2 they win about 55 of 100 against it.
- **What they don't do**, because it lost or gained nothing: both on one enemy, spread wide, drop everything to save the teammate, or drag a chaser past the teammate.

## The circles in 2v2, and the radius pair v T21 (campaign, 2026-12-31, new map)
Game harness, 300 2v2s, rate jets' wins / two-circle / one-circle gains: Y22 56 / 47 / 44, with G17's TXR 52 / 57 / 40, with G17's TRX 41 / 59 / 41, both 38 / 54 / 34, all of G17 56 / 55 / 38. Groups of G17's TXR alone (pass, merge plan, weights, look ahead, missiles): 5 to 8 points of split each, 17 together.
In wins v Y22, G20, G19, G17, G15 (140 fights each) G17's TXR costs about 2 of 100. Trained from it 12 minutes: 24 of 100 v T21, no good.
Radius pair v T21's rate pair, 80 fights: Y22's TXR 28.8, G17's 30.0, Y22's 1v1 XR as TXR 16.3 (with the wide way in 13.8), **Y22-xr2's XR as TXR (Y23-c2) 42.5**; v G20 43.8, v G17 35. Training goes on from Y23-c2.
Flaws thread: a third of position gains last under 3 s and mean nothing; count those held 3 s, and wins first.
Second round of the rate line, 1v1: nothing (offense thread: RX v G14, G15; RR 42.9).

## The 1v1 rate jet in team fights (bots-teams, 2026-12-31): tuned/Y22-T21.txt and Y22-T22.txt

T21 = Y22 with all of RX's flying numbers copied to TRX. T22 = T21 plus the missile rule (one in the air per enemy, rather an enemy no teammate's missile is on). New map, 2v2.

- T22 v Y22: 55.5 ±3.7 of 600 in 2v2, 58.1 ±4.5 of 400 in 4v4, more kills from behind (395:311 and 781:615). T21 v Y22: 55.1 ±3.4 of 600.
- Mean of all 20 generations: Y22 72.4, T21 75.6, T22 76.2 (180 fights a foe). Again on fresh seeds: Y22 72.0, T22 74.8.
- The rate pair gains position in about 60 of 100 two-circle turns (Y22 42 to 49; goal 70) and about 40 in one-circle.
- **Price: the rate pair beats the radius pair 67 to 76 of 100** (goal 50), so neither set is finished until TXR has caught up.
- It takes the weights (WEnergy and the like) with the rest of the set: the weights alone win but leave the circles at 42; the rest without them does nothing.

`style` now also prints the position gains held 3 s or more (PositionGains.cs from balance-lab). Tables: results/T21-rate-jet-in-teams.txt; `groups.py` built the sets.

## Reading the enemy after the first turn (bots-merge, 2026-12-31): ReadFoe.cs, XR.Fast.x

- What tells them apart is not the way in but the turn. Enemy speed / its best turn speed, median 4 / 6 / 8 s after the first pass (12 fights each): Y22 1.15 / 1.11 / 1.15, S6 1.29 / 1.20 / 1.15, G17 1.04 / 0.97 / 0.95,
  S9 0.90 / 0.99 / 1.07, G20 0.84 / 0.83 / 0.85, G19 0.81 / 0.79 / 0.75, G15 0.65 / 0.56 / 0.50.
- ReadFoe.cs: from ReadAfter (3) s after the first pass, its speed averaged over ReadOver (1.5) s; above ReadAt (1.0) the numbers under XR.Fast. go on top, until it is ReadLess (0.1) slower. An enemy on the tail (Tail.x) comes first.
  A set without Fast. numbers flies as before, and teams get none unless given under T..Fast.: 24 2v2s the same.
- fast1 = Y22 with Y22-xr2 and the way out (Reattack.cs) as the fast set. V Y22's rate jet 41.9 of 240 fresh fights (Y22 5.0 of 160). All 20, 40 fights each, Y22 / fast1: mean 94.8 / 95.4, G20 85 / 91, S9 78 / 99, G11 85 / 100, but S6 95 / 60, P3 98 / 78.
  SAM sites end more of them: 37 of the 240, median about 400 s.
- fast4 = fast1 with GunFar 1320, WThreat 1.86, WLock 1.54 in the fast set: S6 90, P3 95 (40 each), 49 of 80 v Y22, picked among five on those fights.
- **fast4 is the one handed over.** V Y22's rate jet 36.0 of 320 fresh fights (39.7, 32.2; +-5.3). Its wins: gun 38, missile 59, SAM sites 16; its losses: gun 131, missile 37, SAM sites 35. Behind : side : nose to nose 46:34:17, lost 67:40:61. Median about 400 s.
  All 20, 60 fresh fights each, Y22 / fast4: mean 94.9 / 95.6. G20 86.7 / 88.3, S9 80 / 89, G15 82 / 87, G11 92 / 97; lower: G17 98.3 / 94.2, P3 98.3 / 95.0, S6 96.7 / 95.0. 60 2v2s the same.
- fast5 = 23 minutes of training of the fast set from there (18 numbers, converged): 31.8 of 320 on the same fights. Not taken.
- Radius v radius, the same moves v G20's XX (80 fights each, level is 50): OutSlow 0.6 42.5, 0.75 31, with WLock 2.5 19; ArriveSpeed 1.2 35, 1.5 48; PointFrom 700 44; CutFrom 600 changes nothing; WLock 2.5 + WGun 5 + GunFar 1000 51.
  Leaving the fight hands an equal jet the shot. Nothing taken.

## The radius jet's head-on gun losses v the fast rate jet (bots-merge, 2026-12-31), from tuned/Z0.txt

- Traces of 60 fights: gun damage taken from an enemy with its nose on us 1,896 nose to nose and 1,980 with our nose off, given 860 and 2,484. 88% of the nose to nose damage comes within 12 s of having flown away: it ends the way out at 1.25 x best turn speed
  about 1,300 m off, turns back 150 deg, is at 0.7 when it gets there and the rate jet has been waiting.
- How it leaves and returns, v Y22, 80 fights each, Z0 38.8 on the same: only back with their nose off (OutBack 70 / 100) 21 / 10; only from farther (OutFar 2,500) 16, both 8: missiles from behind (25 of 40 lost);
  held to one side coming in (InWide 45 / 70) 14 / 10: shot from the side while slow. Bending toward them on the way out 12 to 16, shorter 20 to 30, OutTurn 70 41, OutSlow 0.65 37.5. OutBack, OutFar and InWide stay in the code, off.
- In those passes (under 600 m, both noses within 35 deg) it fires 1,067 tenths of a second, the rate jet 985, for less than half the damage. From 450 to 600 m the rate jet's nose is within 4 deg 551 tenths, ours 365.
- Aim and gun avoidance, 80 each: ShotAhead 0.15 / 0.3 (now) / 0.5: 41 / 39 / 21; ShotGain 5 (now 5.1) 41; WThreat 4 40; GunCone 4 31; OffGun 6 24; TurnGain 8 35. Nothing proven.
- **Taken together they do work: tuned/z-aim2.txt** (Z0 plus 13 `XR.Fast.` aim, gun avoidance and re-attack numbers, 26 minutes of training, six of eight foes Y22). V Y22's rate jet, 320 fresh fights on the same seeds: Z0 35.2, z-aim2 **50.6** (+-5.5).
  Kills nose to nose 20:48 -> 13:25, from behind 43:48 -> 68:49, by missile 49:40 -> 59:21. Moved most: WThreat 1.86 -> 4.66, WGun 6.2 -> 4.0, OutTurn to 77, ShotAhead 0.30 -> 0.18, GunCone 4.1: it stays out of their gun more and shoots less.
  All 20 generations, 60 fresh fights each: mean 95.5 -> 96.3. The three that dipped, flown again (240 in all): G20 90.4 -> 91.3, S6 95.8 -> 93.8, P3 92.5 -> 86.7 (more SAM endings). 2v2 v G20, 60 fights: the same fights.
  Still open: median fight v Y22 about 380 s, SAM sites end about 19 of 100.


## The radius pair v T22's rate pair, by hand (bots-teams, 2026-12-31): no set taken

Base Z0, new map, 2v2, the radius pair's wins of 100. About 45 changes, 200 fights each; the best ones again on fresh fights. All rows: results/Z0-radius-pair.txt.

- Z0's radius pair wins about 32. **Its radius jet alone wins 34 ±6 in 1v1, so the hole is not in the teamwork.**
- **It has position and can't finish.** `arena deaths`: a radius jet is behind a rate jet 32% of the time, the other way round 6 to 8%; the rate jet then lives 19 to 41 s with it behind, the radius jet 9 s. The chaser sits 550 to 1,100 m back while the gun works to about 600 m, as the offense thread found in `perch`. Gun kills 52 : 171, hits 2,518 : 6,120, though it fires more missiles (827 : 602) for as many kills (99 : 109).
- **It is mostly killed by one it isn't fighting** (71 to 78% of the dead), about half while behind another.
- Clearly worse: both on one enemy 22 to 25, with a teammate's shots in the look ahead 23, with the cut as well 15; two missiles in the air 16; in at 400 m/s 21; keeping more speed 14 to 24, wanting less 22 to 25.
- No difference: the cut across the circle, each its own (TeamSort 10), 8 or 14 km apart, sticking or switching sooner, dragging a chaser home, firing at another lock or range.
- Looked 4 to 8 better, gone on fresh fights: second jet low (40, then 34 with the base at 36), both in slow (39, then 34), second jet 2 km behind (36.5, then 31 with the base at 34), save the teammate and turn on a chaser first (36 v 31 over 500, then 31.6 v 31.4 of 500).
- Seeing the second enemy in the look ahead (TXR.TeamSee 2500): 33.5 v 26, 36 v 34. Not proven; not flown alone on a third set.
- No older set's radius pair does better against T22: G13n 35, Y23-c2 35, G20 31, G17 29, G19 27, G15 23, S9 22, G14 13, S6 2 (120 each).

New: `arena deaths A B` (how each side dies, two rate jets v two radius jets) and OwnStepVRate, OwnTrailVRate (each next radius jet higher or behind; off).

## Rate jet, two things that gave nothing (bots-offense, 2026-12-31)
**What beats Y22's RX at G14 and G15** (traces and `behind`, 120 fights): after the first pass the older radius jet stays slow (0.6 to 0.9 x best) and turns its nose on the rate jet circling at 1.1 to 1.2 x; it gets 4.7 spells of hits a fight, small ones (11 of health), from about 550 m, 73% of the damage with only its nose on. G15 also fires all 4 missiles as soon as the lock is there, which costs most of the flares. Half the fights reach the SAM sites (median 628 s).
With ThreatFar 0 their gun counts from RX's own GunFar, now 542 m. **Counting it from farther is not the cure:** ThreatFar 542 / 716 / 900 / 1,200, mean of G15, G14, G17, Y21-far2 and G13n (60 each, SAM endings 0.15): 67.8 / 62.8 / 20.4 / 7.0. 716 helps G15 (36 to 43) and G14 (41 to 50) and costs G13n 81 to 53.
**RR, keeping its speed loses:** rate v rate is a slow scissors (both 0.4 to 0.7 x best). V G20's RR, 120 each, base 50.0: WEnergy 3 34.2, 8 40.4; SpeedWant 1.2 40.0, 1.3 37.1; DarkMost 0 17.5; WThreat 12 45.4. GunFar 600 with GunClose 5 looked like 55.8.
23 RR numbers evolved 25 minutes from there (foes G20 x3, G19, G17, G15, S9, S6): 42.9 of 240 v G20, its start 46.4. So the 55.8 was luck. Nothing taken.
**RX trained once more for the slip:** 15 numbers from Y22, 19 minutes, foes G15, G14, G17, Y21-far2, G20, G13n, S9. Worse: Y22 / it, 90 fresh fights each, SAM endings 0.15: mean of nine 74.8 / 68.8; G15 39 / 33, G14 54 / 41, G17 83 / 62, G18 82 / 80, Y21-far2 92 / 84, G20 86 / 82, G13n 84 / 77, G11 65 / 71, S9 89 / 90. Not taken: Y22 stands. (G17 at 83 here shows no slip; the 70 was 50 fights.)

## 2026-12-31 19:30 UTC: G21 is on main (PR 328, 7f947af)
Rate 21 (RX) and Radius 21 (XR), teams tuned for the goals. V G20 1v1 63.6 ±1.8 of 3,024, 2v2 56.4 ±3.1 of 1,008, 4v4 53.2 ±4.0 of 600; v all 20 earlier: 1v1 86 (G20 85), 2v2 71 (G20 72). Harness 2v2 56 / 58 / 41, 1v1 49. Faults: 1v1s take 5 minutes after the pass, the radius jet's early kill is gone (5 of 1,000 inside 30 s, 246 before), head-on gun kills in 2v2 28% (15).
C1 on the drag trial: RX of Y22-two2, XR of d-mix2, teams of Y22-T21-drag: harness 2v2 69 / 65 / 33 of 300, 1v1 55 / 34 / 21.

## 2026-12-31 20:00 UTC: the proposed jets (branch balance-jets: fast-turn drag, radius wing +10%)
XR from drag-C1, 22 min (jets-C2.txt): 68 v C1's rate jet (C1 51), 67 v G20 (52), 82 v G21 (79), 76 v Y22-T21-drag (80); 120 fights each. RX 22 min against it, step 0.09, five rounds: 59 v 64 for its start over ten foes (32 fights each), dropped. C1's RX wins about 30 against the new XR there.

## 2026-12-31 21:00 UTC: training on hold; Rate 22
Michael (20:11 UTC): no more bot evolution until the jets' characteristics are changed; the stronger rate pair is not to be held back (20:16). R22.txt = G21 with Y22-T22's TRX: v G21 2v2 57.6 ±3.1 of 1,008, 4v4 51.8 ±4.0 of 600; v G20 2v2 61.3 ±4.3 of 504. Harness 2v2 73 / 58 / 36, 1v1 49, head-on gun kills 9% (28).
Rounds on the proposed jets that gave nothing: RX 22 min (59 v 64), XX 21 min (47 v 68 for its start over 7 foes, 80 fights each). RX second round stopped by the hold at round 4.
To start again: R22.txt for main's jets, jets-C2.txt for balance-jets; retrain RX, XR, TRX, TXR first, on the new jets.

## The new held turns, and separate tactics for attack and defence (2027-01-01, branch radius-tight)

Michael: see how much the radius jet gains by training on the new turns and on radius fight tactics; then separate tactics for each jet, attacking and defending. Bots fly a player's pull (`BOT_BEST_TURN=3`).
New numbers, all off by default: `CashRange/Angle/Floor` (limiter off for the shot), `SoloLast` (1v1 numbers against the last enemy: 2v2 wins 11 to 15 and 6 to 15 of 100 on two starts, 150 fights each), `Ahead.` (numbers while behind the enemy), `TailPick` (fight the one behind you).
How to help: `circle/HELPERS.md`.

### What 12 helpers found, and where it stopped (2027-01-01)

Michael, 21:27 UTC: stop all bot training until the new pull (gates at best rate and best radius) is settled. Everything below was flown on 0.9.2's jets and pull (before PR 336's heavier radius jet), against the fixed untrained R22, fresh seeds from 120000000. None of it is on main, and the sets have not met each other.

| Piece | File | Wins of 100, start then mine | Fights each |
|---|---|---|---|
| Radius pair, way in and teamwork | txr-team.txt | 20.8 ±5.8, 62.2 ±7.3 | 180 |
| Radius pair, attack | txr-ahead.txt | 20.2 ±4.3, 27.0 ±4.5 | 320 |
| Radius pair, defence | txr-tail.txt | 20.8, 21.0 (±5) | 300 |
| Rate pair, into the pass with a cold engine | trx-tail.txt | 86 ±4, 94 ±3 | 300 |
| Rate pair, attack | trx-ahead.txt | 71.7, 71.0 (±5; a harder radius pair) | 300 |
| Radius jet 1v1, attack | xr-ahead.txt | 32.3, 32.3 (±7) | 192 |
| Radius jet 1v1, defence | xr-tail.txt | 33.5, 25.9 (±7) | 170 |
| Radius jet 1v1, one-circle way in | xr-merge.txt | 33.8 ±7.6, 36.3 ±7.8 | 160 |
| Rate jet 1v1, attack | rx-ahead.txt | 68.0, 63.8 (±7) | 200 |
| Rate jet 1v1, defence | rx-tail.txt | 68.7, 61.0 (±5.5) | 300 |
| Rate jet 1v1, two-circle way in | rx-merge.txt | 71.0, 70.8 (±6.3) | 200 |

- txr-team: in 500 m above and straight at them instead of 3 km high and off to the side, looking ahead from 8 km. PlanRange 8000 alone: 32.0 ±8.7 in a scan. v G17 and G15 it gained too (40 fights each); v G20 unproven. Not with start-xr.txt (17.5). The thread on why 2v2 is lost found no gain from dropping the high way in alone. Part of it comes from missiles in the first pass, which the rate pair's cold engine answers: count the two against each other first.
- The cold engine on both sides: the rate pair still won 92 ±6 of 90 (without txr-team).
- Attack and defence numbers hardly matter in whole fights: both jets are behind or chased for under a tenth of a 1v1, and most damage is done in fast passes. They do change a fight that starts behind: radius jet's defence, killed from 2,000 ft 93 to 5 of 100.
- The radius jet gets behind but doesn't finish: it settles at 650 to 1,300 m, the gun reaches 610 m, and the rate jet draws away at 60 to 70 m/s.
- The radius jet's own 1v1 run (circle/xr1.spec, 46 minutes, mean 32 to 47 in its own changing fights) was never counted on fresh seeds: xr1-trained-uncounted.txt. Not a result.
- Game changes (circle/game.txt): 45 to 50 flares for the rate jet only, wins 87 to 63 and 80 to 54 on two seed sets, 60 and 80 different fights; no change brought both circle fights near 70.

Tool faults: `style` flies each fight twice (pairing "RX" where "R" swaps the seats), so half its fights are copies and its errors should be 1.4 times as wide, in every older number too. Not fixed here: check its seats first. `deaths` gave the second bot the rate jets in every other fight; fixed, older numbers are diluted. circle/Deaths-with-missiles.cs.txt is a helper's fuller version, not built.

To restart: merge main (PR 336 and the new pull), take out the pull switch, count start.txt again, then count txr-team against trx-tail, then train.

## The radius pair in 2v2 (branch train-txr, 2027-01-01): STOPPED, no trained set
Stopped 21:28 UTC at Michael's word: no bot training until the new pull is settled. All counts: radius pair v R22's rate pair, BOT_BEST_TURN=3, main's jets of 0.9.2; they may not hold on a new pull.
- Same 240 fights (seeds 7,600,000): start-xr.txt 18.3 ±4.4, e1 21.6 ±5.0, circle/txr-e2.txt 20.4 ±5.0, e2 with Ahead.PlanAhead 5 20.2 ±4.8. **No gain proven.** Gun hits for:against 0.25 (start), 0.35 (e2).
- Missiles (`spend`, 60 seeds): a radius missile killed 0 to 3% of the time with more than 40 flares left on the rate jet, 37 to 40% with fewer (101 shots); about 26 flares a shot; dead radius jets had 2 missiles left.
- Three screens of 2,400 fights (results/txr-factors1 to 3.txt, mixed score of wins and kills): SoloLast off -7.9 ±2.1; SpeedWant 1.4 +3.4 ±3.0 and +3.6 ±2.1, 1.8 -6.2 ±3.4; DryMore 1 -3.6 ±2.1; most of the rest within luck.
- Evolving 30 numbers for 35 minutes: flat. Other jets' and pairings' team numbers on the radius jet: 0 to 10 of 100.
- TO GO ON: `grad circle/txr-g1.spec --seeds 2000 --from 400000 --csv F` (69 numbers, over 30 minutes on 4 cores; stopped before it wrote anything), then circle/slope.py. Neither has been tried to the end.
  e1 is txr-e2.txt without its SideRange.., CashRange, PlanWary, PlanRange and FightOn lines.
## On the gates (main 29a76d8, 2027-01-01 evening)

Main merged: best rate and best radius gates, the heavier radius jet, thrust by weight. `BOT_GATES=1` replaces `BOT_BEST_TURN`. The look ahead flies the gates too, with the computer's throttle and the radius gate after the limiter was off: 3 s ahead it is off by about as much as the old one was (rate jet, chase moves: 45 m of 675, was 51 of 653; limiter off 125, was 103). `style` flies both seats now.

Before the burner fix (29a76d8), 100 to 200 fights: radius pair v R22 29 wins, with txr-team 22: the old pull's big gain did not carry over. Nor did the cold engine or TRX-a1 (threads' counts). All dropped and counted again on d1be96e (PR 338, a gate never touches the burner); new number `GateCool`.

### Counts on d1be96e, 300 fights each 2v2 and 1v1, 200 each `style` (2027-01-01 23:00)

Radius jet's wins. 2v2 v R22: start 15.7, with txr-team 17.7; v R22 with a cold engine 13.2 and 12.7 (all ±4). 1v1 v R22: start 22.0, with txr-team 26.2 (±5). Both old-pull gains are dropped.
start.txt in every seat, rate jet's share, wins / two-circle / one-circle: 2v2 84.5 ±5.0 / 48 / 45; 1v1 79.3 ±5.6 / 28 / 24 (circles ±3). In 1v1 the radius jet gains over 70 of 100 positions and has 13 gun kills to 116: in two-circle turns it flies 306 kt against 560 at nearly the same turn rate, so the rate jet draws out of the gun's 2,000 ft.

Gun reach as a game change, same fights, both jets, the bots' GunRange raised with it:

| Gun.FarRange | 2v2 wins / two / one | 1v1 wins / two / one | 1v1 gun kills rate:radius |
|---|---|---|---|
| 610 m (today) | 84.5 / 48 / 45 | 79.3 / 28 / 24 | 116:13 |
| 900 m | 71.8 / 47 / 42 | 62.8 / 27 / 24 | 96:55 |
| 1,200 m | 65.5 / 45 / 41 | 58.8 / 27 / 24 | 87:65 |

It moves the wins and leaves the circles. Untrained bots on both sides.

## The radius pair in 2v2: BFM ideas, one at a time (branch train-txr, 2027-01-02)

Michael: fewer fights, more ideas, real BFM, draws and SAM losses left out. All v R22's rate pair, ARENA_CLEAN=1, 80 to 100 fights a try (about ±8), each batch beside its own starting point on the same seeds.
Starting point: circle/radius-fast.txt = radius-best.txt with XR.Fast copied to TXR.Fast (26.3 v 21.1 of 300 in the old count, the same seeds).

| idea | wins | starting point there |
| --- | --- | --- |
| both on one jet (TeamFocus 0.4, TeamSort 1) | 8 | 20 |
| one ties it up in one circle, the other shoots (Pin., Free.) | 6 | 20 |
| one circle at the pass, limiter off (MergeOne, MergeOver) | 14 | 20 |
| turning against them all along (WCircle -5) | 15 | 20 |
| bracket, 5,000 m apart | 17 | 20 |
| drag a chaser past the teammate (TeamHome) | 19 | 20 |
| scissors: brake and barrel rolls with one behind (Tail.TailMoves 2, SpeedWant 0.5, PlanBrake 0.5) | 27, 22 | 20, 18 |
| cut across inside its turn (CutFrom 628), and with the limiter off | 14, 8 | 18 |
| guns defence from 1,300 m | 20 | 18 |
| break turn into the fast jet (BreakTurn.cs), seven ways | 10 to 17 | 22 |
| keep speed until the shot (SpeedWant 1.3) | 20 | 11 |
| go for the one on the teammate's tail (TeamSave 0.4, 0.15) | 18, 20 | 11 |
| with one left, one holds outside where it would leave (HoldOut 1,200, 2,000 m) | 22, 23 | 26 |

Kept: speed + scissors + covering the teammate = circle/txr-bfm.txt. Fresh seeds 9600000 and 9700000, 300 fights each before leaving out: 23.5 ±5.2 of 251 that count; radius-fast 17.0 ±4.7 of 250; start.txt 17.3 ±4.4 of 287.
It had 49 fights left out and start.txt 13: its fights run longer, so more reach the SAM sites. The chosen set was the best of three in an earlier 200. WSpeed 12 on top: 22.2, nothing.

Why (`died`, 40 radius jets shot from behind): for 8 s before, the rate jet comes in at about 530 kt on a 300 to 340 kt jet, closing at 75 to 180 m/s, known to it all the time. A break turn only shows it the side of the jet (kills from behind 79 to 37, from the side 32 to 83) and leaves it at about 200 kt.

Trained round 1 (txr-v1.spec, 20 minutes, 18 numbers for speed and defence, half v R22 and half v rate-best-2v2.txt), from circle/txr-bfm2.txt (txr-bfm with r2's 1v1 numbers):
txr-v1.txt 25.7 v R22 and 23.4 v rate-best-2v2, 226 fights each; txr-bfm2 20.6 of 226 and 17.8 of 246. Together 24.6 ±4.0 v 19.2 ±3.6, seeds 9900000 and 9910000, ARENA_CLEAN=1; 148 and 128 of 600 left out.

Round 2 (txr-v2.spec, aim, closing, cutting across): dropped, 21.3 v 24.7 for txr-v1, 224 and 223 fights that count, seeds 9920000.
1v1 numbers whenever no second enemy is near (SoloNear 2,000 / 3,000 / 4,500 m): 21, 23, 18 v 28 without, 119 to 120 and 114 fights. No gain.

What decides a 2v2 now (`died`, radius-best v rate-best, 120 fights that count, seeds 9940000): the first kill. Ours first 42 times, won 39; theirs first 78 times, won 0. With both rate jets alive, 66% of our losses are to the one we were not fighting 5 s before (theirs 21%); both were on the one that died in 57%.
Going for the one attacking the teammate (TeamSave 1e-8 inside 2,500 m: TeamChoose 18.7 swamps a mild one) looked like 31.4 v 20.9 on 95 fights, the best of six. It did not hold.
Round 3 (txr-v3.spec, who to go for, from there) was flat too. Fresh seeds 9960000 and 9970000, v rate-best, TRIAL rate.RollRate=5.24, 300 fights each less those left out:
radius-best 27.5 ±5.7 of 238; TeamSave 24.0 ±5.4 of 243; round 3 22.7 ±5.3 of 241; TeamChoose 4 and TeamSave 0.1 25.3 ±5.5 of 242.
Two rounds in a row without a gain: stopped. radius-best (with txr-v1) stays the best.
## 2027-01-02, radius jet: real BFM, one idea at a time (draws and SAM endings left out)
Michael: fewer sims, real radius fighter BFM, leave out draws and fights lost to SAMs. Everything v the best trained rate jet unless it says R22; 60 to 100 fights an idea (about +-9), 300 to count.
- **1v1, settled about even.** r2 (29 numbers, 45 min from r1) won 66 v b3; b4 is the rate jet's answer. On 028733b the rate jet wins 51.6 +-5.8, two-circle 68, one-circle 26.
- **2v2.** start.txt 16, txr-bfm 22, txr-v1 25, with p1 (numbers for a tail already won) 27.5 v 22.8 on the same 560 fights.
- Lost or gave nothing in 2v2 here: Override at the pass (NoseOn.cs), turning early to face every attacker (FaceUp.cs), a wagon wheel (Wheel.cs: 1 to 20), SideRange breaks, one enemy each (TeamAssign), seeing the second enemy in the look ahead (TeamSee), missiles sooner, later, together, all on the one short of flares, 1v1 numbers while the second enemy is far (SoloFar), the way in higher or wider, Off*/Def* trained 34 min (23.5 v 24.8), missiles and who to go for trained 17 min.
- **The first kill decides it** (thread train-txr): ours first 42 times, won 39; theirs first 78, won 0. Two thirds of the losses are to the rate jet we weren't fighting. Hence `ARENA_FIRST=1`.
- Behind a rate jet: 35 s a fight at 600 to 900 m, just outside the gun, closing at -29 m/s; 388 of 480 chases lost.
- A missile at a rate jet with under 20 flares left kills 58%, under 40 31%, above that about 2%; a shot costs it 26 flares.
- **The jets or the pilots:** both pairs in one airframe (TRIAL both=rate, both=radius) the radius pilots win 94 and 97 of 100. Their rate jet rivals trained for their own jet, and a changed jet can flip Matchup to other rules (MATCH_TODAY=1 holds it), so read it as a direction.
- Jet changes, 100 fights each, WITHOUT MATCH_TODAY, so probably too kind: radius pair's wins 17 today; rate burner -15% 37, rate CD0 +50% 42, radius burner +20% 35, radius lift +15% 51, rate MaxG 8 59, rate lift -15% 43.
- **First kill round (f1), four machines, 32 min each, about 40,000 fights, mean of four answers:** 26 v 28 for its start over 240 fights. Four machines ended far apart on most numbers: the ground is flat there. Six rounds without a gain in 2v2: leveled off.
- **Pooled count, best v best, jets of 9837296 (or 028733b), rate jet's share:** 2v2 76.6 wins (466 fights) / 60 / 47; 1v1 55.2 (567) / 68 / 25.
- **Jet changes again with MATCH_TODAY=1** (120 a size, drag 300), 2v2 wins / two / one, then 1v1 wins: rate CD0 +50% 56 / 50 / 40, 44; rate burner -15% 64 / 54 / 43, 28; radius burner +20% 64 / 53 / 42, 22; radius lift +15% 68 / 55 / 42, 45; rate MaxG 8 63 / 51 / 36, 12. Both in the rate jet 21, both in the radius jet 6 (earlier 6 and 3 without MATCH_TODAY). None opens the circles in 2v2.

## 2027-01-02 04:25 UTC, balance recount for the picture: 500 decided fights a size on release 0.9.3
Michael: fights that end in a draw or a SAM kill are flown again until 500 count. `ARENA_TARGET=500 ARENA_CLEAN=1 BOT_GATES=1 style P12@circle/rate-best.txt P12@circle/radius-best.txt`, main 0327f95 merged, fresh seeds from 31000000 (1v1) and 32000000 (2v2). Rate jet's share:
- 1v1 52.8 ±4.4 wins, two-circle 67 ±2 (1716 gains), one-circle 22 ±3 (833); 31 replaced (14 draws, 17 SAM).
- 2v2 72.6 ±3.9 wins, two-circle 60 ±2 (1633), one-circle 44 ±2 (1682); 149 replaced (1 draw, 148 SAM).
Both sets grew from tuned/R22.txt (Rate 22 and Radius 21, main's Hard bots) by way of circle/start.txt. All bot work is stopped (Michael, 03:50 UTC); this count was the one exception he asked for.

## 2027-01-02 05:10 UTC, the same count on the new jets: branch rate-jet-lift-curve e2d4650 (rate jet's new lift curve, softer stall, Override at 12 g)
Same bots, seeds and rules as the recount above, `MATCH_TODAY=0.9.3`. Holding the matchup changed nothing (20 2v2 fights came out the same to the byte with and without it: the lift at the pull limit is unchanged). Rate jet's share:
- 1v1 49.8 ±4.4 wins (was 52.8), two-circle 68 ±2 (67), one-circle 18 ±2 (22); 97 replaced (18 draws, 79 SAM; was 31). Median fight 307 s, was 243.
- 2v2 69.4 ±4.0 wins (was 72.6), two-circle 55 ±2 (60), one-circle 43 ±2 (44); 166 replaced, all SAM (was 149).
The wins moved within the error; the 2v2 two-circle drop is larger than its stated error. Bots were not trained on these jets.

## The drag: first real 2v2 gain for the radius pair (2027-01-02, 09:25 UTC, branch rate-pair-tactics)

`circle/night/radius-pair-drag.txt` = radius-t3 + `OwnHighVRate=500 OwnTrailVRate=2000 OwnCommit=6000 TXR.DragFor=15 TXR.LockBar=4 TXR.LockOwn=1`. The pair comes in low, the second jet 2 km behind; the first flies straight on for 15 s after the pass (over sooner once nobody chases it), the second shoots who turned after it.

| foe | radius-t3 | drag | fights each |
|---|---|---|---|
| rate-g1 | 14.1 | 41.4 | 220, fresh seeds |
| rate-t3 | 20.7 | 29.3 | 140 |
| rate-pair-lt (lead and trail) | 10.0 | 56.4 | 140 |

Nothing left out. Distance between the two matters: 1.5 km 25, 2 km 41, 2.5 km 31, 3 km 32. Without the drag at 2 km 30. Bait for 5 to 8 s is too short; climbing, diving, burner off: no better.

No gain: keeping missiles for the last duel (LastKeep, ShotRest, 22 ways). The last radius jet starts that duel with 0.5 missiles against 3.4, but loses as often with 2: the second rate jet is already behind it (tool `after`: what follows a 2v2's first kill).

## Radius pair v rate-g4, g3, g2: what its missiles and flares do (2027-01-02, branch rate-pair-tactics)

`spend` radius-g8 v rate-g4, 160 fights: radius missiles 1,149 fired, 106 kills (9%), 27 flares each; 86% of the 58 fired at a jet with fewer than 20 flares left. Rate missiles 353 fired, 202 kills (57%), nearly all from under 700 m, at a radius jet under 0.6 x best turn speed or under 4 g. The pair's eight missiles burn about 216 of the 240 flares: it runs out just before they do.

Radius wins of 100 on radius-g8, pooled over the three foes:
- Flares held once any enemy within 700 m points at us with a lock of 40 (`radius-pair-f1.txt`): 36.9 v 32.4 (268 each), on panel.sh 39.3 v 35.5, worst 25.0 v 23.8 (80 a foe). Small, not proven. In 1v1 flares before a launch change nothing.
- Faster (SpeedWant 1, WSpeed 30): 37.2 v 28.0 on the first 150, then 36.9 v 37.4 on 180 fresh. Both on the jet short of flares (TeamDry 3): 34.2, then 29.4. Missiles kept until it is dry: 21 to 24. No gain.
- Two against one on radius-g5 (HoldOut, Pin., Free., SoloLast 0), 150 each: 20.8 to 26.0 v 26.0. Ways in (drag, trail, wide, stack): 20.7 to 29.3 v 26.0. No gain.

## Radius pair in 2v2 on the new lock and missile (train-txr, 2027-01-02 night)

Sim, wins of 100, fights that end in a draw or by a SAM site left out (3 of 3,000 or fewer a round).

- PlanFirst 5 (a planned move is held 5 s before the jet goes back to chasing): 32.1 v 22.2 and 26.9 v 20.2, 200 fights each, v rate-g1. 3.5, 7 and 10 s give nothing. In every radius set since g3.
- Of five rounds of my own, the first gained. Rounds on all TXR numbers need several machines: 7,000 fights from radius-g5 gave 36.3 v 32.0 (1,200 fresh fights each), 12,800 gave radius-pair-n1.
- `fired` (every missile of each side): at 120 lock or more and over 40 flares left ours kill 6, theirs 73. Theirs are fired from about 450 m at a jet at 160 kt and 2 g, and fly 1.7 s; ours fly 3 s to one at 300 kt and 4 g.
- No gain: Override while flaring (FlareOverSpeed 0), cold engine (ColdLock, ColdCone), SpeedWant, WSpeed and DefSpeed up, WLocked x 8 to 32 (31 v 23 on 120 fights, 31 v 31 on 200 fresh ones), PassOut 1 and -1, TeamSee 8000, TeamSave 0.6, TeamShot 8, TurnShare, SoloLast 0 and 1.
- radius-pair-n2 v rate-g5: first kill 96 ours, 104 theirs; after ours 51 of 96 won, after theirs 1 of 104.
- Trial rule (104 flares, fuse live at 1.75 s), radius-g11 not retrained: 53.3 v rate-g6 (25.0 without it), 60.3 v rate-g3 (31.8), 120 fights each. First kill 145 to 155, and whoever has it wins 116 of 145 (ours) and 129 of 155 (theirs).
