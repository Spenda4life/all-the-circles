# All the Circles: design

*The game as it is built today, with real numbers. Why it is this way is in [vision.md](vision.md); what comes next is in [roadmap.md](roadmap.md).*

Every jet flies the flight model in [The flight sim](#the-flight-sim), and the weapons are physical too: what a missile can reach, and whether a flare fools it, comes out of the simulation, not a rule.

## The match

- **One jet for everyone**, the light fighter (`FlightDefaults.Frame`): heat-seeking missiles, flares (dropped in pairs), a gun, 100 hull.
- **Pylons**, filled on the menu (`Loadout` and `PodDef` in `sim/Definitions.cs`). Every jet has the gun, 24 flares in the fuselage and 1,500 kg of fuel, plus four pylons filled in mirrored pairs (outer and inner), so there are six loadouts. Everything carried is real weight and drag; the jet gets lighter as it fires and burns.

  | A pair of | Adds | Weight | Effect |
  |---|---|---|---|
  | Missiles | 2 heat-seekers | 86 kg each | more shots |
  | Countermeasure pods | 24 flares | 40 kg each, plus flares | survive more missiles |
  | Jammer pods | electronic warfare | 110 kg each | own radar reaches 1.3× as far; enemy radar reaches this jet 0.75× as far; seekers see 0.7× its heat (harder to lock, and flares outshine it sooner) |

  Two jammer pairs multiply: radar 1.69×, hidden to 0.56×, heat 0.49×. Standard is missiles on both pairs (4 missiles, 24 flares). The jammer numbers are on the F1 Loadout page.

  Bot plans give roles pylons: jets that go in low (Low, Stack's low half, Flank, Pincer's hammers) carry Missiles + Jammers, Bait's bait carries Missiles + Flares, the rest Missiles x2.
- **Controls** are the flight test's: the left stick asks the flight computer for g and roll rate, L1/R1 yaw, R2 power and then burner, right stick or mouse to look. A or left mouse guns, B or right mouse missile, Y or Tab map. Flares are automatic, so there's no button.
- **Fuel is the match clock.** Jets start with 1,500 kg (the tank holds 2,400): about 30 minutes at cruise but under 3 minutes on the burner, so the burner is what you budget. With no fuel you glide. 8 minutes is the backstop. A jet crashes 2 m above the ground or sea, and the ground under it is the same terrain the game draws.
- **No speed brake.** Releasing the throttle gives cruise power; slow down by pulling g. The map's autopilot and bots can wind the engine back to idle.
- **The world ticks at 60 Hz**; inside each tick every jet is stepped 4 times (240 Hz), missiles twice, and bullets with sub-tick timing so fast closures don't pass through each other.

## Weapons

- **Heat.** A jet's heat is its engine (more power is hotter, the burner much hotter) times its aspect (1 from the tail, 0.5 on the beam, 0.1 from the nose), plus a little from skin friction at speed. A seeker detects a source out to 7 km × √heat: a full-power tail out to 7 km, a burner tail much farther, a cold nose barely at all.
- **Lock.** Before launch the seeker hears the brightest enemy within 25° of the nose. After 0.6 s of steady tone it will launch. The HUD box closes on the target, solid when locked, and says SHOOT when a fly-out simulation (`MissileFlight.InRange`) says the missile would reach the target if it flew straight on. Out of range still fires.
- **Missile.** A rocket flown as a point mass: 5.5 s of motor, then it coasts. Drag rises through Mach 1, the fins can only pull what dynamic pressure allows (so it turns poorly slow or high), and every turn costs induced drag. Guidance is proportional navigation. It bursts at closest approach inside 14 m, full damage inside 6 m, none beyond 22 m, so a near miss can wound. It gives up when it is slower than 160 m/s with the motor out, after 30 s, or when it hits the ground.
- **Flares.** Physical objects ejected down and out of the jet; drag slows them and they fall behind, burning out over 3 s. Each missile has its own threshold (1 to 5 times the source's brightness). A flare inside its 5° track gate that outshines the target by that much steals the track, and a seeker that loses its source keeps flying the last line of sight for 0.4 s, then gives up. It never searches again. **Flares are automatic:** the missile warning sensor drops a pair every 0.5 s while a missile it has seen is 2.5 to 0.3 s from impact, until they run out (24, so about five missiles' worth). The pilot's job is to make them work: off the burner, and put the missile on your beam so you are cold and the flare separates across its view. Dev mode can turn the button back on (Flares page).
- **Gun.** 30 rounds/s at 1,000 m/s on top of the jet's own velocity; rounds slow in the air and drop. A round hits when its path goes through the jet's shape: an ellipsoid of the airframe's length, span and height (15 × 11.5 × 3 m, `Airframe.Length/Span/Height`), turned with the jet. Seen from above that is about 135 m², from the side 35 m², nose-on or from dead astern 27 m², so a deflection shot across the top of a turning jet is the easy one and a head-on or tail-on shot needs the pipper right on. 25 damage a round (four hits kill), 4 s of firing to overheat. The F1 Gun page scales the shape (`GunDef.HitScale`); the jet page sets its length and height. The HUD's lead pip (`Gunnery.Aim`) allows for drag, drop and the target's acceleration: put the nose on it.
- **Warnings** are physical: you see a missile's motor out to 10 km while it burns, and the missile itself inside 2.5 km. There is no lock warning sensor. The headset does sound a "tracked" buzz when an enemy jet your team can see holds a seeker tone on you (`Aircraft.Tracked`): a stand-in for spotting a jet in a firing position, to be confirmed in play-testing. Your team shares what each of you sees.
- **Seeing.** Eyes 3 km with a blind spot in the 45° behind the tail (beyond 800 m), forward radar 15 km and ±45° (5 km against jets below 1,000 m), shared live with the team. A ground-radar sweep updates the map every 45 s, position and heading only, and misses jets below 1,000 m.
- **Dev mode.** F1 opens sliders for the loadout, missile, flares, gun and match numbers (`sim/Tuning.cs`). Changes are saved per machine and don't touch the code defaults.

## Bots

Bots fly the same physics through the same stick (`Autopilot.Steer`: roll the target into the lift plane, pull g for the turn rate wanted). They defend a missile late: until 1.5 s from impact they keep fighting and the dispenser does the flares, then they break hard across its nose, toward the nearest enemy if one is inside 3 km, taking a gun snap shot if the break swings the nose across someone; fire missiles when SHOOT shows and no teammate's missile is already on that target; gun with the lead pip inside 1,100 m; and fight near the best-turn speed (the burner below it). In a turning fight bots fly **tactics** (`BotBrain.Tactics`, numbers on the F1 Bots page). They **aim ahead**: the nose goes where the aim point (the gun's lead, or the lag point) is moving to 0.9 s from now (`SimConfig.BotAimAhead`), not where it is, the way a pilot pulls the pipper through. The autopilot pulls in proportion to the nose's error, so a nose pointed at a lead that sweeps round with a turning target settles several degrees behind it and the gun never comes on; between two equal jets that lag was the whole stalemate. Behind a target that is pulling at least 3 g and closing faster than 40 m/s inside 1,500 m, with the lead more than 15° off the nose, they fly lag pursuit (the nose on where the target was 0.8 s ago, dry power) instead of chasing the lead into an overshoot. They pull as hard as the airframe allows whatever the speed (`BotSustainG` 9 g: an eased pull lost angles it never got back), and with no gun shot near (the lead more than 30° off, or beyond 1,600 m) and under 85% of the best turn speed the nose goes a little low to get the speed back while there is 1,500 m of ground under them. A turning fight that gives a bot no shot for about 25 s (each bot 17 to 33 s, `SimConfig.BotPatience`) is a stalemate; with tactics, either jet's lead within 10° of its nose inside 1,100 m (`BotNearShot`) counts as a shot, since that fight is still going somewhere. In a stalemate a bot with missiles left, or with its gun, runs out at full power, climbing if low, until it is 4 km away or 30 s have passed, then turns back in. A chasing enemy shows it a nose; one that stays shows it a fresh merge. It runs only when the enemy's nose is at least 150° off it (pointed away), since running with their nose on it hands them a shot up the tailpipe, unless the stalemate has lasted 1.5 times its patience. The `Classic` style is the bot without tactics (lead pursuit and flat turns, runs out whatever the enemy's nose does, guns-only stays), kept in the harness as the yardstick. A terrain check looks 9 s ahead on straight and curved paths and pulls up; in a dive it also works out the height a pull-out costs at this speed (roll upright, then 80% of the g the speed allows, over the highest ground under the arc) and starts it in time. In a steep dive the pull-out goes through the canopy, the way the jet already lifts: steering it toward the nose's or the target's heading, which swing about when the nose points nearly straight down, made a jet corkscrew into the ground. Near the ground the pull is allowed the airframe's full 9 g, whatever cap the cruise (4 g), an extension or a slow fight had set (`Autopilot.ApplySafety`). The map's orders fly through the same autopilot, gently and never on the burner.

