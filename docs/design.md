# All the Circles: design

*Codename. Arcade online dogfighting, 2v2 to 4v4, elimination.*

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
| Cruise m/s, burn/s | 250, 1.1 | 230, 1.0 | 220, 1.05 |
| Burner m/s, burn/s | **420**, 6 | 340, 5 | 310, 5 |
| Best turn °/s @ m/s | 15.5 @ 205 | **21 @ 160** (tightest radius) | 15 @ 190 |
| Countermeasures | 6 | 5 | 8 |

Guns are the same on every jet: unlimited ammo, but they overheat after 3 s.

## Rules

- **Energy.** Velocity follows the nose. Climbing costs speed, diving returns it. Turn rate peaks at corner speed, and below it falls with speed squared. Hard turns bleed speed.
- **Engine.** Cruise, burner or brake. There is no throttle.
- **Fuel is the match clock.** Cruising lasts 10 minutes, burner about 2. With no fuel you glide, and can still fight until you reach the ground. 12 minutes is the backstop.
- **Auto-lock.** The enemy nearest your nose inside 20° and 6 km fills a meter (about 2.5 s). Faster from behind, near the centre and on a burner. Full meter means you may fire. A shot drops it to half.
- **Missiles.** One kind, fire and forget, 1 to 6 km. Closer than 1 km is gun range.
- **Countermeasures.** One button, flares and chaff together, no dice. It works if you are turning at 60% of your available rate or more, off the burner, and the missile is within 3 s. Otherwise it is wasted and the game says why.
- **Guns want a tail.** Hits from dead ahead do 25% damage, so a head-on pass isn't a coin flip.
- **Seeing.** Eyes 4 km all round, forward radar cone 15 km and ±60°, shared live with the team. A ground-radar sweep updates the map every 6 s with position and heading only, and misses jets below 1,000 m.
- **Warnings.** Everyone is told when they are being locked and where a missile is coming from.

## Positioning phase

Matches start on the map with the teams 30 km apart and already flying. Click to set a waypoint and altitude, click a teammate to fly formation, `Ctrl`+click to select a bot teammate and order it. Go in together, high, low, or split. `Tab` swaps between the map and the 3rd-person view at any time, and the sim never pauses. Formations travel at their slowest member's cruise speed. The map never burns fuel on the burner for you.

## Measured (bot vs bot)

`dotnet run -c Release --project tools/BalanceHarness -- 200`. Percentages are decided fights, averaged over both starting orders.

| Edge | Result | Target |
|---|---|---|
| Missile > Boost | 100% | 65%+ ✅ |
| Boost > Turn | about 75% | 65%+ ✅ |
| Turn > Missile | about 65% | 65%+ borderline |
| Truck > Interceptor | about 76% | 55–65%, too strong |
| Fighter > Truck | about 65% | 55–65%, borderline |
| Interceptor > Fighter | **about 22%** | 55–65% ❌ wrong way round |

About 40% of kills were guns and 59% missiles. Single-verb bots all fly Fighters, so the verb rows measure the moves, not the jets. Bots are a rough guide; play-testing comes first.

## Open questions

1. **Interceptor vs Fighter.** An earlier fit closed the loop, but only by letting the Interceptor out-turn the Fighter in a sustained turn and giving the Fighter a feeble burner. Rejected on feel. Bots also can't use the Interceptor's speed to leave and come back.
2. **Match length.** Bot fights average about 2 minutes, so fuel rarely decides one.
3. **Stealth and AWACS.** Cut. Bring back only if the core is fun.
4. **Rounds.** Best-of-N with re-picks between rounds.
