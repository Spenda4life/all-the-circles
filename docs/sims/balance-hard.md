# Balance benchmark: Hard bots

![Balance against the goals](balance-hard.svg)

Rate pair against radius pair is the score; the rest is there to check it. The game's own bot matches with nothing set, 1,000 a row, seeds from 300001. ± is the 95% interval, a little too narrow for position gains, since one fight can hold several. What each line means: docs/sim-report.md.

| Rate jet's share | Goal | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|---|
| Fights won | 50% | 49% ±3 (999) | 56% ±3 (933) |  |
| Position gained in two-circle turning | 70% | 55% ±2 (3,915) | 2% ±0 (5,905) | 68% ±2 (1,985) |
| Position gained in one-circle turning | 30% | 34% ±1 (4,900) | 49% ±10 (100) | 45% ±2 (2,610) |
| Overturns, two-circle |  | 57% ±2 (1,527) | 40% ±8 (156) | 40% ±4 (520) |
| Overturns, one-circle |  | 32% ±2 (2,611) | too few (45) | 20% ±2 (1,305) |
| Kills of the other type |  | 50% ±2 (2,247) | 56% ±3 (931) | 36% ±3 (1,060) |
| Fights won, of those that end within 30 s of the first pass |  | too few (16) | too few (2) |  |
| Fights won, of those that end 30 to 60 s after it |  | 55% ±6 (257) | too few (32) |  |
| Fights won, of those that end later |  | 46% ±4 (726) | 57% ±3 (899) |  |

How to read the last three rows: if the rate jet played the long game, its share would climb from the early fights to the late ones.

| Each jet: rate / radius | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|
| Energy height at the first pass, m | 7826 / 4608 | 7359 / 5071 | 8579 / 5252 |
| Spent 10 s after it | 19% / 18% | 15% / 9% | 28% / 21% |
| Spent 30 s after it | 31% / 28% | 39% / 22% | 48% / 37% |
| Won, by the third that had spent least at 10 s | 52% ±5 (324) / 56% ±5 (324) | 65% ±5 (311) / 49% ±6 (311) |  |
| Won, by the third that had spent most at 10 s | 40% ±5 (324) / 56% ±5 (324) | 50% ±6 (311) / 43% ±5 (311) |  |
| Time from the first pass to its wins, median s | 76 / 110 | 241 / 188 |  |

Gun kills head-on, by either jet: rate pair v radius pair 17% ±2 (1,086), 1v1 90% ±2 (723), mixed pairs 16% ±2 (1,081). Over before a first pass: 1v1 0%, pairs 0%. Position gained in the pairs' fights with the two not both turning level, in neither row above: 1,518.