Without orders, a bot team flies a **team plan** (`sim/Plans.cs`): High, Low, Rush, Bracket, Bait, Stack, Flank, Pincer or Cap, each giving every jet a role (approach height, offset, place in the order, when to commit). The enemy team in a match picks one at random, and the result screen says which. How the plans do against each other is in [strategy.md](strategy.md).

## Positioning phase

Matches start on the map with the teams 30 km apart and already flying. Click to set a waypoint and altitude, click a teammate to fly formation, `Ctrl`+click to select a bot teammate and order it. Go in together, high, low, or split. `Tab` swaps between the map and the 3rd-person view at any time, and the sim never pauses. A formation leader flies a little under cruise so followers can catch up. The map never uses the burner for you.

## Measured (bot vs bot)

`dotnet run -c Release --project tools/BalanceHarness -- 50`. Crashes are counted apart: a jet with fuel left that hits the ground is a bot bug, an empty tank is the clock. Set `CRASHES=1` to list each one.

50 matches per size, all bots freelancing (no team plan), with turning-fight tactics, aiming ahead and gun rounds hitting the jet's shape (2026-12-07, #55):

| Size | Avg length | Gun kills | Missile kills | Crashes (fuelled / empty) | Flameouts | Timeouts | Missiles fired | Hits (Pk) | Decoyed by flares | Extensions |
|---|---|---|---|---|---|---|---|---|---|---|
| 1v1 | 77 s | 30 | 20 | 0 / 0 | 0 | 0 | 269 | 28 (10%) | 256 | 0 |
| 2v2 | 81 s | 96 | 37 | 0 / 0 | 0 | 0 | 551 | 58 (11%) | 532 | 0 |
| 4v4 | 97 s | 203 | 88 | 0 / 0 | 0 | 0 | 1,149 | 113 (10%) | 1,054 | 0 |

