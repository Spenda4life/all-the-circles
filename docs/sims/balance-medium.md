# Balance benchmark: Medium bots

![Balance against the goals](balance-medium.svg)

Rate pair against radius pair is the score; the rest is there to check it. The game's own bot matches with nothing set, 300 a row, seeds from 300001. ± is the 95% interval, a little too narrow for position gains, since one fight can hold several. What each line means: docs/sim-report.md.

| Rate jet's share | Goal | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|---|
| Fights won | 50% | 52% ±6 (300) | 45% ±6 (300) |  |
| Position gained in two-circle turning | 70% | 37% ±3 (787) | 40% ±6 (244) | 37% ±5 (350) |
| Position gained in one-circle turning | 30% | 30% ±3 (806) | 25% ±5 (247) | 35% ±5 (365) |
| Overturns, two-circle |  | 54% ±6 (259) | 60% ±10 (88) | 48% ±9 (110) |
| Overturns, one-circle |  | 47% ±6 (234) | 43% ±11 (74) | 53% ±10 (101) |
| Kills of the other type |  | 50% ±4 (659) | 44% ±6 (295) | 36% ±5 (375) |
| Fights won, of those that end within 30 s of the first pass |  | too few (16) | 15% ±9 (55) |  |
| Fights won, of those that end 30 to 60 s after it |  | 54% ±11 (84) | 44% ±11 (77) |  |
| Fights won, of those that end later |  | 50% ±7 (197) | 53% ±8 (152) |  |

How to read the last three rows: if the rate jet played the long game, its share would climb from the early fights to the late ones.

| Each jet: rate / radius | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|
| Energy height at the first pass, m | 10272 / 7616 | 11749 / 8779 | 8506 / 7576 |
| Spent 10 s after it | 20% / 26% | 22% / 27% | 17% / 23% |
| Spent 30 s after it | 23% / 27% | 26% / 22% | 14% / 35% |
| Won, by the third that had spent least at 10 s | 61% ±10 (93) / 44% ±10 (93) | 39% ±10 (94) / 47% ±10 (94) |  |
| Won, by the third that had spent most at 10 s | 40% ±10 (93) / 62% ±10 (93) | 44% ±10 (94) / 71% ±9 (94) |  |
| Time from the first pass to its wins, median s | 75 / 78 | 79 / 51 |  |

Gun kills head-on, by either jet: rate pair v radius pair too few (42), 1v1 too few (14), mixed pairs 38% ±10 (82). Over before a first pass: 1v1 5%, pairs 1%. Position gained in the pairs' fights with the two not both turning level, in neither row above: 743.
