# Balance benchmark: Medium bots

![Balance against the goals](balance-medium.svg)

Rate pair against radius pair is the score; the rest is there to check it. The game's own bot matches with nothing set, 300 a row, seeds from 300001. ± is the 95% interval, a little too narrow for position gains, since one fight can hold several. What each line means: docs/sim-report.md.

| Rate jet's share | Goal | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|---|
| Fights won | 50% | 59% ±6 (300) | 52% ±6 (300) |  |
| Position gained in two-circle turning | 70% | 38% ±3 (838) | 40% ±6 (282) | 41% ±5 (362) |
| Position gained in one-circle turning | 30% | 31% ±3 (852) | 25% ±5 (252) | 29% ±5 (350) |
| Overturns, two-circle |  | 56% ±6 (291) | 65% ±9 (110) | 57% ±9 (129) |
| Overturns, one-circle |  | 45% ±6 (255) | 43% ±11 (72) | 50% ±10 (90) |
| Kills of the other type |  | 56% ±4 (665) | 52% ±6 (294) | 34% ±5 (324) |
| Fights won, of those that end within 30 s of the first pass |  | too few (16) | too few (41) |  |
| Fights won, of those that end 30 to 60 s after it |  | 61% ±11 (77) | 47% ±10 (87) |  |
| Fights won, of those that end later |  | 56% ±7 (204) | 64% ±8 (153) |  |

How to read the last three rows: if the rate jet played the long game, its share would climb from the early fights to the late ones.

| Each jet: rate / radius | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|
| Energy height at the first pass, m | 10257 / 7575 | 11716 / 8666 | 8446 / 7571 |
| Spent 10 s after it | 19% / 26% | 23% / 27% | 17% / 23% |
| Spent 30 s after it | 23% / 27% | 27% / 22% | 14% / 35% |
| Won, by the third that had spent least at 10 s | 66% ±10 (93) / 39% ±10 (93) | 49% ±10 (93) / 44% ±10 (93) |  |
| Won, by the third that had spent most at 10 s | 51% ±10 (93) / 47% ±10 (93) | 53% ±10 (93) / 54% ±10 (93) |  |
| Time from the first pass to its wins, median s | 80 / 88 | 92 / 49 |  |

Gun kills head-on, by either jet: rate pair v radius pair 19% ±5 (207), 1v1 21% ±11 (57), mixed pairs 41% ±6 (268). Over before a first pass: 1v1 6%, pairs 1%. Position gained in the pairs' fights with the two not both turning level, in neither row above: 790.
