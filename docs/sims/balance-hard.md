# Balance benchmark: Hard bots

![Balance against the goals](balance-hard.svg)

Rate pair against radius pair is the score; the rest is there to check it. The game's own bot matches with nothing set, 1,000 a row, seeds from 300001. ± is the 95% interval, a little too narrow for position gains, since one fight can hold several. What each line means: docs/sim-report.md.

| Rate jet's share | Goal | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|---|
| Fights won | 50% | 47% ±3 (998) | 82% ±2 (978) |  |
| Position gained in two-circle turning | 70% | 63% ±2 (1,733) | 3% ±2 (177) | 62% ±4 (562) |
| Position gained in one-circle turning | 30% | 34% ±2 (2,484) | too few (3) | 68% ±3 (945) |
| Overturns, two-circle |  | 66% ±4 (460) | too few (3) | 58% ±8 (133) |
| Overturns, one-circle |  | 49% ±4 (501) | too few (0) | 27% ±8 (132) |
| Kills of the other type |  | 49% ±2 (2,374) | 82% ±2 (982) | 56% ±3 (976) |
| Fights won, of those that end within 30 s of the first pass |  | 42% ±5 (388) | 86% ±3 (383) |  |
| Fights won, of those that end 30 to 60 s after it |  | 53% ±5 (472) | 74% ±4 (395) |  |
| Fights won, of those that end later |  | 42% ±8 (136) | too few (45) |  |

How to read the last three rows: if the rate jet played the long game, its share would climb from the early fights to the late ones.

| Each jet: rate / radius | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|
| Energy height at the first pass, m | 7619 / 4181 | 8671 / 4571 | 7279 / 4767 |
| Spent 10 s after it | 26% / 26% | 38% / 29% | 21% / 28% |
| Spent 30 s after it | 31% / 34% | 42% / 29% | 39% / 37% |
| Won, by the third that had spent least at 10 s | 56% ±6 (237) / 47% ±6 (237) | 73% ±5 (274) / 30% ±5 (274) |  |
| Won, by the third that had spent most at 10 s | 46% ±6 (237) / 54% ±6 (237) | 84% ±4 (274) / 17% ±4 (274) |  |
| Time from the first pass to its wins, median s | 35 / 33 | 30 / 35 |  |

Gun kills head-on, by either jet: rate pair v radius pair 64% ±2 (2,341), 1v1 97% ±1 (824), mixed pairs 72% ±2 (1,793). Over before a first pass: 1v1 16%, pairs 0%. Position gained in the pairs' fights with the two not both turning level, in neither row above: 330.
