# Balance benchmark: Medium bots

![Balance against the goals](balance-medium.svg)

Rate pair against radius pair is the score; the rest is there to check it. The game's own bot matches with nothing set, 300 a row, seeds from 300001. ± is the 95% interval, a little too narrow for position gains, since one fight can hold several. What each line means: docs/sim-report.md.

| Rate jet's share | Goal | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|---|
| Fights won | 50% | 36% ±5 (300) | 33% ±5 (300) |  |
| Position gained in two-circle turning | 70% | 38% ±4 (691) | 26% ±5 (250) | 46% ±5 (389) |
| Position gained in one-circle turning | 30% | 28% ±3 (684) | 24% ±5 (233) | 40% ±5 (391) |
| Overturns, two-circle |  | 51% ±7 (216) | 55% ±12 (71) | 51% ±8 (142) |
| Overturns, one-circle |  | 35% ±7 (179) | 49% ±12 (63) | 44% ±9 (108) |
| Kills of the other type |  | 38% ±4 (672) | 32% ±5 (296) | 38% ±5 (377) |
| Fights won, of those that end within 30 s of the first pass |  | too few (27) | 5% ±5 (73) |  |
| Fights won, of those that end 30 to 60 s after it |  | 33% ±10 (93) | 32% ±11 (72) |  |
| Fights won, of those that end later |  | 35% ±7 (175) | 46% ±9 (131) |  |

How to read the last three rows: if the rate jet played the long game, its share would climb from the early fights to the late ones.

| Each jet: rate / radius | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|
| Energy height at the first pass, m | 9385 / 7590 | 10732 / 8821 | 8226 / 7584 |
| Spent 10 s after it | 21% / 26% | 23% / 29% | 19% / 24% |
| Spent 30 s after it | 27% / 28% | 29% / 26% | 21% / 42% |
| Won, by the third that had spent least at 10 s | 40% ±10 (86) / 66% ±10 (86) | 34% ±10 (92) / 68% ±9 (92) |  |
| Won, by the third that had spent most at 10 s | 34% ±10 (86) / 71% ±10 (86) | 27% ±9 (92) / 66% ±10 (92) |  |
| Time from the first pass to its wins, median s | 66 / 69 | 91 / 44 |  |

Gun kills head-on, by either jet: rate pair v radius pair 2% ±3 (57), 1v1 too few (12), mixed pairs 28% ±9 (86). Over before a first pass: 1v1 8%, pairs 2%. Position gained in the pairs' fights with the two not both turning level, in neither row above: 611.
