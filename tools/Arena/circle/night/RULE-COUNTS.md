# Counts under the rule trial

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
