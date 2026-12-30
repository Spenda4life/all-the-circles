# What was run, and what it said

Practice runs, on main 8e5f876 plus PRs 299 (bot fix) and 300 (thrust), neither merged yet. None of them counts until rerun on
the main Michael approves. Win share of the first named, 95% range; a SAM kill that ends a fight counts as a win.

| Bot | What it is | v Gen1 | v the one before |
|---|---|---|---|
| Gen1 | today's bot | - | - |
| P2@P1a | flies 25 moves ahead in its head, picks the best | 66.4 ±4.1 | - |
| P3@P1a | the same with the limiter off when it pays | - | 71.3 ±4.7 |
| P3@P3 | the same, evolved for each jet against each jet | 87.9 ±2.8 (480) | - |
| P5@P5 | adds a guess at the enemy's best move, and rules for a rate jet v a radius jet | running | running |

- Rate jet v radius jet, both Gen1: rate jet wins 29.8 ±3.6 (600). Among bots that look ahead, 5 to 35.
- A rate jet that flies by rules (hold 1.3 to 1.6x best turn speed, don't reverse between passes, ease the pull) goes from 19 to 56 of 100
  against P3's radius jet (160 fights), but about half of those fights end by SAM.