With the old 6 m hit sphere and 12 damage a round (same day) the sizes ran 77 s, 80 s and 110 s with 28, 92 and 212 gun kills. The shape alone, at 12 damage, cut gun kills by about a quarter and lengthened every fight (guns-only mirror turning fights 72 s to 103 s, at 20 matches); four hits to kill instead of nine brought them back.

Before aiming ahead (same day) the sizes ran 90 s, 105 s and 135 s with 29, 52 and 158 extensions, and missiles took a larger share of the kills (22, 52, 117): with the nose now on the lead, more fights end to the gun. Before turning-fight tactics 2v2 and 4v4 ran 128 s and 180 s with 6 and 26 flameouts, 3 and 8 timeouts, and 1 and 2 empty-tank crashes: jets out of missiles, or with only a gun, circled until their fuel ran out. The 1v1 style matrix had 0 crashes. Before the pull-out check a fuelled jet could come out of an extension in a steep dive with the cruise cap holding its pull to 4 g and hit the ground. Before the stalemate extension, 1v1 averaged over 330 s with 21 to 35 crashes: both jets sank to the terrain floor in a slow, flat turning fight nobody could win, and circled until the tanks ran dry. Most misses are flares; almost none run out of energy, because bots fire only on SHOOT. In 1v1 style matchups a full bot beats a missiles-only one 72% and a guns-only one 76%, and is about even with one that never defends (53%). Gun kills outnumber missile kills. Bots are a rough guide; play-testing comes first.

