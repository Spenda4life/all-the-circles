# Jet balance with the evolved bots (2026-12-30)

Branch bots-balance, for measuring only: not for main. No jet was changed. Game: one-bullet gun, 2 NM awareness, weightless missiles.
Hard = generation 15 (P12@tuned/G15.txt, the ported bot flies all 60 check fights the same as the arena's). Medium = main's Hard of before. Every number is the rate jet's share of wins.

| Benchmark | Unrestricted | Two-circle | One-circle | Fights a row |
|---|---|---|---|---|
| Goal | 50 | 70 | 30 | |
| Hard, generation 15 | 34 ±2 | 88 ±1 | 62 ±2 | 3,000 |
| Medium | 60 ±3 | 85 ±2 | 29 ±3 | 1,000 |
| Hard, generation 17 (1,500 in the circle rows, fresh seeds from 120001) | 80 ±1 | 85 ±2 | 25 ±2 | 3,000 |
| Hard, generation 14, old gun by distance | 61 ±2 | 67 ±2 | 57 ±2 | 3,000 |

**How the circle rows are made.** The evolved bots ignore a set circle: inside 2.7 km they fly their look ahead, which knows nothing of `SetWay`. The Hard circle rows here have a hook (`TRIAL_HOLD=1`)
that keeps the look ahead to the set way round. So they show the jets and bots held to a circle, not how these bots fight. As always only fights whose first turn went as set are scored (74% here).

See below for why generation 15's one-circle row misleads.

**Do fights still sort into circles?** Only partly. With generation 15, 26% of free fights end before the first pass, nearly all by missile, and the radius jet wins 78% of them. Of the rest about 2% start two-circle.
With generation 13 on the first distance gun 58% ended before the pass.

## What happens in the restricted one-circle fights (added later the same day)
**Generation 15's 62 is largely the restriction's doing, not the jets'.** Same jets, 1,500 fights a row, fights whose first turn went one-circle, rate jet's share:

| Generation 15 | Rate jet |
|---|---|
| nothing set (98% of fights with a clear first turn go one-circle anyway) | 35 ±3 |
| only the first turn set | 56 ±3 |
| set and held (TRIAL_HOLD=1) | 63 ±3 |
| only the rate jet held / only the radius jet held | 50 ±3 / 70 ±4 |

- How they are won: guns (97%), 95% of those kills head-on. Both jets come round nose to nose about 8 s after the pass, and the kill comes about 23 s after it. A clean shot at a jet that isn't pointing back happens in
  fewer than 1 fight in 10. So it is a second head-on gun pass, not a win by turning. Why the radius jet loses that pass when steered is not known.
- Medium, held: 29 ±2. The kill comes 127 s after the pass and 59% are head-on, so there the turning counts.
- Generation 17, held: 25 ±2; only the first turn set: 45 ±3. So with the same jets the held row went from 63 to 25 in two generations. (`one-circle-from-above.png` in the project files: one seed, held and free.)

## A better benchmark?
Michael asked for unrestricted at 50/50 first, then whether each jet gains an advantage in its own kind of fight. Unrestricted fights only, by the way the first turn went (both ends of a row are the same run):

| Bots | Unrestricted, rate jet | Go one-circle by themselves | Radius jet wins those | Go two-circle | Rate jet wins those |
|---|---|---|---|---|---|
| Goal | 50 | | 70 | | 70 |
| Generation 15 | 34 ±2 | 98% | 65 ±3 | 2% | too few (31 to 53 fights) |
| Generation 17 | 80 ±1 | 1% | too few (19) | 99% | 77 ±2 |
| Medium | 61 ±2 | 52% | 39 ±4 | 48% | 63 ±4 |

So report three things from free fights: wins, how often each kind happens, and who wins each kind. When nearly all fights are one kind the other can't be read, and that is itself the finding: one jet always gets its fight.
Shares are of decided fights with a clear first turn; fights ended before the pass count only in the first column. The bots choose the kind, so a split doesn't prove cause. The held rows stay useful as a check on the kind that doesn't happen.

**Tried and dropped:** who gets the nose back on first after each pass, by 30 deg or more. In generation 15 each jet had about 7 in 10 of the leads in its own kind and the leader won 73% of one-circle fights.
In generation 17 the radius jet had 80% of the leads in two-circle turns, yet the rate jet won 72% of those fights, so a lead doesn't mean an advantage there.

## Jets or training?
| Rate jet's share, 1v1, 1,000 fights | G14g (interim) | G14 | G15 |
|---|---|---|---|
| The two jets as they are | 75 | 63 | 34 |
| Both seats the rate jet's airframe | 59 | 71 | 59 |
| Both seats the radius jet's airframe | 79 | 74 | 71 |
| Airframes swapped | 46 | 54 | 49 |
| One pilot in both jets: RR / RX / XR / XX numbers | 46 / 83 / 53 / 49 | 36 / 86 / 24 / 35 | 25 / 84 / 20 / 25 |

- 1v1: the share went 75, 63, 34 within three sets of bots on the same two jets (the gun changed too, between G14 and G15). With one airframe in both seats the rate jet's pilot still wins 59 to 79,
  so its training is ahead. The pilot numbers don't add up with the jet's: each set suits its own jet, and one pilot in both jets gives 20 to 84 by whose numbers they are.
  So 1v1 says little about the jets until both sides stop improving. Pilots crossed (raw/cross14.txt, 200 fights a cell): a rate pilot's row moves up to 70 points by the radius pilot it meets.
- Teams, one kind of jet per team: the rate jets win whoever flies them.

| Rate jets' share | 2v2 (600 matches) | 4v4 (300 matches) |
|---|---|---|
| Medium-level bot (Gen1) | 71 ±4 | 82 ±4 |
| G15's RR numbers in both jets | 54 ±4 | 78 ±5 |
| G15's XX numbers in both jets | 53 ±4 | 72 ±5 |
| G15 | 66 ±4 | 80 ±5 |
| G15, both teams in the rate jet's airframe | | 41 ±6 |

  The G14 run gave 88 ±4 in 4v4, and 51 ±7 and 54 ±7 with one airframe on both teams. So in 4v4 the edge is the jet's own. The game draws mixed teams, so this shows only when a team picks its jets.

## Jet changes tried (bots not trained again)
G15, 1v1 of 800 fights (±3) and 4v4 of 200 (±5 to 7). Unchanged: 35 and 81.

| Change | 1v1 | 4v4 |
|---|---|---|
| rate jet thrust -20% | 30 | 68 |
| radius jet thrust +20% | 35 | 71 |
| rate jet g limit 10.5 to 8 | 30 | 62 |
| radius jet g limit 6.5 to 8.5 | 25 | 60 |
| rate jet wing -15% | 30 | 66 |
| rate jet wing +15% | 49 | 86 |
| radius jet wing -15% | 53 | 81 |
| rate jet turn drag +40% | 34 | 76 |
| radius jet turn drag -30% | 36 | 72 |

Radius jet's wing on fresh seeds (90001), free / two-circle / one-circle, 1,000 fights a row for Hard and 500 for Medium:

| Wing | Hard | Medium |
|---|---|---|
| as it is | 33 / 88 / 61 | 65 / 81 / 30 |
| -8% | 43 / 92 / 64 | 69 / 89 / 28 |
| -15% | 55 / 93 / 80 | 66 / 87 / 31 |

So the smallest single change that evens Hard 1v1 is about 12% less wing on the radius jet (read off between -8 and -15, not flown). **Not recommended**: it takes the radius jet's one circle away (80 against a goal of 30), does nothing
for Medium or 4v4, and answers a number that moved 40 points today through the bots and the gun. No change tried helps 1v1 and 4v4 together: what lifts the rate jet in 1v1 leaves it as strong or stronger in teams.

## Flying it again
`python3 tools/Arena/port.py P12 <numbers> .` then `python3 tools/Arena/balance_hooks.py`; changes to a jet come from TRIAL (tools/Arena/Trial.cs). Commands: raw/m4.sh and m5.sh. Files in raw/: gens, cross-new, sep and jets are from earlier builds today.
