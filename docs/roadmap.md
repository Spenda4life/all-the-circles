# Roadmap

## Phase 1: design + offline sandbox *(this round)*
- [x] Design doc: core systems, five aircraft, counter loop
- [x] Pure C# simulation (`Assets/AllTheCircles/Sim`): energy flight model, radar/visual sensors, notch, datalink, RWR, radar/IR missiles with proportional navigation, guns, chaff/flares, jamming, elimination
- [x] Bot AI: notch/drag/break defence, BVR shots with crank, merge with IR and guns, extend, AWACS station-keeping and jamming
- [x] Godot sandbox (ported from the original Unity sandbox): runtime-built arena, primitive aircraft, mouse-aim flight, HUD (RWR, scope, lock/shot status, notch cue, gun pipper), aircraft select, 1v1–4v4 vs bots
- [x] Unit tests and a bot-vs-bot balance harness that run without an engine

## Phase 2: make the loop feel right
- [ ] Play-test every aircraft in the sandbox. Tune feel: aim sensitivity, camera, turn rates, missile ranges.
- [ ] Fix the open balance items: Stealth too strong, AWACS not worth a fighter slot (see design.md)
- [ ] Decide on an IRST for the Dogfighter, an AWACS rework, and IR missiles for the Interceptor
- [ ] Rounds: best-of-N with re-pick between rounds
- [ ] Better bots (2v2+ teamwork: bracket, escort the AWACS, focus fire)
- [ ] Audio: RWR tones, IR growl/tone, missile launch, gun

## Phase 3: networking
- [ ] Choose the architecture. The leading option is a server-authoritative dedicated server running the same `Sim` assembly headless (it's engine-free already), with client-side prediction for your own aircraft and interpolation for others. The alternative is Godot's high-level multiplayer API (MultiplayerAPI / ENet).
- [ ] Lobby: create/join, team select, ready-up, aircraft pick with the one-AWACS limit
- [ ] Bots fill empty slots
- [ ] Deterministic replay from seed + inputs (the sim is deterministic already, which helps debugging)

## Phase 4: content and presentation
- [ ] Real aircraft models, effects, sky, terrain
- [ ] Terrain masking and look-down clutter (low-level ingress)
- [ ] Maps with different sizes and features

## Phase 5: online
- [ ] Matchmaking, ranking, progression (cosmetic only, so balance stays the RPS loop)
