# Balance benchmark: Hard bots

![Balance against the goals](balance-hard.svg)

Rate pair against radius pair is the score; the rest is there to check it. The game's own bot matches with nothing set, 1,000 a row, seeds from 300001. ± is the 95% interval, a little too narrow for position gains, since one fight can hold several. What each line means: docs/sim-report.md.

| Rate jet's share | Goal | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|---|
| Fights won | 50% | 49% ±3 (1,000) | 78% ±3 (1,000) |  |
| Position gained in two-circle turning | 70% | 62% ±2 (1,696) | 3% ±3 (202) | 60% ±4 (565) |
| Position gained in one-circle turning | 30% | 35% ±2 (2,525) | too few (4) | 68% ±3 (924) |
| Overturns, two-circle |  | 65% ±4 (463) | too few (4) | 48% ±9 (113) |
| Overturns, one-circle |  | 44% ±4 (503) | too few (0) | 27% ±8 (131) |
| Kills of the other type |  | 50% ±2 (2,370) | 78% ±3 (982) | 56% ±3 (1,000) |
| Fights won, of those that end within 30 s of the first pass |  | 50% ±5 (381) | 81% ±4 (376) |  |
| Fights won, of those that end 30 to 60 s after it |  | 50% ±5 (474) | 69% ±4 (429) |  |
| Fights won, of those that end later |  | 45% ±8 (143) | too few (37) |  |

How to read the last three rows: if the rate jet played the long game, its share would climb from the early fights to the late ones.

| Each jet: rate / radius | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|
| Energy height at the first pass, m | 7617 / 4193 | 8653 / 4555 | 7252 / 4733 |
| Spent 10 s after it | 26% / 26% | 38% / 29% | 21% / 27% |
| Spent 30 s after it | 32% / 36% | 42% / 28% | 41% / 40% |
| Won, by the third that had spent least at 10 s | 61% ±6 (240) / 48% ±6 (240) | 70% ±5 (279) / 33% ±6 (279) |  |
| Won, by the third that had spent most at 10 s | 46% ±6 (240) / 49% ±6 (240) | 76% ±5 (279) / 27% ±5 (279) |  |
| Time from the first pass to its wins, median s | 33 / 34 | 30 / 35 |  |

Gun kills head-on, by either jet: rate pair v radius pair 63% ±2 (2,321), 1v1 96% ±1 (819), mixed pairs 70% ±2 (1,781). Over before a first pass: 1v1 16%, pairs 0%. Position gained in the pairs' fights with the two not both turning level, in neither row above: 322.
