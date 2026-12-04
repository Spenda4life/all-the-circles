# All the Circles: design

*Codename. Arcade online dogfighting, 2v2 to 4v4, elimination.*

> **Direction change (in progress).** Simple for the user, complex behind the scenes: as true a physics sim as the machine and network allow, clean visuals, smooth controls. The combat rules below describe the older sandbox, which still runs. See [The flight sim](#the-flight-sim) for the new base.

Fighter combat boiled down to one resource (speed), three moves, and a fuel clock.

## The triangle

**Missile > Boost > Turn > Missile**

| Move | Beats | Why |
|---|---|---|
| **Missile** | Boost | The burner is hot: you lock it 2.5x faster, and countermeasures don't work while burning. |
| **Turn** | Missile | A hard turn plus a countermeasure breaks any missile. It costs speed and one of a few countermeasures. |
| **Boost + guns** | Turn | A jet that has spent its speed turns slower and wider. Burn inside missile minimum range and gun it. |

In play: boost in, get shot at, break and spend a countermeasure, end up slow, get gunned. A kill comes from making someone spend speed (or countermeasures, or fuel), then punishing it. The triangle lives in what you do from moment to moment. Each jet just leans toward one corner.

## Jets

All numbers are in `sim/Definitions.cs`. The headline knobs are missiles, fuel, cruise speed and burn, burner speed and burn.

| | Interceptor (boost) | Fighter (turn) | Truck (missile) |
|---|---|---|---|
| Missiles | 4 | 4 | **8** |
| Fuel | 660 | 600 | 630 |
| Cruise m/s, burn/s | 200, 1.1 | 180, 1.0 | 170, 1.05 |
| Burner m/s, burn/s | **650**, 6 | 500, 5 | 440, 5 |
| Best turn °/s @ m/s | 34 @ 140 (236 m radius) | **38 @ 125** (188 m, tightest) | 33 @ 128 (222 m) |
| Countermeasures | 6 | 5 | 8 |

Guns are the same on every jet: unlimited ammo, but they overheat after 3 s.

## Rules

- **Energy.** Velocity follows the nose. Climbing costs speed, diving returns it. Speed above cruise fades gently (`CoastDrag`), and turn rate falls off gently above corner speed (`FastTurnLoss`), so speed earned before the merge can be spent in it. Below corner, rate falls with speed squared. Hard turns bleed speed, and thrust is too weak to climb steeply for long.
- **Engine.** Cruise, burner or brake. There is no throttle.
- **Fuel is the match clock.** Cruising lasts 10 minutes, burner about 2. With no fuel you glide, and can still fight until you reach the ground. 12 minutes is the backstop.
- **Auto-lock.** The enemy nearest your nose inside 20° and 6 km fills a meter (about 2.5 s). Faster from behind, near the centre and on a burner. Full meter means you may fire. A shot drops it to half.
- **Missiles.** One kind, fire and forget, 1 to 6 km. Closer than 1 km is gun range.
- **Countermeasures.** One button, flares and chaff together, no dice. It works if you are turning at 60% of your available rate or more, off the burner, and the missile is within 3 s. Otherwise it is wasted and the game says why.
- **Shot quality.** Any aspect and range can be fired, but a head-on or long shot is POOR: 0.3 s or so of hard turn shakes it, no countermeasure needed. FAIR (long from the side) takes a longer turn. GOOD (from behind, or close from the side) or a target on the burner takes a countermeasure. Nobody who ignores a missile survives it, so a poor shot still makes a team scatter. Shooting down from 2,000 m adds 0.3 to quality, shooting up takes it away. Bot hit rates: poor 4%, fair 7%, good 21%.
- **Burner is for straight lines.** Its extra thrust fades to nothing in a hard pull.
- **Dev mode.** F1 opens sliders for every number here (`sim/Tuning.cs`). Changes are saved per machine and don't touch the code defaults.
- **Guns want a tail.** Hits from dead ahead do 25% damage, so a head-on pass isn't a coin flip.
- **Seeing.** Eyes 3 km with a blind spot in the 45° behind the tail (beyond 800 m), forward radar 15 km and ±45° (5 km against jets below 1,000 m), shared live with the team. A ground-radar sweep updates the map every 45 s, position and heading only, and misses jets below 1,000 m.
- **Warnings.** You are warned of locks and missiles from jets your team can see. A missile from an unseen shooter shows up 2 s before impact.

## Positioning phase

Matches start on the map with the teams 30 km apart and already flying. Click to set a waypoint and altitude, click a teammate to fly formation, `Ctrl`+click to select a bot teammate and order it. Go in together, high, low, or split. `Tab` swaps between the map and the 3rd-person view at any time, and the sim never pauses. Formations travel at their slowest member's cruise speed. The map never burns fuel on the burner for you.

## Measured (bot vs bot)

`dotnet run -c Release --project tools/BalanceHarness -- 200`. Percentages are decided fights, averaged over both starting orders.

| Edge | Result | Target |
|---|---|---|
| Missile > Boost | about 80% | 65%+ ✅ |
| Boost > Turn | about 87% | 65%+ ✅ |
| Turn > Missile | about 85% (many draws) | 65%+ ✅ |
| Truck > Interceptor | about 31% | 55–65% ❌ wrong way round |
| Fighter > Truck | **about 84%** | 55–65% ❌ too strong |
| Interceptor > Fighter | **about 26%** | 55–65% ❌ wrong way round |

About 75% of kills were guns and 24% missiles (100 fights per pairing). 92% of matches reached the merge, with about 51 s of mutual hard turning. Single-verb bots all fly Fighters, so the verb rows measure the moves, not the jets. Bots are a rough guide; play-testing comes first.

### Setups

Equal bots, unequal starts (100 fights each). Target: an advantage wins about 75% in equal jets and 60%+ against a better turner. Surprise from behind meets it; height is part-way; speed and flank don't yet.

```
SETUPS: A's decided win %, A has the advantage

                          F v F    I v I    T v T    I v F    T v F   secs
Neutral head-on             55%      49%      58%      34%      11%   99
3,000 m higher              65%      54%      70%      37%      34%   90
Fast (1.8x cruise)          54%      53%      57%      34%      16%   84
On the flank                50%      57%      59%      37%      22%   96
On the tail, 5 km           75%      76%      78%      61%      66%   46
Low, 500 m, tail            67%      68%      69%      51%      55%   63
Two on one                  99%      99%      95%      99%      99%   32
```

## Open questions

1. **Interceptor vs Fighter.** An earlier fit closed the loop, but only by letting the Interceptor out-turn the Fighter in a sustained turn and giving the Fighter a feeble burner. Rejected on feel. Bots also can't use the Interceptor's speed to leave and come back.
2. **Match length.** Bot fights average about 2 minutes, so fuel rarely decides one.
3. **Stealth and AWACS.** Cut. Bring back only if the core is fun.
4. **Rounds.** Best-of-N with re-picks between rounds.

## The flight sim

`sim/flight/`: a six-degree-of-freedom rigid body stepped at 240 Hz. Lift, drag, stall, wave drag, control surfaces with rate limits, engine spool and thrust lapse, and burning fuel making the jet lighter. Turn rate, top speed and climb come out of these; they are never set directly.

The pilot never flies that directly. A fly-by-wire layer (`FlyByWire`) turns the left stick into a g request and a roll rate, keeps turns coordinated, and stays inside the g and stall limits. L1/R1 are on/off buttons, so they ramp a sideslip request instead of stepping the rudder, with less of it at high speed. With the stick centred the jet levels small banks and keeps steep ones.

Measured for the default light fighter at 1,000 m: cruise 200 m/s, burner 399 m/s (Mach 1.2), best turn 33 deg/s at 142 m/s (243 m radius). Eight jets simulate 10 s in about 36 ms.

## The look

Everything is built in code; there are no art files.

- **Ground:** `sim/flight/Terrain.cs` makes a 102 km height grid from a seed (sea, lowlands, ridged mountains to about 2,500 m) that repeats without a seam. The game draws exactly those heights, so what you see is what you hit. One grid, fine under the camera and coarse at the edge, slides with the camera.
- **Sky and air:** a sky with a sun, haze that thickens near the ground, and fair-weather cumulus with flat bases between 2,300 and 3,300 m. The clouds repeat every 36 km around the camera.
- **Jet:** true size (15 m long), with flaperons, all-moving tails and a rudder that follow the flight computer. It has a burner flame, a glowing nozzle and navigation lights.
- **Speed and load:** specks in the air stream past, wingtip vortices and wing vapour appear under g, and a vapour cone shows near Mach 1.

`godot --path . -- --flight --shot=<folder>` flies six set pieces and saves a picture of each, for checking the look without playing.
