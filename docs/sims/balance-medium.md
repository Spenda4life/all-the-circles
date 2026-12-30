# Balance benchmark: Medium bots

![Balance against the goals](balance-medium.svg)

Rate pair against radius pair is the score; the rest is there to check it. The game's own bot matches with nothing set, 300 a row, seeds from 300001. ± is the 95% interval, a little too narrow for position gains, since one fight can hold several. What each line means: docs/sim-report.md.

| Rate jet's share | Goal | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|---|
| Fights won | 50% | 54% ±6 (300) | 48% ±6 (300) |  |
| Position gained in two-circle turning | 70% | 38% ±3 (1,071) | 42% ±5 (344) | 40% ±4 (486) |
| Position gained in one-circle turning | 30% | 33% ±3 (1,026) | 27% ±5 (297) | 36% ±4 (456) |
| Overturns, two-circle |  | 54% ±5 (409) | 63% ±8 (147) | 50% ±7 (195) |
| Overturns, one-circle |  | 47% ±5 (372) | 39% ±10 (97) | 53% ±8 (142) |
| Kills of the other type |  | 51% ±4 (656) | 48% ±6 (292) | 39% ±5 (349) |
| Fights won, of those that end within 30 s of the first pass |  | too few (8) | too few (38) |  |
| Fights won, of those that end 30 to 60 s after it |  | 50% ±13 (56) | 42% ±11 (72) |  |
| Fights won, of those that end later |  | 54% ±6 (233) | 58% ±7 (171) |  |

How to read the last three rows: if the rate jet played the long game, its share would climb from the early fights to the late ones.

| Each jet: rate / radius | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|
| Energy height at the first pass, m | 10257 / 7575 | 11716 / 8666 | 8446 / 7571 |
| Spent 10 s after it | 19% / 26% | 23% / 27% | 17% / 23% |
| Spent 30 s after it | 23% / 27% | 26% / 22% | 14% / 37% |
| Won, by the third that had spent least at 10 s | 57% ±10 (95) / 40% ±10 (95) | 48% ±10 (93) / 47% ±10 (93) |  |
| Won, by the third that had spent most at 10 s | 52% ±10 (95) / 52% ±10 (95) | 47% ±10 (93) / 59% ±10 (93) |  |
| Time from the first pass to its wins, median s | 104 / 97 | 109 / 58 |  |

Gun kills head-on, by either jet: rate pair v radius pair 7% ±6 (74), 1v1 too few (17), mixed pairs 31% ±7 (147). Over before a first pass: 1v1 6%, pairs 1%. Position gained in the pairs' fights with the two not both turning level, in neither row above: 976.
