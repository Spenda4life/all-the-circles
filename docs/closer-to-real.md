# Trial: the game's jets, a step closer to real

Owner, 2026-12-31: start with the game's jets and bring them slightly closer to reality without losing much of today's feel; a slightly slower fight is fine. Not on main. Set `JET_STEP=1` or `2` (`sim/flight/RealSteps.cs`); without it the jets are the game's.

Weight is the lever: with the same wing and engine it raises the wing loading and lowers the power for the weight, the two places the game's jets are furthest from real, and it makes both circles bigger by the same share, so the gap in feet grows. The radius jet gets more of it because it is further from the Hornet; that also lowers its held turn more. The inertias stay, so the nose and the roll answer as before.

| | Today | Step 1 | Step 2 | Real F-16C / F/A-18C |
|---|---|---|---|---|
| Added weight, rate / radius | | 10% / 15% | 20% / 30% | |
| Weight for the wing (kg/m²) | 303 / 183 | 333 / 210 | 363 / 238 | 407 / 407 |
| Rate jet g, with override | 10.5, 15.75 | 9.5, 14.25 | 9, 13.5 | 9, none |
| Held turn at 13,000 ft (deg/s) | 17.8 / 15.9 | 16.2 / 13.7 | 14.8 / 12.1 | 13.2 / 13.7 |
| Tightest circle (ft) | 2,165 / 1,203 | 2,384 / 1,384 | 2,602 / 1,565 | 2,270 / 2,081 |
| Normal-pull 180 (s) | 8.9 / 9.4 | 9.8 / 10.4 | 10.6 / 11.4 | 11.1 / 12.1 |

2v2, Hard bots (not retrained), 300 fights each (balance-lab3, seed 900001), rate pair's wins / two-circle / one-circle gains, goal 50 / 70 / 30: today 73 / 57 / 38, step 1 68 / 57 / 31, step 2 83 / 57 / 36. ±3 to 5.
