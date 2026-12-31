# Balance benchmark: Hard bots

![Balance against the goals](balance-hard.svg)

Rate pair against radius pair is the score; the rest is there to check it. The game's own bot matches with nothing set, 1,000 a row, seeds from 300001. ± is the 95% interval, a little too narrow for position gains, since one fight can hold several. What each line means: docs/sim-report.md.

| Rate jet's share | Goal | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|---|
| Fights won | 50% | 46% ±3 (1,000) | 56% ±3 (998) |  |
| Position gained in two-circle turning | 70% | 53% ±2 (3,420) | 2% ±1 (326) | 78% ±3 (698) |
| Position gained in one-circle turning | 30% | 36% ±1 (4,052) | too few (30) | 45% ±4 (552) |
| Overturns, two-circle |  | 54% ±3 (1,326) | too few (3) | 34% ±8 (119) |
| Overturns, one-circle |  | 33% ±2 (2,089) | too few (0) | 17% ±5 (252) |
| Kills of the other type |  | 48% ±2 (2,316) | 56% ±3 (1,022) | 63% ±5 (358) |
| Fights won, of those that end within 30 s of the first pass |  | too few (47) | 74% ±4 (479) |  |
| Fights won, of those that end 30 to 60 s after it |  | 50% ±5 (332) | 34% ±7 (156) |  |
| Fights won, of those that end later |  | 42% ±4 (621) | too few (46) |  |

How to read the last three rows: if the rate jet played the long game, its share would climb from the early fights to the late ones.

| Each jet: rate / radius | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|
| Energy height at the first pass, m | 7336 / 4352 | 7267 / 5105 | 7250 / 4700 |
| Spent 10 s after it | 21% / 17% | 17% / 9% | 11% / 24% |
| Spent 30 s after it | 32% / 28% | 42% / 29% | 38% / 39% |
| Won, by the third that had spent least at 10 s | 48% ±6 (311) / 60% ±5 (311) | 78% ±5 (227) / 37% ±6 (227) |  |
| Won, by the third that had spent most at 10 s | 41% ±5 (311) / 56% ±6 (311) | 49% ±7 (227) / 44% ±6 (227) |  |
| Time from the first pass to its wins, median s | 66 / 84 | 19 / 30 |  |

Gun kills head-on, by either jet: rate pair v radius pair 17% ±2 (1,255), 1v1 60% ±13 (53), mixed pairs 29% ±4 (435). Over before a first pass: 1v1 32%, pairs 0%. Position gained in the pairs' fights with the two not both turning level, in neither row above: 1,632.
