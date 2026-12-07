# Roadmap

*What we're doing and in what order. Why is in [vision.md](vision.md); the game as built is in [design.md](design.md).*

## Done: flight sim rebuild
- [x] Flight slice: physics, fly-by-wire, controls, chase camera, HUD, sliders
- [x] Flight feel approved by play-testing (2026-12-03)
- [x] Visual slice: jet model, sky, clouds, terrain, sea, speed effects
- [x] Visuals approved by play-testing (2026-12-04)
- [x] Weapons, sensors and bots on the new physics; the match flies the flight sim and the arcade model is gone

## Now: play online with friends
The only milestone for now (2026-12-07): one player hosts a match on their own PC and friends join over the network. Design in [network.md](network.md), decisions in [decisions.md](decisions.md).
- [x] Server-authoritative host: the host's game runs the match, remote players' sticks fly their jets
- [x] Client prediction for your own jet, interpolation for everything else, events and map orders delivered
- [x] Plain UDP behind a swappable transport; fake lag and loss for testing (`--netlag`, `--netloss`)
- [x] Lobby: host, join from a LAN list or by address, team and pylon pick, bots fill empty seats
- [x] A friend who drops out is replaced by a bot; the host's dev-menu values apply to everyone for the match
- [ ] Play-tested with friends on a LAN
- [ ] Play-tested over the internet (port forwarded)
- [ ] Lag compensation for gun hits, if internet play shows the lead is off
- [ ] A relay or rented server, so nobody has to forward a port (Steam relay if the game goes on Steam)

## Paused: find the game
Test both bars from the vision before building more. Resumes after online play.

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
- [x] Bots that never defend beat full bots (76%): bots now break late and keep fighting until then, and it's even (50 to 55%)
- [ ] Rush needs a new edge now fuel isn't a loadout choice
- [ ] More cycles at 4v4: three after the late break ([strategy.md](strategy.md) round 6), Cap and Pincer lead
- [ ] Try strategic mechanics that would create a counter cycle; keep the ones the matrix shows working

**Bar 1, the match plays well**
- [ ] Match approved by play-testing: controls, lock, flares, guns, map orders
- [x] Generated sound on the flight sim: missiles, flare pairs, explosions, seeker tone, missile warning
- [ ] Sound approved in a live match (the "tracked" buzz, flare pairs, seeker tone on the 0.6 s lock)
- [x] Bots finish 1v1 fights: a stalemated turning fight is left and re-entered
- [ ] Bots win turning fights on tactics, not only by extending; no fueled bot flies into terrain

## Next: after online play
- [ ] Deterministic replays
- [ ] A headless dedicated server program (the server code in `sim/Net` is already engine-free)

## Sound
Generated sound is in the game (`game/Audio`, PR #7); `tools/SoundLab` renders it to WAV.
- [ ] Decide whether to stay generated or move to recordings. Candidate pack the user liked: Magic Sound Effects "Aircraft Engines" (itch.io). An older reworked synth and a half-built recordings loader are parked on `sound-pass-wip`.
- [ ] Flares: rapid-fire clicking (the user's note)

## Later
- [ ] More jets and balance; check whether a rock-paper-scissors comes out of the physics
- [ ] Rounds: best-of-N
- [ ] Maps of different sizes, terrain masking
- [ ] Stealth and AWACS, if the strategy wants them
- [ ] Matchmaking, ranking, cosmetic progression
