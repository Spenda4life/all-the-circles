# Balance benchmark: Hard bots

![Balance against the goals](balance-hard.svg)

Rate pair against radius pair is the score; the rest is there to check it. The game's own bot matches with nothing set, 1,000 a row, seeds from 300001. ± is the 95% interval, a little too narrow for position gains, since one fight can hold several. What each line means: docs/sim-report.md.

| Rate jet's share | Goal | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|---|
| Fights won | 50% | 47% ±3 (983) | 72% ±3 (996) |  |
| Position gained in two-circle turning | 70% | 42% ±1 (5,044) | 29% ±2 (2,929) | 39% ±2 (1,672) |
| Position gained in one-circle turning | 30% | 41% ±2 (4,008) | 21% ±1 (3,510) | 54% ±2 (3,440) |
| Overturns, two-circle |  | 45% ±2 (2,514) | 71% ±3 (1,168) | 43% ±3 (920) |
| Overturns, one-circle |  | 39% ±2 (2,260) | 52% ±3 (1,403) | 16% ±2 (1,605) |
| Kills of the other type |  | 48% ±2 (2,167) | 72% ±3 (956) | 25% ±3 (1,138) |
| Fights won, of those that end within 30 s of the first pass |  | too few (8) | 0% ±0 (157) |  |
| Fights won, of those that end 30 to 60 s after it |  | 45% ±6 (247) | too few (17) |  |
| Fights won, of those that end later |  | 48% ±4 (727) | 86% ±2 (822) |  |

How to read the last three rows: if the rate jet played the long game, its share would climb from the early fights to the late ones.

| Each jet: rate / radius | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|
| Energy height at the first pass, m | 9425 / 6374 | 8466 / 6391 | 8579 / 5002 |
| Spent 10 s after it | 15% / 17% | 13% / 17% | 24% / 22% |
| Spent 30 s after it | 30% / 27% | 7% / 28% | 39% / 27% |
| Won, by the third that had spent least at 10 s | 57% ±5 (326) / 51% ±5 (326) | 83% ±4 (332) / 39% ±5 (332) |  |
| Won, by the third that had spent most at 10 s | 40% ±5 (326) / 51% ±5 (326) | 58% ±5 (332) / 24% ±5 (332) |  |
| Time from the first pass to its wins, median s | 89 / 106 | 236 / 25 |  |

Gun kills head-on, by either jet: rate pair v radius pair 17% ±2 (875), 1v1 20% ±3 (665), mixed pairs 18% ±2 (980). Over before a first pass: 1v1 0%, pairs 0%. Position gained in the pairs' fights with the two not both turning level, in neither row above: 1,905.
