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
