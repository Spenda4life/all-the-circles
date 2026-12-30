# Balance benchmark: Hard bots

![Balance against the goals](balance-hard.svg)

Rate pair against radius pair is the score; the rest is there to check it. The game's own bot matches with nothing set, 1,000 a row, seeds from 300001. ± is the 95% interval, a little too narrow for position gains, since one fight can hold several. What each line means: docs/sim-report.md.

| Rate jet's share | Goal | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|---|
| Fights won | 50% | 70% ±3 (995) | 76% ±3 (923) |  |
| Position gained in two-circle turning | 70% | 60% ±2 (4,050) | 4% ±2 (638) | 55% ±3 (1,306) |
| Position gained in one-circle turning | 30% | 41% ±1 (4,995) | too few (13) | 55% ±2 (1,662) |
| Overturns, two-circle |  | 65% ±2 (1,486) | too few (25) | 52% ±5 (442) |
| Overturns, one-circle |  | 48% ±2 (2,000) | too few (0) | 34% ±4 (583) |
| Kills of the other type |  | 68% ±2 (2,178) | 76% ±3 (925) | 53% ±3 (784) |
| Fights won, of those that end within 30 s of the first pass |  | too few (15) | too few (1) |  |
| Fights won, of those that end 30 to 60 s after it |  | 79% ±4 (341) | 82% ±6 (184) |  |
| Fights won, of those that end later |  | 66% ±4 (639) | 68% ±4 (587) |  |

How to read the last three rows: if the rate jet played the long game, its share would climb from the early fights to the late ones.

| Each jet: rate / radius | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|
| Energy height at the first pass, m | 7623 / 4184 | 8661 / 4568 | 7277 / 4766 |
| Spent 10 s after it | 26% / 26% | 38% / 29% | 21% / 28% |
| Spent 30 s after it | 31% / 36% | 44% / 31% | 40% / 43% |
| Won, by the third that had spent least at 10 s | 74% ±5 (327) / 27% ±5 (327) | 67% ±6 (257) / 35% ±6 (257) |  |
| Won, by the third that had spent most at 10 s | 70% ±5 (327) / 35% ±5 (327) | 73% ±5 (257) / 22% ±5 (257) |  |
| Time from the first pass to its wins, median s | 66 / 76 | 75 / 84 |  |

Gun kills head-on, by either jet: rate pair v radius pair 47% ±2 (1,772), 1v1 80% ±3 (626), mixed pairs 39% ±3 (1,431). Over before a first pass: 1v1 15%, pairs 0%. Position gained in the pairs' fights with the two not both turning level, in neither row above: 704.
