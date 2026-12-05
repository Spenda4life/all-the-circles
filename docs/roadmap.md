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

**Bar 2, strategy you can simulate** *(next)*
- [x] Strategy matrix: bots that follow distinct team plans, run against each other, results as a win-rate table ([strategy.md](strategy.md))
- [x] Find the gaps: Low and Rush never pay, Stack and Bait have no answer, Cap against Cap stalls
- [ ] Decide what forces a team to commit (vision question)
- [x] Automatic flares: one less button, same results ([strategy.md](strategy.md))
- [x] Low-and-fast flank and Pincer plans: Pincer is a top plan, first cycles at 2v2
- [ ] Radar gives you away (information and stealth)
- [ ] Loadout: fuel, missiles and flares traded by weight
- [ ] Try strategic mechanics that would create a counter cycle; keep the ones the matrix shows working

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
