# Counts under the rule trials

500 decided fights each (draws and SAM endings left out and flown again), by `circle/rulecount.sh`. Everything is the rate jet's share of 100. Two-circle and one-circle: position gained by the rate jet. Kills: by gun / missile.

## Height before the pass, 1v1 (14:00 UTC), seeds from 730000000

| Rules | Rate set | Radius set | Rate wins | Two-circle | One-circle | Rate kills | Radius kills | Left out |
|---|---|---|---|---|---|---|---|---|
| today | rate-g8 (1,500 m below) | radius-g14 | 88.6 ±2.8 | 48 ±5 | 32 ±9 | 206 / 237 | 15 / 41 | 0 |
| today | rate-g8 | radius-g13 | 85.8 ±3.1 | 29 ±3 | 42 ±6 | 107 / 321 | 9 / 62 | 1 |
| today | rate-g8-above (1,500 m above) | radius-g14 | 93.2 ±2.2 | 18 ±2 | 10 ±3 | 116 / 347 | 3 / 31 | 0 |
| today | rate-g8-above | radius-g13 | 86.4 ±3.0 | 20 ±3 | 12 ±4 | 102 / 330 | 17 / 51 | 0 |
| today | rate-g7 (4,500 m, no matching) | radius-g14 | 32.2 ±4.1 | 32 ±5 | 27 ±4 | 25 / 135 | 295 / 44 | 0 |
| fuse | rate-g8 | radius-g14 | 86.0 ±3.0 | 50 ±4 | 43 ±7 | 314 / 114 | 22 / 47 | 0 |
| fuse | rate-g8 | radius-g13 | 84.0 ±3.2 | 34 ±3 | 50 ±5 | 285 / 131 | 14 / 66 | 3 |
| fuse | rate-g7 | radius-g14 | 31.6 ±4.1 | 36 ±5 | 29 ±4 | 74 / 77 | 297 / 45 | 0 |

- Being 1,500 m above the radius jet wins as much as being 1,500 m below. It is the gap in height that helps the rate jet, not being below. Small counts (80 fights): 500 m below v radius-g14 72, 1,000 m 82, 2,500 m 88.
- The radius jet's own offset (radius-g14, its wins, 80 fights each, seeds 1660000): v rate-g8 +500 m 32, -1,500 29, no matching 24, +1,500 20; v rate-g8-above +500 m 56, +1,500 39, -1,500 25, no matching 15.

## The fuse alone: `TRIAL="Missile.ArmTime=1.75"`, 120 flares (from 13:00 UTC)

| Size | Rate set | Radius set | Rate wins | Two-circle | One-circle | Rate kills | Radius kills | Left out | Seeds from |
|---|---|---|---|---|---|---|---|---|---|
| 1v1 | rate-g7 | radius-g13 | 86.2 ±3.0 | 32 ±3 | 47 ±5 | 334 / 94 | 20 / 48 | 10 | 720000000 |
| 2v2 | rate-g7 | radius-g13 | 48.6 ±4.4 | 44 ±2 | 42 ±3 | 222 / 298 | 391 / 287 | 1 | 721000000 |
| 1v1 | rate-g7 | rule-xr-157h | 37.4 ±4.2 | 31 ±4 | 35 ±4 | 84 / 89 | 268 / 45 | 0 | 720000000 |
| 1v1 | rate-g7 | rule-radius-1v1-2h | 51.0 ±4.4 | 35 ±4 | 23 ±4 | 98 / 147 | 197 / 48 | 0 | 720000000 |
| 1v1 | rule-rx-2h | rule-xr-157h | 72.4 ±3.9 | 29 ±3 | 50 ±5 | 124 / 234 | 6 / 127 | 2 | 720000000 |
| 1v1 | rule-rx-2h | rule-radius-1v1-2h | 79.8 ±3.5 | 38 ±3 | 47 ±5 | 137 / 262 | 1 / 98 | 2 | 720000000 |

The same bots on today's rules:

| Size | Rate set | Radius set | Rate wins | Two-circle | One-circle | Rate kills | Radius kills | Left out | Seeds from |
|---|---|---|---|---|---|---|---|---|---|
| 1v1 | rate-g7 | radius-g13 | 74.6 ±3.8 | 24 ±3 | 37 ±7 | 158 / 213 | 18 / 108 | 8 | 720000000 |
| 2v2 | rate-g7 | radius-g13 | 68.4 ±4.1 | 46 ±2 | 42 ±3 | 117 / 599 | 296 / 229 | 0 | 721000000 |

