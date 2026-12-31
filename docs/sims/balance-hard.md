# Balance benchmark: Hard bots

![Balance against the goals](balance-hard.svg)

Rate pair against radius pair is the score; the rest is there to check it. The game's own bot matches with nothing set, 1,000 a row, seeds from 300001. ± is the 95% interval, a little too narrow for position gains, since one fight can hold several. What each line means: docs/sim-report.md.

| Rate jet's share | Goal | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|---|
| Fights won | 50% | 55% ±3 (978) | 63% ±3 (994) |  |
| Position gained in two-circle turning | 70% | 43% ±1 (5,022) | 26% ±2 (2,651) | 38% ±3 (1,389) |
| Position gained in one-circle turning | 30% | 46% ±2 (4,078) | 26% ±2 (3,055) | 57% ±2 (3,415) |
| Overturns, two-circle |  | 47% ±2 (2,328) | 64% ±3 (1,048) | 32% ±3 (810) |
| Overturns, one-circle |  | 42% ±2 (2,222) | 54% ±3 (1,419) | 17% ±2 (1,548) |
| Kills of the other type |  | 56% ±2 (2,191) | 64% ±3 (948) | 23% ±2 (1,128) |
| Fights won, of those that end within 30 s of the first pass |  | too few (14) | 0% ±0 (246) |  |
| Fights won, of those that end 30 to 60 s after it |  | 68% ±6 (241) | too few (30) |  |
| Fights won, of those that end later |  | 50% ±4 (723) | 87% ±2 (718) |  |

How to read the last three rows: if the rate jet played the long game, its share would climb from the early fights to the late ones.

| Each jet: rate / radius | Rate pair v radius pair | 1v1 | Mixed pairs |
|---|---|---|---|
| Energy height at the first pass, m | 8559 / 5881 | 7811 / 5799 | 7741 / 4015 |
| Spent 10 s after it | 15% / 17% | 15% / 17% | 28% / 27% |
| Spent 30 s after it | 25% / 31% | 9% / 20% | 42% / 33% |
| Won, by the third that had spent least at 10 s | 59% ±5 (323) / 42% ±5 (323) | 75% ±5 (331) / 45% ±5 (331) |  |
| Won, by the third that had spent most at 10 s | 51% ±5 (323) / 50% ±5 (323) | 49% ±5 (331) / 28% ±5 (331) |  |
| Time from the first pass to its wins, median s | 76 / 118 | 242 / 24 |  |

Gun kills head-on, by either jet: rate pair v radius pair 15% ±2 (926), 1v1 22% ±3 (581), mixed pairs 20% ±3 (937). Over before a first pass: 1v1 0%, pairs 0%. Position gained in the pairs' fights with the two not both turning level, in neither row above: 1,786.
