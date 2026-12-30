# Balance benchmark: Hard bots

![Balance against the goals](balance-hard.svg)

Rate pair against radius pair is the score; the rest is there to check it. The game's own bot matches with nothing set, 1,000 a row, seeds from 300001. ± is the 95% interval, a little too narrow for position gains, since one fight can hold several. What each line means: docs/sim-report.md.

| Rate jet's share | Goal | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|---|
| Fights won | 50% | 44% ±3 (996) | 76% ±3 (973) |  |
| Position gained in two-circle turning | 70% | 54% ±2 (3,143) | 1% ±1 (1,114) | 62% ±3 (1,199) |
| Position gained in one-circle turning | 30% | 36% ±1 (4,087) | too few (19) | 60% ±2 (1,577) |
| Overturns, two-circle |  | 59% ±3 (1,014) | too few (10) | 29% ±5 (318) |
| Overturns, one-circle |  | 44% ±3 (1,360) | too few (0) | 18% ±3 (478) |
| Kills of the other type |  | 46% ±2 (2,228) | 76% ±3 (973) | 49% ±3 (945) |
| Fights won, of those that end within 30 s of the first pass |  | too few (26) | too few (15) |  |
| Fights won, of those that end 30 to 60 s after it |  | 48% ±5 (443) | 83% ±4 (293) |  |
| Fights won, of those that end later |  | 41% ±4 (527) | 58% ±5 (438) |  |

How to read the last three rows: if the rate jet played the long game, its share would climb from the early fights to the late ones.

| Each jet: rate / radius | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|
| Energy height at the first pass, m | 7901 / 4314 | 8479 / 4681 | 6715 / 4746 |
| Spent 10 s after it | 29% / 24% | 34% / 29% | 15% / 19% |
| Spent 30 s after it | 40% / 34% | 38% / 25% | 42% / 43% |
| Won, by the third that had spent least at 10 s | 44% ±5 (329) / 50% ±5 (329) | 62% ±6 (248) / 47% ±6 (248) |  |
| Won, by the third that had spent most at 10 s | 41% ±5 (329) / 60% ±5 (329) | 72% ±6 (248) / 23% ±5 (248) |  |
| Time from the first pass to its wins, median s | 59 / 65 | 59 / 88 |  |

Gun kills head-on, by either jet: rate pair v radius pair 52% ±3 (1,257), 1v1 67% ±4 (448), mixed pairs 37% ±3 (1,207). Over before a first pass: 1v1 23%, pairs 0%. Position gained in the pairs' fights with the two not both turning level, in neither row above: 571.
