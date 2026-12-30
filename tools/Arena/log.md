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

## The look ahead helper (branch bots-lookahead, 2026-12-30)
All wins ± are 95%. `Arena story`, `aim` and `think` are new modes.
- What decides fights (story, S11 v itself, 300 a pairing): about 85% of gun hits are nose to nose; somebody dies in the first pass in 48% (RR), 38% (XX), 33% (RX) of fights; 40 health ahead after it wins 85 to 90%.
- The look ahead as a game of two (gens/L1, Deep.cs): each plan flown against 8 or 16 enemy answers, both jets moving, answers weighed by how good they are for the enemy and by what it did so far.
  Untuned on S11's numbers: level or worse. Polishing the best plan (clock, depth, length, what comes after): -13.8 ±5.8 in RR. Tuned for XR (27 rounds of 480 fights; the old look ahead, 21 rounds, from the same start), seeds 1,315,000,
  800 each: v G11-mixed 40.5 ±3.4 (old 40.4 ±3.4), v S10 50.3 ±3.6 (old 56.1 ±3.5). No gain, 3 times the thinking time. Not compared after tuning in RR, XX or RX.
- An S11-like enemy whose move is told to us (a cheat, only to measure): 65.0 ±6.7 of 120 in RR, no gain in XR. So guessing the enemy better has a low ceiling.
- A picture of how rolls and pulls build up that is a third nearer the truth: no gain (120 a pairing). Looking 5.5 or 7.5 s ahead: worse (-6 to -27, RR and XX).
- Refusing the head-on pass (gens/L1 Joust): damage in it drops from about 65% of health to 15, but RR 42 to 47 of 180, and XR v G11-mixed 2 to 9 of 200 (26 without). Breaking off in the last 300 to 600 m: 25 to 35 against 33.
- Numbers of its own for the hands while the gun is nearly on (gens/L2): V G11 52.4 ±1.3 of 3,000 (seeds 1,310,000), 4v4 60.5 ±4.9 of 200. On G12 (tuned/L2-shot12.txt, RR XX RX only): 1v1 50.6 ±1.3 of 3,000
  (seeds 1,320,000; a quick look had said XX 55.6 ±2.3), 2v2 51.8 ±4.4 of 400, 4v4 60.0 ±5.3 of 240 (1,323,000) and the line below.
- 4v4 again, 600 matches from 1,325,000: 62.0 ±3.7 v G12. Thinking: 0.03 to 0.07% of one core a bot, as P12; L1's look ahead 0.13%. Not yet the 2,000 team matches the promotion rule asks for.