- rule-rx-2h and rule-xr-157h are from branch rate-1v1, trained with 104 flares as well as the fuse. rule-radius-1v1-2h is rule-radius-1v1-2 (branch radius-tactics-1v1) at 2,200 m.
- 1v1 under the fuse runs from 37 to 86 with the pairing, so one pairing says little about the rule there.

## 104 flares and the fuse (dropped 13:00 UTC)

`TRIAL="rate.Flares=104,radius.Flares=104,Missile.ArmTime=1.75"`, 500 decided fights each (draws and SAM endings left out and flown again), by `circle/rulecount.sh`.
Everything is the rate jet's share of 100. Two-circle and one-circle: position gained by the rate jet. Kills: rate jets' by gun / missile, then radius jets' by gun / missile.

| Size | Rate set | Radius set | Rate wins | Two-circle | One-circle | Rate kills | Radius kills | Left out | Seeds from |
|---|---|---|---|---|---|---|---|---|---|
| 1v1 | rule-rate-c1 | rule-radius-c1 | 65.4 ±4.2 | 34 ±3 | 27 ±4 | 104 / 220 | 21 / 151 | 0 | 710000000 |
| 2v2 | rule-rate-c1 | rule-radius-c1 | 52.8 ±4.4 | 42 ±2 | 44 ±2 | 262 / 316 | 242 / 428 | 0 | 711000000 |
| 1v1 | rule-rate-c1 | rule-radius-1v1-1 | 64.8 ±4.2 | 28 ±3 | 19 ±4 | 115 / 205 | 17 / 159 | 1 | 712000000 |
| 2v2 | rule-rate-c1 | rule-radius-pair-1 | 51.6 ±4.4 | 47 ±3 | 41 ±3 | 248 / 315 | 316 / 358 | 0 | 711000000 |
| 2v2 | rule-rate-c1 | radius-g13 | 50.0 ±4.4 | 43 ±2 | 52 ±3 | 247 / 300 | 307 / 371 | 0 | 711000000 |
| 1v1 | rule-rate-c1 | radius-g13 | 57.6 ±4.3 | 32 ±3 | 42 ±5 | 126 / 159 | 46 / 165 | 4 | 712000000 |
| 1v1 | rule-rate-c1 | rule-radius-c2 | 46.6 ±4.4 | 25 ±3 | 28 ±5 | 85 / 146 | 101 / 166 | 0 | 712000000 |
| 1v1 | rate-g6 | radius-g13 | 26.8 ±3.9 | 23 ±4 | 48 ±5 | 89 / 44 | 146 / 220 | 0 | 713000000 |

The same on today's rules (no TRIAL):

| Size | Rate set | Radius set | Rate wins | Two-circle | One-circle | Rate kills | Radius kills | Left out | Seeds from |
|---|---|---|---|---|---|---|---|---|---|
| 2v2 | rule-rate-c1 | radius-g13 | 70.2 ±4.0 | 46 ±3 | 55 ±3 | 116 / 617 | 316 / 170 | 0 | 711000000 |
| 1v1 | rate-g6 | radius-g13 | 41.2 ±4.3 | 25 ±4 | 46 ±6 | 44 / 161 | 214 / 80 | 0 | 713000000 |
| 1v1 | rate-g6 | radius-g11 | 69.4 ±4.0 | 38 ±4 | 26 ±5 | 65 / 281 | 43 / 109 | 3 | 713000000 |

- **Coming in high changes 1v1 too.** OwnHighVRate also sets a lone radius jet's height. 731 m to 2,200 m alone takes the rate jet from 69.4 to 41.2 on today's rules (the last two rows; OwnStepVRate alone: 69.4, no change).
  Over the rate panel, radius jet's wins, 80 fights a foe (seeds 1600000, today's rules): 731 m mean 49.2, worst 26.6; 1,500 m 55.3, 44.3; 2,200 m 71.0, 65.0; 3,000 m 70.9, 62.5.
- rule-radius-c2: rule-radius-1v1-1 with that height and radius-g13's pair (in 2v2 it flies as radius-g13).
- rule-rate-c1: rate-g6 with rule-rx-1's RX numbers (the same fights as rule-rx-1). Only its 1v1 numbers are trained on the rule; its pair numbers are rate-g6's.
- rule-radius-c1: rule-radius-wide with radius-g12's TXR numbers. Its pair numbers are not trained on the rule.
- rule-radius-pair-1 is radius-g11 with the second jet 1,500 m higher on the way in (OwnStepVRate), from branch radius-pair-tactics; rule-radius-1v1-1 is from branch radius-1v1.
- Crashes and mid-air collisions are not in the kills: 3 to 5 a count.
