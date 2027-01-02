# Game changes on the pull gates (2027-01-01)

Sim only, nothing in the game. Main's jets with the Rate / Radius gates (PRs 337, 338). 300 fights a cell, both seats. Numbers are the
rate jet's: wins, positions gained in two-circle and in one-circle turns, of 100. Error about 5 on wins (3 to 6), 3 on circles.
Goals: 50 / 70 or more / 30 or less. None of these bots was trained on the changes. Raw lines: gates.txt.

## Confirmed on fresh fights (seeds from 760001)

| Change | 2v2, bots S | 2v2, bots A | 1v1, bots S |
| --- | --- | --- | --- |
| Today | 84 / 48 / 44 | 87 / 50 / 46 (seeds 750001) | 77 / 29 / 22 |
| Gun 1,200 m + radius jet 6 missiles | 56 / 46 / 42 | 61 / 45 / 44 | 47 / 28 / 21 |
| Three jet changes + gun 1,200 m | 84 / 61 / 44 | 83 / 61 / 43 | 84 / 35 / 34 |
| Three jet changes + gun + 6 missiles | 74 / 57 / 42 | 82 / 61 / 43 | 81 / 35 / 34 |

The three jet changes: rate jet may pull 11 g (9.5 today); a fast, hard turn costs the radius jet more speed
(`radius.FastTurnDrag=1`); its full pull goes to Radius at any speed up to its Rate gate (`radius.GateSwitch=1`).
Alone in 1v1: 89 / 35 / 32. Bots S and A: start.txt, and start with the trained radius pair and cold merge.
With a longer gun, every GunRange line in the bots' file was raised to match.

**Michael, 2027-01-02: no gun changes, and missiles stay 4 each.** The rows with the longer gun or 6 missiles are a record only.

## Screened once (bots S, seeds from 750001, chosen from, so a little flattering)

| Change | 2v2 |
| --- | --- |
| Today | 82 / 46 / 43 |
| Rate jet: fast turns cost speed (0.1) | 55 / 26 / 33 |
| Radius switch 1 | 79 / 43 / 43 |
| Rate jet 11 g | 86 / 54 / 49 |
| Radius jet: fast turns cost speed (1) | 94 / 60 / 50 |
| Same + switch 1 | 94 / 59 / 48 |
| Same + switch 1 + rate jet 11 g | 94 / 60 / 42 |
| Radius InducedDrag 0.35 | 94 / 58 / 51 |
| Rate jet 11 g + its fast turns cost speed (0.1) | 55 / 26 / 38 |
| Each jet always on its own gate | 77 / 42 / 40 |
| Same + rate jet 11 g | 86 / 52 / 46 |
| Same + 11 g + radius fast turns cost speed (1) | 92 / 58 / 41 |
| Same + gun 1,200 m | 79 / 58 / 41 |
| Same + gun + rate fast turns cost speed (0.05) | 69 / 46 / 43 |
| Stronger: 13 g, radius 3, gun 1,200 m | 91 / 61 / 52 |
| Rate jet always on Rate | 78 / 46 / 43 |

## What it says

- On the burner at 8,000 ft the rate jet can't slow to its gate (552 kt) from a fast pass: at 600 kt and 9.5 g it still gains speed.
  Above its gate the g limit sets its turn, so it turns no faster than the radius jet.
- Most changes move both circles together. The widest gap is about 17 to 18 points; stronger doses don't widen it.
- On paper (two scripted jets, no bots) today's rate jet leads two-circle and the radius jet one-circle after most fast passes, and
  11 g makes two-circle clearly the rate jet's. The bots turn little of that into positions, so training on the changed jets is the next test.
- Changes to who can shoot move wins and leave the circles alone.

## Bots trained on the three jet changes (2027-01-02, no weapon changes)

Rate pair 48 minutes (9,000 fights), then radius pair against it 31 minutes (8,000, stopped once flat). Wins and each jet's own
circle counted in training. Then 340 fresh 2v2s a row (seeds from 770000001), rate jet's wins / two-circle / one-circle.
The radius pair starts from circle/radius-best.txt. Files and raw lines: tools/Arena/change2/.

| Bots | Three jet changes | Today's jets |
| --- | --- | --- |
| Neither trained | 91 / 62 / 50 | 80 / 42 / 46 |
| Rate pair trained | 94 / 63 / 51 | 68 / 45 / 40 |
| Radius pair trained | not counted | 72 / 43 / 36 |
| Both trained | 96 / 63 / 53 | 63 / 45 / 32 |

- Training did not open the gap: two-circle stays at 63, one-circle at 53, and the rate jet wins nearly everything. The three changes are out.
- The rate pair's training score rose from 88 to 109, but the fresh count shows little of it in two-circle.
- The trained radius pair does better in one-circle on today's jets (46 to 36) though it never trained on them. Rewarding each
  jet's own circle in training looks worth trying there.

## The one-circle score on today's jets (2027-01-02): no gain

Radius pair, 44 minutes (about 6,000 fights), 16 numbers, one-circle gains in the score, fights a SAM site decided left out. Flat.
The trained numbers put on the newest radius pair (circle/radius-best.txt), main 028733b, about 310 fresh 2v2s a cell (seeds from
780000001), rate jet's wins / two-circle / one-circle:

| Rate pair | Newest radius pair | With the trained numbers |
| --- | --- | --- |
| circle/rate-best.txt | 78 / 60 / 46 | 72 / 63 / 47 |
| R22 | 79 / 62 / 44 | 78 / 62 / 45 |

Wins 3 points lower over both, within luck (about 5); one-circle no better. So the gain seen in txr1.txt did not repeat.
