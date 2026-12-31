# The real F-16 and F/A-18 (trial)

Owner, 2026-12-31: "put in placeholder F-16 and F-18 off the real wind tunnel and NASA data ... as accurate as possible with our flight model". Off by default: set the environment variable `REAL_JETS=1` (game, harness) and the rate jet becomes an F-16C Block 50, the radius jet an F/A-18C. Numbers: `sim/flight/RealJets.cs`. Every copy in an online match needs the same setting.

## Where the numbers come from

| | F-16C Block 50 | F/A-18C, later engines |
|---|---|---|
| Lift, high-angle drag, stability, controls | NASA TP-1538 wind tunnel tables (through isrlab/F16Model.jl), trimmed, leading edge flap on its low-speed schedule | NASA's F/A-18 research jet (HARV), polynomials in Chakraborty, Seiler and Balas, 2011 |
| Drag of a pull below 14° | the same tables | set to the Navy's held turns; the HARV fit is not meant for low angles |
| Drag at zero lift | NASA TP-3414: 0.0199, plus 0.0036 for missiles | NASA TP-3414: 0.0239 |
| Engine | Stevens and Lewis's F-16 engine table, scaled to the F110-GE-129 | the same table's shape, scaled to two F404-GE-402s |
| Flight computer | 9 g to 15° of alpha, falling to 1 g at 25° (TP-1538); no override | 7.5 g, a third more with the limiter off, 34° of alpha |
| Weight, 60% fuel and four missiles | 25,000 lb | 33,350 lb |

Estimated, not measured: thrust past Mach 1, all drag through the speed of sound, the shape of the Hornet's thrust. Lift is low-speed data, with no Mach effect.
Left out: the roll and yaw product of inertia, the differential tail, sideslip as a second axis. The stall after a departure is still the game's script.

## Against the published figures

| | Model | Published |
|---|---|---|
| F-16 held turn, sea level / 15,000 ft, deg/s | 18.6 / 12.5 | 19.25 / 12.7 (players' readings of the flight manual) |
| F/A-18C held turn, sea level / 15,000 ft, deg/s | 19.2 / 13.0 | 19.2 / 12.3 (GAO/NSIAD-96-98) |
| F/A-18C speed lost in the hardest turn, sea level / 15,000 ft, kt/s | 64 / 69 | 54 / 62 (GAO) |
| F/A-18C, Mach 0.8 to 1.08 at 5,000 ft | 20 s | 21 s (GAO) |
| F/A-18C, Mach 0.8 to 1.2 at 20,000 / 35,000 ft | 36 / 54 s | 35 / 56 s (GAO) |
| F/A-18C, Mach 0.8 to 1.6 at 35,000 ft | 149 s | 132 s (GAO) |

The held turns, the speed-up times and the F-16's drag at Mach 1 were also used to set the estimated numbers, so they are a fit, not an independent check. `tools/SimTests/RealJetsTests.cs` keeps them there.

## Bots, 500 fights each, seeds from 300001

Hard bots trained on the game's own jets, not on these: F-16 pair wins 54% ±4 of 2v2s, with 42% of two-circle and 39% of one-circle gains (goals 50 / 70 / 30). In 1v1 the F-16 wins 21% ±4. Medium bots, which carry no tuned numbers, split the 1v1 evenly (50% ±10, 100 fights) and the F-16 pair wins 57% ±10, so the 1v1 result is mostly the Hard bot flying the F-16 badly.

## Dialed up (REAL_JETS=2)

The same two jets with their differences exaggerated; weight and wing stay real (owner, 2026-12-31). F-16: 20% more engine power, 20% less drag in a hard pull. F/A-18: 30% more lift at every angle, 30% more drag in a hard pull. The F-16's pull stops at 62% of its critical angle in place of the real limiter, which gives the same tightest circle. Held turn at 13,000 ft 15.8 v 12.0 deg/s (real 13.2 v 13.7), tightest circle 2,274 v 1,601 ft (real 2,270 v 2,081).
2v2, 300 fights, seeds from 500001, F-16 pair's wins / two-circle / one-circle: Hard bots 53 / 33 / 19 (real 37 / 29 / 26), Medium 45 / 54 / 36 (real 51 / 42 / 43). No bot was trained on these jets. How they were picked: branch balance-real, tools/BalanceHarness/LAB.md.
