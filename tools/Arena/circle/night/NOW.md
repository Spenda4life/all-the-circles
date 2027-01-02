# Newest sets, kept current by the lead (read this after every round instead of waiting for a message)

08:30 UTC. Counts of 140 fights, ±7, nothing left out. Rows: radius wins of 100.

| | rate-t3 | rate-g1 |
|---|---|---|
| 1v1 radius-t3 (= x3) | 51 | 36 |
| 1v1 radius-g1 (= 1v1-2) | 63 | 22 |
| 2v2 radius-t3 | 26 | 18 |
| 2v2 radius-g1 | 19 | 19 |

- **rate-g1** = rx-5b with its 1v1 numbers copied into the team set (teamcopy.py). The set to beat in 1v1 and 2v2.
- **radius-t3** = x3 with its 1v1 numbers in the team set and one enemy each (TeamAssign 10). Start here. radius-1v1-2's longer pass wins more v rx-3t but loses to rx-5b.
- After a 1v1 gain, always try `teamcopy.py` and count 2v2: copying the 1v1 numbers over doubled both pairs.

**The radius jet needs the answer now, most of all in 2v2.** It is behind them twice as long (17 : 9) and still loses 4 of 5, nearly all to missiles.

Rounds (STEP 0.1 to 0.13, LENGTHS "0.08 0.15 0.22"; leave every Pass* number and LooseLock out of the spec: they have cliffs; count on 300 fresh fights):
- TXR from radius-t3 v rate-g1 and rate-t3: seeds 64000000 ("Train radius jet for 2v2"), 65000000 (second pair machine), 67000000 (lead). One fit for all.
- XR from radius-t3 v rx-5b and rx-3t: 62000000.
- RX: paused at rx-5b unless a round is already running. That machine flies XR from 63000000 instead.
- TRX from rate-g1 v radius-t3: 66000000, one machine only. The rate pair's second machine looks for radius pair tactics v rate-g1 (it knows the rate pair best), as do both tactics threads.
Push csv files gzipped to circle/night/<line>-<round>/. New best sets: push to your branch and send the lead one line.
