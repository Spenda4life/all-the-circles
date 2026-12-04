# Roadmap

## Now: flight sim rebuild
- [x] Flight slice: physics, fly-by-wire, controls, chase camera, HUD, sliders
- [ ] Flight feel approved by play-testing
- [x] Visual slice: jet model, sky, clouds, terrain, sea, speed effects
- [ ] Visuals approved by play-testing
- [ ] Network test with simulated delay
- [ ] Weapons and sensors on the new physics, then bots
- [ ] Jets and balance; check whether the triangle still emerges

The phases below belong to the older sandbox.

## Phase 1: arcade core *(this round)*
- [x] Missile > Boost > Turn > Missile sim, three jets, fuel, auto-lock, one countermeasure
- [x] Bots, balance harness with a verb matrix, sim tests
- [x] Map command view, orders and formation
- [x] Procedural sound
- [x] 3rd-person HUD and simplified controls

## Phase 2: make it feel right
- [ ] Play-test the feel: lock tone, countermeasure timing, burner, turn bleed, guns
- [ ] Fix Interceptor vs Fighter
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
