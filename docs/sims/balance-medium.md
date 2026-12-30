# Balance benchmark: Medium bots

![Balance against the goals](balance-medium.svg)

Rate pair against radius pair is the score; the rest is there to check it. The game's own bot matches with nothing set, 300 a row, seeds from 300001. ± is the 95% interval, a little too narrow for position gains, since one fight can hold several. What each line means: docs/sim-report.md.

| Rate jet's share | Goal | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|---|
| Fights won | 50% | 64% ±5 (300) | 57% ±6 (300) |  |
| Position gained in two-circle turning | 70% | 38% ±3 (852) | 35% ±5 (306) | 38% ±5 (353) |
| Position gained in one-circle turning | 30% | 33% ±3 (807) | 33% ±6 (252) | 31% ±5 (344) |
| Overturns, two-circle |  | 52% ±6 (261) | 58% ±9 (107) | 52% ±9 (128) |
| Overturns, one-circle |  | 53% ±6 (279) | 59% ±11 (79) | 53% ±11 (80) |
| Kills of the other type |  | 60% ±4 (669) | 58% ±6 (294) | 32% ±5 (333) |
| Fights won, of those that end within 30 s of the first pass |  | too few (12) | too few (40) |  |
| Fights won, of those that end 30 to 60 s after it |  | 64% ±11 (75) | 48% ±11 (79) |  |
| Fights won, of those that end later |  | 63% ±7 (211) | 69% ±7 (162) |  |

How to read the last three rows: if the rate jet played the long game, its share would climb from the early fights to the late ones.

| Each jet: rate / radius | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|
| Energy height at the first pass, m | 10208 / 7570 | 11613 / 8675 | 8454 / 7562 |
| Spent 10 s after it | 19% / 26% | 22% / 27% | 17% / 22% |
| Spent 30 s after it | 24% / 28% | 27% / 23% | 16% / 37% |
| Won, by the third that had spent least at 10 s | 68% ±9 (95) / 37% ±10 (95) | 58% ±10 (93) / 45% ±10 (93) |  |
| Won, by the third that had spent most at 10 s | 68% ±9 (95) / 39% ±10 (95) | 46% ±10 (93) / 38% ±10 (93) |  |
| Time from the first pass to its wins, median s | 78 / 89 | 89 / 52 |  |

Gun kills head-on, by either jet: rate pair v radius pair 18% ±6 (184), 1v1 21% ±10 (58), mixed pairs 39% ±6 (273). Over before a first pass: 1v1 6%, pairs 1%. Position gained in the pairs' fights with the two not both turning level, in neither row above: 716.
