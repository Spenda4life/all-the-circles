# Balance benchmark: Hard bots

![Balance against the goals](balance-hard.svg)

Rate pair against radius pair is the score; the rest is there to check it. The game's own bot matches with nothing set, 1,000 a row, seeds from 300001. ± is the 95% interval, a little too narrow for position gains, since one fight can hold several. What each line means: docs/sim-report.md.

| Rate jet's share | Goal | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|---|
| Fights won | 50% | 46% ±3 (1,000) | 39% ±3 (979) |  |
| Position gained in two-circle turning | 70% | 53% ±2 (3,554) | 1% ±0 (2,549) | 65% ±2 (1,798) |
| Position gained in one-circle turning | 30% | 34% ±1 (4,294) | too few (45) | 42% ±2 (2,003) |
| Overturns, two-circle |  | 54% ±3 (1,426) | 36% ±13 (50) | 34% ±4 (485) |
| Overturns, one-circle |  | 33% ±2 (2,153) | too few (22) | 17% ±2 (944) |
| Kills of the other type |  | 48% ±2 (2,266) | 39% ±3 (980) | 29% ±3 (1,086) |
| Fights won, of those that end within 30 s of the first pass |  | too few (34) | too few (0) |  |
| Fights won, of those that end 30 to 60 s after it |  | 53% ±5 (352) | too few (32) |  |
| Fights won, of those that end later |  | 41% ±4 (614) | 40% ±3 (946) |  |

How to read the last three rows: if the rate jet played the long game, its share would climb from the early fights to the late ones.

| Each jet: rate / radius | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|
| Energy height at the first pass, m | 7336 / 4356 | 7314 / 5070 | 7970 / 4999 |
| Spent 10 s after it | 22% / 16% | 18% / 8% | 28% / 21% |
| Spent 30 s after it | 31% / 26% | 39% / 25% | 47% / 39% |
| Won, by the third that had spent least at 10 s | 52% ±6 (317) / 55% ±5 (317) | 42% ±5 (326) / 61% ±5 (326) |  |
| Won, by the third that had spent most at 10 s | 36% ±5 (317) / 56% ±5 (317) | 34% ±5 (326) / 64% ±5 (326) |  |
| Time from the first pass to its wins, median s | 63 / 94 | 114 / 112 |  |

Gun kills head-on, by either jet: rate pair v radius pair 20% ±2 (1,231), 1v1 96% ±1 (934), mixed pairs 24% ±2 (1,207). Over before a first pass: 1v1 0%, pairs 0%. Position gained in the pairs' fights with the two not both turning level, in neither row above: 1,558.
