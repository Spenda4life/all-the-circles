# Balance benchmark: Hard bots

![Balance against the goals](balance-hard.svg)

Rate pair against radius pair is the score; the rest is there to check it. The game's own bot matches with nothing set, 1,000 a row, seeds from 300001. ± is the 95% interval, a little too narrow for position gains, since one fight can hold several. What each line means: docs/sim-report.md.

| Rate jet's share | Goal | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|---|
| Fights won | 50% | 56% ±3 (986) | 49% ±3 (1,000) |  |
| Position gained in two-circle turning | 70% | 58% ±1 (5,578) | 24% ±1 (8,210) | 52% ±2 (1,584) |
| Position gained in one-circle turning | 30% | 41% ±1 (4,139) | 24% ±1 (5,879) | 54% ±2 (1,900) |
| Overturns, two-circle |  | 57% ±2 (2,102) | 50% ±2 (3,742) | 38% ±4 (516) |
| Overturns, one-circle |  | 33% ±2 (1,912) | 47% ±2 (2,766) | 21% ±3 (635) |
| Kills of the other type |  | 58% ±2 (2,176) | 49% ±3 (804) | 46% ±3 (1,087) |
| Fights won, of those that end within 30 s of the first pass |  | too few (5) | too few (5) |  |
| Fights won, of those that end 30 to 60 s after it |  | 64% ±7 (163) | too few (15) |  |
| Fights won, of those that end later |  | 55% ±3 (818) | 49% ±3 (980) |  |

How to read the last three rows: if the rate jet played the long game, its share would climb from the early fights to the late ones.

| Each jet: rate / radius | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|
| Energy height at the first pass, m | 8597 / 6551 | 8317 / 5879 | 7739 / 3873 |
| Spent 10 s after it | 11% / 29% | 2% / 24% | 30% / 30% |
| Spent 30 s after it | 25% / 45% | 18% / 41% | 54% / 52% |
| Won, by the third that had spent least at 10 s | 53% ±5 (327) / 42% ±5 (327) | 50% ±5 (333) / 52% ±5 (333) |  |
| Won, by the third that had spent most at 10 s | 63% ±5 (327) / 44% ±5 (327) | 48% ±5 (333) / 49% ±5 (333) |  |
| Time from the first pass to its wins, median s | 92 / 151 | 316 / 344 |  |

Gun kills head-on, by either jet: rate pair v radius pair 28% ±3 (989), 1v1 7% ±2 (503), mixed pairs 19% ±2 (982). Over before a first pass: 1v1 0%, pairs 0%. Position gained in the pairs' fights with the two not both turning level, in neither row above: 1,061.