**Most 1v1 matches are decided at the first merge.** About 84% end within 8 s of the jets first closing inside 1.5 km, nearly all by a head-on gun pass, which is a coin toss between equal bots. So in the style matrix a tactics bot only about draws with the classic one (53%). The harness's **turning fights** section starts the fight just past a neutral merge instead (two jets passing abeam 300 to 900 m apart, 3 to 6 km up, 170 to 240 m/s; 200 matches each). "Extended" is the share of fights in which either jet ran out of a stalemate:

| Matchup | Row wins (decided) | Avg length | Timeouts | Gun / missile kills | Extensions | Extended |
|---|---|---|---|---|---|---|
| Tactics v Classic | 75% | 54 s | 0 | 117 / 83 | 211 | 60% |
| Guns-only v Classic | 71% | 68 s | 0 | 177 / 23 | 190 | 60% |
| Tactics v Tactics | - | 37 s | 0 | 123 / 77 | 0 | 0% |
| Classic v Classic | - | 64 s | 0 | 86 / 113 | 479 | 100% |
| Guns-only v Guns-only | - | 51 s | 0 | 200 / 0 | 0 | 0% |

With the 6 m sphere (same day, #55) these were 75%, 68%, 39 s, 59 s and 67 s, with 3 extended guns-only mirrors.

Before aiming ahead, 99 to 100% of these fights were extended (Tactics v Classic 63%, Guns-only v Classic 49%, Tactics v Tactics 73 s with 2 timeouts): two equal bots spiralled down to the terrain floor and circled there, one 30° off the other's tail at 400 m, with the nose never quite on the lead, for minutes. Now a tactics mirror ends in a kill in 41 s on average without either jet running, and what extensions remain against the classic bot are mostly the classic bot running on its own clock (and dying for it). Of the three parts, aiming ahead is the one that ends the circle (without it, and with the other two, mirror fights ran 140 s and 98% were extended, though the tactics bot then beat the classic one 90%, nearly all as it ran). Pulling the full g takes extended fights from 87% to 63% against the classic bot and from 19% to none in the mirror, for about 5 points of win rate against the classic bot; counting a near shot as a shot is worth about 12 points (66% without it): the bot no longer runs in front of a nose.

## Network test

The match runs server-authoritative through simulated links (`sim/net`, headless, `dotnet run -c Release --project tools/NetTest -- 10`). The server owns the only stepped `World` and sends a snapshot 20 times a second (`SimConfig.SnapshotInterval`): every jet (pose, motion, the flight computer's memory, engine, fuel, health, pylons and stores, seeker lock), every missile and gun round, and the radar blips; about 7.6 KB/s per client in 1v1, 15 KB/s in 2v2. Each client sends its stick and buttons every tick (under 2 KB/s); the missile button travels as a running shot count, so a lost packet cannot swallow a shot. Each link adds a one-way delay, up to 10% jitter, and drops 2% of messages each way.

**Server.** Each server tick flies one input slot per remote jet, in order, a fixed delay after the client made it: the longest trip seen lately, about one way plus the jitter. A lost input's slot flies on the freshest input that has arrived. Every input is flown exactly once, so the ack in a snapshot ("inputs up to tick N are in this state") lines up tick for tick with the client.

**Own jet: predicted.** The client flies its jet the moment it makes an input, through the same `Aircraft.Fly` the server uses. On each snapshot it puts the jet back where the server had it, flight computer included, and flies the inputs the server has not applied yet again. The distance this moves the jet is the correction.

**Other jets: interpolated.** The client keeps the snapshots it receives and shows the others 100 ms (`SimConfig.InterpolationDelay`, two snapshots) behind its estimate of the server's clock (the shortest trip lately), on a cubic through both snapshots' positions and velocities. Past the newest snapshot it dead-reckons for at most 250 ms. Missiles, gun rounds, radar, stores and the match come from the newest snapshot as they are.

**Gun hits: lag compensated.** A pilot aims at the other jets as its client shows them, which at 150 ms one way is about 0.4 s in the server's past (the input's trip, the snapshot's trip, and the 100 ms of interpolation). Each input says how many ticks behind it the others were shown (its view lag); the server adds the input's own delay and rewinds the other jets that far for every gun round the jet fires (`Aircraft.ViewDelay`, carried by the round as `Bullet.Rewind`, at most 0.7 s, `SimConfig.MaxRewind`). It keeps 2 s of jet positions and attitudes (`PoseHistory`) and tests the round's path against where each jet was, and how it was turned, at the matching moment, between ticks. The shooter is never rewound: its jet is predicted, so the server has it where its pilot saw it. The cost falls on the target: it can be hit up to that rewind after it turned out of the shooter's lead, as its own screen saw it. Missiles are not rewound (they fly for seconds and guide themselves). A local match has no history, so nothing changes there.

40 matches per link, 1v1, bots on every client (2026-12-07). Interpolation error is the other jets against where the server had them at the moment shown; "behind now" against where they are now. Hits per 100 rounds is the bots' accuracy; "none" is the same link without lag compensation.

| One-way delay | Avg length | Kills (gun / missile / crash) | Gun hits per match (none) | Hits per 100 rounds (none) | Crashes without prediction | Input delay | Round trip | Correction, mean / max | Interpolation error | Behind now |
|---|---|---|---|---|---|---|---|---|---|---|
| none (local) | 78 s | 25 / 15 / 0 | 3.5 | 12.0 | - | - | - | - | - | - |
| 0 ms | 79 s | 23 / 18 / 0 | 2.7 (2.5) | 10.1 (9.6) | 0 | 0 ms | 17 ms | 0 / 0 m | under 0.01 m | 21 m |
| 100 ms | 81 s | 23 / 17 / 0 | 3.0 (3.0) | 9.0 (8.1) | 0 | 117 ms | 250 ms | 0 / 0.1 m | under 0.01 m | 45 m |
| 150 ms | 77 s | 22 / 18 / 0 | 3.2 (2.9) | 11.2 (8.2) | 24 | 167 ms | 350 ms | 0 / 0.1 m | under 0.01 m | 56 m |
| 250 ms | 80 s | 20 / 21 / 0 | 2.8 (2.0) | 9.9 (4.8) | 40 | 283 ms | 572 ms | 0 / 3.7 m | under 0.01 m | 76 m |

Without prediction (step 1, every jet as the newest snapshot had it) a bot flying its own jet from state a round trip old swings its roll loop stop to stop and spirals into the ground: 24 of 40 matches at 150 ms, all 40 at 250 ms. With prediction no bot crashes. Corrections are near zero because the sim is the same code on both ends and inputs line up with server ticks; a lost input costs centimetres, and the rare metres are the server's input delay stepping a tick when jitter moves the longest trip. The other jets are drawn where they really were, but about 50 to 70 m behind where they are now.

Without lag compensation that costs less than the 50 m suggests: accuracy falls from 10 to 8 hits per 100 rounds at 150 ms and 5 at 250 ms, because many gun hits are head-on passes, where a target drawn late along the line of sight only shifts the round's time of flight. With it the bots hit 9 to 11 per 100 rounds at every delay, close to the local match's 12. Since gun rounds hit the jet's shape (#55) accuracy is about a third of what it was against the 6 m sphere (31.7 per 100 rounds locally, 34 at 150 ms) and a kill takes four hits instead of nine, so gun kills per match hardly moved. Which fights reach guns range moves the per-match numbers by about 10% between runs; accuracy is the steadier measure.

**Feeling it in the game (#20).** The dev menu's Network test page (F1, off by default) plays the local match the same way: `sim/net/NetSession.cs` keeps the set-up match as the server, flies the player's jet there from inputs (`RemotePilot`), and gives the game a `NetClient`'s world to draw, hear and fill the HUD from, through two links with the chosen delay, jitter and loss. The bots stay on the server, as on a host. Events (kills, hits, launches, the match's end) reach the client with the first snapshot at or after them, a trip late and exactly once, as a reliable channel would; map orders go to the server at once. While it is on, an amber line at the bottom of the HUD shows the link and the measured round trip. What the player feels that the bots in NetTest do not: the own jet answers at once, but own gun rounds and missiles appear only when a snapshot brings them, a trip late, and missiles and rounds step at the 20 Hz snapshot rate.

**Determinism.** On one machine and runtime the same seed and the same inputs give the same match bit for bit: a minute of seeded 2v2s (chained back to back, since one can be decided early) hashed every tick repeats exactly, also after and beside other matches in the same process (`tools/SimTests/DeterminismTests.cs`). Across machines it is not guaranteed (platform maths in `MathF`), so only the server steps the real world; see [decisions.md](decisions.md).

## Open questions

1. **Bot fights.** Tactics win turning fights against the old bot (78%, guns-only 61%) and mirror turning fights end in a kill without an extension, but most 1v1 matches are still decided by the first head-on pass (#33).
2. **Does a triangle emerge?** Measured for team plans in [strategy.md](strategy.md): none at 2v2 and one counter cycle at 4v4 (round 8, after bots aim ahead; round 7 had two at 2v2). Low is the weakest plan; Cap leads at both sizes.
3. **Jets.** More airframes once one plays well.
4. **Rounds.** Best-of-N between rounds.

## The flight sim

`sim/flight/`: a six-degree-of-freedom rigid body stepped at 240 Hz. Lift, drag, stall, wave drag, control surfaces with rate limits, engine spool and thrust lapse, and burning fuel making the jet lighter. Turn rate, top speed and climb come out of these; they are never set directly.

The pilot never flies that directly. A fly-by-wire layer (`FlyByWire`) turns the left stick into a g request and a roll rate, keeps turns coordinated, and stays inside the g and stall limits. L1/R1 are on/off buttons, so they ramp a sideslip request instead of stepping the rudder, with less of it at high speed. With the stick centred the jet levels small banks and keeps steep ones. It moves alpha toward what the stick asks no faster than the elevator can stop it (`PitchBrakeShare` of its authority, after the time it takes to swing over), so a slow full push or pull from trim makes one approach to the alpha limit: at 80 to 130 m/s and 1,000 to 9,000 m it passes the limit by at most 0.01 rad (it was up to 0.18 rad, with a wobble) and reaches it about 0.2 s later than before. Above about 150 m/s nothing changes.

Measured for the default light fighter at 1,000 m: cruise 200 m/s, burner 399 m/s (Mach 1.2), best turn 33 deg/s at 142 m/s (243 m radius). Eight jets simulate 10 s in about 36 ms.

## The look

Everything is built in code; there are no art files.

- **Ground:** `sim/flight/Terrain.cs` makes a 102 km height grid from a seed (sea, lowlands, ridged mountains to about 2,500 m) that repeats without a seam. The game draws exactly those heights, so what you see is what you hit. One grid, fine under the camera and coarse at the edge, slides with the camera.
- **Sky and air:** a sky with a sun, haze that thickens near the ground, and fair-weather cumulus with flat bases between 2,300 and 3,300 m. The clouds repeat every 36 km around the camera.
- **Jet:** true size (15 m long), with flaperons, all-moving tails and a rudder that follow the flight computer. It has a burner flame, a glowing nozzle and navigation lights.
- **Speed and load:** specks in the air stream past, wingtip vortices and wing vapour appear under g, and a vapour cone shows near Mach 1.

`godot --path . -- --flight --shot=<folder>` flies six set pieces and saves a picture of each, for checking the look without playing.
`godot --path . -- --shot=<folder>` saves the menu, then a 4v4 with a bot in your seat at the start, the first merge and the first missile.
