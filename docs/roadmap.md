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
- [x] Radar gives you away: measured, didn't help silent plans, parked on `radar-rwr-experiment` ([strategy.md](strategy.md) round 3)
- [ ] Information and stealth, take two: direction-only warning, or hiding in clouds and valleys
- [x] Loadout: fuel, missiles and flares traded by weight; picker on the menu; plan roles carry loadouts ([strategy.md](strategy.md) round 4)
- [x] Pylons: four pylons in mirrored pairs (missiles, flare pods, jammer pods), fuel fixed; jammers on the low roles revived Low and Flank, eight cycles at 2v2 ([strategy.md](strategy.md) round 5)
- [x] Low never pays: jammer pods fixed it (20% → 40% at 2v2)
- [x] Speed brake removed: one less control; bots idle the engine to slow down
- [ ] Bots that never defend beat full bots (about 70%) since flares went automatic: beaming costs more than it saves
- [ ] Rush needs a new edge now fuel isn't a loadout choice
- [ ] More cycles at 4v4: big teams blur the plans
- [ ] Try strategic mechanics that would create a counter cycle; keep the ones the matrix shows working

**Bar 1, the match plays well**
- [ ] Match approved by play-testing: controls, lock, flares, guns, map orders
- [ ] Bots finish 1v1 gun fights instead of circling until the fuel runs out

## Next: prove it online
- [ ] Network test with simulated delay
- [ ] Server-authoritative sim (it is engine-free already), client prediction and interpolation
- [ ] Lobby, team select; bots fill empty slots
- [ ] Deterministic replays

## On hold: sound
- [ ] Decide recordings (licensed) or our own generated sound. Candidate pack the user liked: Magic Sound Effects "Aircraft Engines" (itch.io). A reworked synth and a half-built recordings loader are parked on the `sound-pass-wip` branch, not yet heard.
- [ ] Flares: rapid-fire clicking (the user's note)

## Later
- [ ] More jets and balance; check whether a rock-paper-scissors comes out of the physics
- [ ] Rounds: best-of-N
- [ ] Maps of different sizes, terrain masking
- [ ] Stealth and AWACS, if the strategy wants them
- [ ] Matchmaking, ranking, cosmetic progression
