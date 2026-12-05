# Roadmap

*What we're doing and in what order. Why is in [vision.md](vision.md); the game as built is in [design.md](design.md).*

## Done: flight sim rebuild
- [x] Flight slice: physics, fly-by-wire, controls, chase camera, HUD, sliders
- [x] Flight feel approved by play-testing (2026-12-03)
- [x] Visual slice: jet model, sky, clouds, terrain, sea, speed effects
- [x] Visuals approved by play-testing (2026-12-04)
- [x] Weapons, sensors and bots on the new physics; the match flies the flight sim and the arcade model is gone

## Now: find the game
Test both bars from the vision before building more.

**Bar 2, the board-game test** *(next)*
- [ ] Write the current rules as a board game: map, turns, resources (fuel, energy, heat, missiles, flares), what each move costs and what it counters
- [ ] Find the gaps: decisions with no counter, resources that never run short, phases with nothing to decide
- [ ] Propose and try strategy changes on paper first, then in the sim

**Bar 1, the match plays well**
- [ ] Match approved by play-testing: controls, lock, flares, guns, map orders
- [ ] Bots finish 1v1 gun fights instead of circling until the fuel runs out

## Next: prove it online
- [ ] Network test with simulated delay
- [ ] Server-authoritative sim (it is engine-free already), client prediction and interpolation
- [ ] Lobby, team select; bots fill empty slots
- [ ] Deterministic replays

## Later
- [ ] More jets and balance; check whether a rock-paper-scissors comes out of the physics
- [ ] Rounds: best-of-N
- [ ] Maps of different sizes, terrain masking
- [ ] Stealth and AWACS, if the strategy wants them
- [ ] Matchmaking, ranking, cosmetic progression
