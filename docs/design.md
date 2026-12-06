# All the Circles: design

*Codename. Online dogfighting on real flight physics, 1v1 to 4v4, elimination.*

Simple for the user, complex behind the scenes: as true a physics sim as the machine and network allow, clean visuals, smooth controls. Every jet flies the flight model in [The flight sim](#the-flight-sim), and the weapons are physical too: what a missile can reach, and whether a flare fools it, comes out of the simulation, not a rule.

The old arcade sandbox (three jets, a Missile > Boost > Turn triangle, a countermeasure turn rule and shot quality) is gone. Whether a triangle like it emerges from the physics is the "jets and balance" step on the roadmap.

## The match

- **One jet for everyone**, the light fighter (`FlightDefaults.Frame`): 4 heat-seeking missiles, 24 flares (dropped in pairs), a gun, 100 hull. Loadout numbers are in `sim/Definitions.cs`.
- **Controls** are the flight test's: the left stick asks the flight computer for g and roll rate, L1/R1 yaw, R2 power and then burner, L2 brake, right stick or mouse to look. A or left mouse guns, B or right mouse missile, X or Space flares, Y or Tab map.
- **Fuel is the match clock.** About 10 minutes at cruise and much less on the burner. With no fuel you glide. 12 minutes is the backstop. A jet crashes 2 m above the ground or sea, and the ground under it is the same terrain the game draws.
- **The world ticks at 60 Hz**; inside each tick every jet is stepped 4 times (240 Hz), missiles twice, and bullets with sub-tick timing so fast closures don't pass through each other.

## Weapons

- **Heat.** A jet's heat is its engine (more power is hotter, the burner much hotter) times its aspect (1 from the tail, 0.5 on the beam, 0.1 from the nose), plus a little from skin friction at speed. A seeker detects a source out to 7 km × √heat: a full-power tail out to 7 km, a burner tail much farther, a cold nose barely at all.
- **Lock.** Before launch the seeker hears the brightest enemy within 25° of the nose. After 0.6 s of steady tone it will launch. The HUD box closes on the target, solid when locked, and says SHOOT when a fly-out simulation (`MissileFlight.InRange`) says the missile would reach the target if it flew straight on. Out of range still fires.
- **Missile.** A rocket flown as a point mass: 5.5 s of motor, then it coasts. Drag rises through Mach 1, the fins can only pull what dynamic pressure allows (so it turns poorly slow or high), and every turn costs induced drag. Guidance is proportional navigation. It bursts at closest approach inside 14 m, full damage inside 6 m, none beyond 22 m, so a near miss can wound. It gives up when it is slower than 160 m/s with the motor out, after 30 s, or when it hits the ground.
- **Flares.** Physical objects ejected down and out of the jet; drag slows them and they fall behind, burning out over 3 s. Each missile has its own threshold (1 to 5 times the source's brightness). A flare inside its 5° track gate that outshines the target by that much steals the track, and a seeker that loses its source keeps flying the last line of sight for 0.4 s, then gives up. It never searches again. So: off the burner, put the missile on your beam (so you are cold and the flare separates across its view), and drop flares in its last 2.5 s.
- **Gun.** 30 rounds/s at 1,000 m/s on top of the jet's own velocity; rounds slow in the air and drop. 6 m hit radius, 12 damage a round, 4 s of firing to overheat. The HUD's lead pip (`Gunnery.Aim`) allows for drag, drop and the target's acceleration: put the nose on it.
- **Warnings** are physical: you see a missile's motor out to 10 km while it burns, and the missile itself inside 2.5 km. There is no lock warning sensor. The headset does sound a "tracked" buzz when an enemy jet your team can see holds a seeker tone on you (`Aircraft.Tracked`): a stand-in for spotting a jet in a firing position, to be confirmed in play-testing. Your team shares what each of you sees.
- **Seeing.** Eyes 3 km with a blind spot in the 45° behind the tail (beyond 800 m), forward radar 15 km and ±45° (5 km against jets below 1,000 m), shared live with the team. A ground-radar sweep updates the map every 45 s, position and heading only, and misses jets below 1,000 m.
- **Dev mode.** F1 opens sliders for the loadout, missile, flares, gun and match numbers (`sim/Tuning.cs`). Changes are saved per machine and don't touch the code defaults.

## Bots

Bots fly the same physics through the same stick (`Autopilot.Steer`: roll the target into the lift plane, pull g for the turn rate wanted). They defend a missile by going off the burner, beaming it, dropping flares in its last 2.5 s and breaking across it in the last 1.3 s; fire missiles when SHOOT shows and no teammate's missile is already on that target; gun with the lead pip inside 1,100 m; and try to hold the best-turn speed. A turning fight that gives a bot no shot for about 25 s (each bot 17 to 33 s, `SimConfig.BotPatience`) is a stalemate: a bot with missiles left runs out at full power, climbing if low, until it is 4 km away or 30 s have passed, then turns back in. A chasing enemy shows it a nose; one that stays shows it a fresh merge. Guns-only bots stay. A terrain check looks 9 s ahead on straight and curved paths and pulls up; in a dive it also works out the height a pull-out costs at this speed (roll upright, then 80% of the g the speed allows, over the highest ground under the arc) and starts it in time. Near the ground the pull is allowed the airframe's full 9 g, whatever cap the cruise (4 g), an extension or a slow fight had set (`Autopilot.ApplySafety`). The map's orders fly through the same autopilot, gently and never on the burner.

## Positioning phase

Matches start on the map with the teams 30 km apart and already flying. Click to set a waypoint and altitude, click a teammate to fly formation, `Ctrl`+click to select a bot teammate and order it. Go in together, high, low, or split. `Tab` swaps between the map and the 3rd-person view at any time, and the sim never pauses. A formation leader flies a little under cruise so followers can catch up. The map never uses the burner for you.

## Measured (bot vs bot)

`dotnet run -c Release --project tools/BalanceHarness -- 50`. Crashes are counted apart: a jet with fuel left that hits the ground is a bot bug, an empty tank is the clock. Set `CRASHES=1` to list each one.

50 matches per size, all bots (2026-12-06, after the pull-out check):

| Size | Avg length | Gun kills | Missile kills | Crashes (fuelled / empty) | Missiles fired | Hits (Pk) | Decoyed by flares |
|---|---|---|---|---|---|---|---|
| 1v1 | 105 s | 19 | 31 | 0 / 0 | 202 | 37 (18%) | 156 |
| 2v2 | 123 s | 53 | 67 | 0 / 1 | 451 | 78 (17%) | 373 |
| 4v4 | 158 s | 95 | 181 | 0 / 0 | 1,021 | 201 (20%) | 779 |

The 1v1 style matrix had 0 fuelled and 8 empty-tank crashes. Before the pull-out check one 2v2 jet with 85% fuel crashed: it came out of an extension in a 60° dive at 200 m/s, the cruise cap held its pull to 4 g, and it hit the ground at 247 m/s. Before the stalemate extension, 1v1 averaged 336 s with 21 crashes against 29 kills: after the first passes both jets sank to the terrain floor in a slow, flat turning fight nobody could win, and circled until the tanks ran dry. Most misses are flares; almost none run out of energy, because bots fire only on SHOOT. In 1v1 style matchups, a full bot beats a missiles-only one 70%, a guns-only one 65% and one that never defends 65%. Bots are a rough guide; play-testing comes first.

## Network test

The match runs server-authoritative through simulated links (`sim/net`, headless, `dotnet run -c Release --project tools/NetTest -- 10`). The server owns the only real `World` and sends a snapshot of every jet, missile and radar blip 20 times a second (`SimConfig.SnapshotInterval`), about 6 KB/s per client in 1v1. Each client keeps its own `World`, overwritten by the newest snapshot that arrives and never stepped, and sends its stick and buttons every tick (about 2 KB/s). The missile button travels as a running shot count, so a lost packet cannot swallow a shot. Each link adds a one-way delay, up to 10% jitter, and drops 2% of messages each way. Step 1 has no prediction or interpolation: a client sees the world one trip late.

10 matches per link, 1v1, bots on both clients (2026-12-06):

| One-way delay | Avg length | Kills (gun / missile / crash) | Input delay | Round trip | Position error, mean / p95 | Dead-reckoned |
|---|---|---|---|---|---|---|
| none (local) | 84 s | 2 / 8 / 0 | - | - | - | - |
| 0 ms | 84 s | 3 / 7 / 0 | 0 ms | 17 ms | 4 / 8 m | 0 m |
| 100 ms | 166 s | 0 / 9 / 0 | 117 ms | 250 ms | 23 / 34 m | 0 / 1 m |
| 250 ms | 31 s | 0 / 0 / 10 | 269 ms | 561 ms | 69 / 80 m | 1 / 4 m |

At 250 ms every match ends within 35 s with a bot flying into the ground: flying its own jet from half-second-old state, its roll loop swings from stop to stop and the jet spirals down. At 100 ms bots still fight but no longer land gun kills. Dead reckoning (last position plus velocity times its age) takes the mean error from tens of metres to one or two, so step 2 (client prediction of the player's own jet, interpolation of the others) has an easy start.

## Open questions

1. **Bot fights.** The stalemate extension ends 1v1 fights, but by leaving, not by winning the turning fight: guns-only bots still circle. Better fight tactics (vertical, lag pursuit, energy) are open.
2. **Does a triangle emerge?** Burner speed against heat, turning against missile energy, and guns against a slow turner are all in the physics now. Whether they make a rock-paper-scissors is unmeasured.
3. **Jets.** More airframes once one plays well.
4. **Rounds.** Best-of-N between rounds.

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
`godot --path . -- --shot=<folder>` saves the menu, then a 4v4 with a bot in your seat at the start, the first merge and the first missile.
