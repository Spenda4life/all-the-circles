# Counts under the rule trial

`TRIAL="rate.Flares=104,radius.Flares=104,Missile.ArmTime=1.75"`, 500 decided fights each (draws and SAM endings left out and flown again), by `circle/rulecount.sh`.
Everything is the rate jet's share of 100. Two-circle and one-circle: position gained by the rate jet. Kills: rate jets' by gun / missile, then radius jets' by gun / missile.

| Size | Rate set | Radius set | Rate wins | Two-circle | One-circle | Rate kills | Radius kills | Left out | Seeds from |
|---|---|---|---|---|---|---|---|---|---|
| 1v1 | rule-rate-c1 | rule-radius-c1 | 65.4 ±4.2 | 34 ±3 | 27 ±4 | 104 / 220 | 21 / 151 | 0 | 710000000 |
| 2v2 | rule-rate-c1 | rule-radius-c1 | 52.8 ±4.4 | 42 ±2 | 44 ±2 | 262 / 316 | 242 / 428 | 0 | 711000000 |
| 1v1 | rule-rate-c1 | rule-radius-1v1-1 | 64.8 ±4.2 | 28 ±3 | 19 ±4 | 115 / 205 | 17 / 159 | 1 | 712000000 |
| 2v2 | rule-rate-c1 | rule-radius-pair-1 | 51.6 ±4.4 | 47 ±3 | 41 ±3 | 248 / 315 | 316 / 358 | 0 | 711000000 |

- rule-rate-c1: rate-g6 with rule-rx-1's RX numbers (the same fights as rule-rx-1). Only its 1v1 numbers are trained on the rule; its pair numbers are rate-g6's.
- rule-radius-c1: rule-radius-wide with radius-g12's TXR numbers. Its pair numbers are not trained on the rule.
- rule-radius-pair-1 is radius-g11 with the second jet 1,500 m higher on the way in (OwnStepVRate), from branch radius-pair-tactics; rule-radius-1v1-1 is from branch radius-1v1.
- Crashes and mid-air collisions are not in the kills: 3 to 5 a count.
