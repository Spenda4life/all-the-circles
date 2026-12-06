# Roadmap

## Now: flight sim rebuild
- [x] Flight slice: physics, fly-by-wire, controls, chase camera, HUD, sliders
- [ ] Flight feel approved by play-testing
- [x] Visual slice: jet model, sky, clouds, terrain, sea, speed effects
- [ ] Visuals approved by play-testing
- [x] Weapons and sensors on the new physics, then bots (the match now flies the flight sim; the arcade model is gone)
- [ ] Match approved by play-testing: controls, lock, flares, guns, map orders
- [x] Generated sound on the flight sim: missiles, flare pairs, explosions, seeker tone, missile warning
- [ ] Sound approved in a live match (the "tracked" buzz, flare pairs, seeker tone on the 0.6 s lock)
- [x] Bots finish 1v1 fights: a stalemated turning fight is left and re-entered (1v1 averages 103 s, no fuel-out crashes)
- [x] No fuelled bot flies into terrain: a pull-out check in dives, full g near the ground (0 fuelled crashes in 50 matches per size)
- [ ] Bots win turning fights on tactics, not only by extending
- [ ] Network test with simulated delay (step 1 done: snapshots and inputs over a simulated link, `tools/NetTest`; next, client prediction and interpolation)
- [ ] Jets and balance; check whether the triangle still emerges

## Retired: arcade prototype
The first sandbox (three jets, the Missile > Boost > Turn triangle, the countermeasure turn rule, shot quality, the jet picker) was dropped for good on 2026-12-05 by the owner's decision; the match flies only the flight sim now. Its map orders, bots-as-teammates, sim tests and balance harness carried over. Nothing in the phases below brings the arcade rules back.

## Phase 2: make it feel right
- [ ] Play-test the feel: seeker tone, flares, burner, energy bleed, guns
- [ ] Rounds: best-of-N with re-picks
- [ ] Better bots: slash and extend, split and bracket

## Phase 3: networking
- [ ] Server-authoritative sim (it is engine-free already), client prediction and interpolation
- [ ] Lobby, team select, aircraft pick; bots fill empty slots
- [ ] Deterministic replays

## Phase 4: content and presentation
- [ ] Aircraft models, effects, sky, terrain and terrain masking
- [ ] Maps of different sizes
- [ ] Stealth and AWACS, if the core wants them

## Phase 5: online
- [ ] Matchmaking, ranking, cosmetic progression
