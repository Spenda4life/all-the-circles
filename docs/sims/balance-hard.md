# Balance benchmark: Hard bots

![Balance against the goals](balance-hard.svg)

Rate pair against radius pair is the score; the rest is there to check it. The game's own bot matches with nothing set, 1,000 a row, seeds from 300001. ± is the 95% interval, a little too narrow for position gains, since one fight can hold several. What each line means: docs/sim-report.md.

| Rate jet's share | Goal | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|---|
| Fights won | 50% | 67% ±3 (997) | 89% ±2 (972) |  |
| Position gained in two-circle turning | 70% | 62% ±2 (3,619) | 3% ±1 (490) | 54% ±3 (1,204) |
| Position gained in one-circle turning | 30% | 38% ±1 (4,436) | too few (12) | 53% ±2 (1,599) |
| Overturns, two-circle |  | 67% ±3 (1,284) | too few (13) | 45% ±5 (360) |
| Overturns, one-circle |  | 46% ±2 (1,607) | too few (2) | 29% ±4 (490) |
| Kills of the other type |  | 66% ±2 (2,196) | 89% ±2 (971) | 50% ±3 (938) |
| Fights won, of those that end within 30 s of the first pass |  | too few (25) | too few (22) |  |
| Fights won, of those that end 30 to 60 s after it |  | 74% ±4 (478) | 93% ±2 (431) |  |
| Fights won, of those that end later |  | 59% ±4 (494) | 72% ±5 (263) |  |

How to read the last three rows: if the rate jet played the long game, its share would climb from the early fights to the late ones.

| Each jet: rate / radius | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|
| Energy height at the first pass, m | 7627 / 4187 | 8654 / 4637 | 6910 / 4839 |
| Spent 10 s after it | 26% / 26% | 39% / 30% | 21% / 26% |
| Spent 30 s after it | 32% / 35% | 43% / 31% | 41% / 43% |
| Won, by the third that had spent least at 10 s | 70% ±5 (327) / 27% ±5 (327) | 81% ±5 (238) / 21% ±5 (238) |  |
| Won, by the third that had spent most at 10 s | 69% ±5 (327) / 40% ±5 (327) | 89% ±4 (238) / 10% ±4 (238) |  |
| Time from the first pass to its wins, median s | 56 / 70 | 47 / 71 |  |

Gun kills head-on, by either jet: rate pair v radius pair 50% ±3 (1,156), 1v1 74% ±5 (257), mixed pairs 38% ±3 (1,140). Over before a first pass: 1v1 26%, pairs 0%. Position gained in the pairs' fights with the two not both turning level, in neither row above: 621.
