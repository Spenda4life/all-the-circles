# Balance benchmark: Hard bots

![Balance against the goals](balance-hard.svg)

Rate pair against radius pair is the score; the rest is there to check it. The game's own bot matches with nothing set, 1,000 a row, seeds from 300001. ± is the 95% interval, a little too narrow for position gains, since one fight can hold several. What each line means: docs/sim-report.md.

| Rate jet's share | Goal | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|---|
| Fights won | 50% | 73% ±3 (1,000) | 49% ±3 (1,000) |  |
| Position gained in two-circle turning | 70% | 58% ±2 (4,116) | 24% ±1 (8,210) | 49% ±3 (1,413) |
| Position gained in one-circle turning | 30% | 36% ±1 (4,312) | 24% ±1 (5,879) | 50% ±2 (1,750) |
| Overturns, two-circle |  | 67% ±2 (1,803) | 50% ±2 (3,742) | 50% ±4 (513) |
| Overturns, one-circle |  | 35% ±2 (1,563) | 47% ±2 (2,766) | 21% ±4 (512) |
| Kills of the other type |  | 67% ±2 (2,262) | 49% ±3 (804) | 54% ±3 (1,153) |
| Fights won, of those that end within 30 s of the first pass |  | too few (41) | too few (5) |  |
| Fights won, of those that end 30 to 60 s after it |  | 74% ±5 (306) | too few (15) |  |
| Fights won, of those that end later |  | 71% ±3 (647) | 49% ±3 (980) |  |

How to read the last three rows: if the rate jet played the long game, its share would climb from the early fights to the late ones.

| Each jet: rate / radius | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|
| Energy height at the first pass, m | 9761 / 6202 | 8317 / 5879 | 7747 / 3870 |
| Spent 10 s after it | 18% / 31% | 2% / 24% | 20% / 33% |
| Spent 30 s after it | 34% / 41% | 18% / 41% | 55% / 51% |
| Won, by the third that had spent least at 10 s | 74% ±5 (301) / 27% ±5 (301) | 50% ±5 (333) / 52% ±5 (333) |  |
| Won, by the third that had spent most at 10 s | 76% ±5 (301) / 25% ±5 (301) | 48% ±5 (333) / 49% ±5 (333) |  |
| Time from the first pass to its wins, median s | 75 / 96 | 316 / 344 |  |

Gun kills head-on, by either jet: rate pair v radius pair 9% ±2 (1,047), 1v1 7% ±2 (503), mixed pairs 11% ±2 (912). Over before a first pass: 1v1 0%, pairs 1%. Position gained in the pairs' fights with the two not both turning level, in neither row above: 1,011.
