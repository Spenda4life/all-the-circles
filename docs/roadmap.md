# Roadmap

*What we're doing and in what order. Why is in [vision.md](vision.md); the game as built is in [design.md](design.md).*

## Done: flight sim rebuild
- [x] Flight slice: physics, fly-by-wire, controls, chase camera, HUD, sliders
- [x] Flight feel approved by play-testing (2026-12-03)
- [x] Visual slice: jet model, sky, clouds, terrain, sea, speed effects
- [x] Visuals approved by play-testing (2026-12-04)
- [x] Weapons, sensors and bots on the new physics; the match flies the flight sim and the arcade model is gone
- [x] Sim tests cover the weapon and flight rules in design.md: missile give-up, proximity fuse, seeker memory, flare burn-out, gun rounds, fuel burn, engine spool and lapse, fly-by-wire limits (#13)
- [x] Balance harness writes JSON (`--json`), diffs two runs (`--compare`) and checks itself for determinism (`--determinism`) (#16)

## Now: play online with friends
The only milestone for now (2026-12-07): one player hosts a match on their own PC and friends join over the network. How it works: [network.md](network.md).
- [x] Network test with simulated delay: snapshots and inputs over a simulated link (step 1), client prediction of the own jet and interpolation of the others (step 2), lag compensation for gun rounds (step 3), `tools/NetTest`; at 150 ms one way corrections are centimetres, no bot crashes, and gun hits per match are within 4% of a local match
- [x] In-game latency toggle for play-testing (#20): the dev menu's Network test page plays the match through the simulated links
- [x] Server-authoritative host on a player's PC: friends' sticks fly their jets through `RemotePilot`, gun rounds rewound, the network test's prediction and interpolation on the clients
- [x] Plain UDP behind a swappable transport; fake lag and loss for testing (`--netlag`, `--netloss`)
- [x] Lobby: host, join from a LAN list or by address, team and pylon pick, bots fill empty seats
- [x] A friend who drops out is replaced by a bot; the host's dev-menu values apply to everyone for the match
- [x] A friend who drops out (a crash, a Wi-Fi gap) comes back to the running match and takes their jet back: a seat key per install, the host keeps the seat, the client retries for 30 s (#78)
- [x] Play-test evidence: every offline and hosted match saves a replay that checks itself once a second and names its build, the host a net log beside it and each client its own; `BalanceHarness -- replay <file>` plays one back with its own tuning (#94)
- [x] Smoke test of the real game: `tools/smoke-online.sh` runs headless host and join copies (clean link, bad link, rejoin) and checks the `game/` side of online play; a `--quit` copy also quits when the host ends first (#100)
- [x] Network feel approved by play-testing: the owner flew with 150 ms of fake lag (`--netlag`) on 2026-12-09 and it "seemed fine"; 100 ms, the easier case, was not tried separately
- [x] Every input rebindable on Keybinds (the Esc menu on every screen, and Settings) (keyboard, mouse and controller, grouped by screen); right stick flies and left stick looks by default, swappable there
- [ ] Play-tested with friends on a LAN
- [x] Friends install it like a game: a Windows Setup.exe on GitHub Releases (shortcuts, uninstaller, firewall rule), cut with `tools\Release.ps1`; the version shows on the menu (supersedes #101's zip)
- [x] The game says when a newer release is out: an installed release asks GitHub Releases once at start and the menu shows "Version X.Y.Z is out" (a click opens the releases page); a host refusing an older build gives the link too (#127)
- [x] The installed game updates itself: when it opens it downloads the latest GitHub release, installs it and opens the new version; releases are still cut by hand
- [x] The version shows on the main menu, the join screen and in the lobby
- [x] Same build only online: the hello carries the build (version, commit, commit time) and the host refuses any other, even at the same protocol; both sides are told who is behind, with an update button for whoever is, and the LAN list greys out hosts on another build (#128)
- [x] A friend's jet no longer locks up on its last stick when their game hitches or the route slows down: the host flies the newest input and moves its slots to it (play-test of v0.2.0)
- [x] Played over the internet with a friend, port forwarded: it worked (owner, 2026-12-09)
- [x] Flares drawn and heard on clients: each released pair rides once on its event and the client flies it (#75)
- [x] Flares drawn and heard in the dev menu's Network test, on the same `NetClient` code as online (#82)
- [x] Every packet fits one 1,200-byte datagram at 4v4, gun rounds included: snapshots made per client and packed, rounds named and flown by the client (#76)
- [x] The host survives garbage, hostile and badly ordered packets: every receive path checked and bounded, packets speak only for their own address, strangers forgotten, a fuzz and forged-packet tests (#77)
- [x] The host's lobby offers to open UDP 47800 on the router by UPnP while hosting (10-minute lease, renewed, removed on leaving) and says what the router answered, double NAT included (#102)
- [x] The host's lobby shows the public address friends type, with Copy and Hide (owner's ask, 2026-12-24)
- [ ] Connect without port forwarding, by swapping addresses (owner's ask, 2026-12-24): built as a test and passes through simulated routers; still to try between two homes
- [ ] A relay or rented server, so nobody has to forward a port

## Attack and defend
One team defends an airfield, the other destroys it ([design.md](design.md#attack-and-defend); owner's ask, 2026-12-24).
- [x] The rules, the field on the terrain, lock, missiles and guns on it, and the four ways it ends
- [x] Online: lobby, LAN list, snapshots and events; replays, the debrief's track of its health, no final kill replay when the field ends it
- [x] The field drawn in the debrief, with its health and the mark where it was destroyed
- [x] Bots that attack and defend it, and their numbers in design.md
- [x] Its own island map, attackers 20 NM out in a random direction, a carrier group as the clock in place of the SAM trucks, two rounds with the sides changed over (owner, 2026-12-25)
- [x] Bombs in place of missiles at the base, a small island chain, 15 NM starts, the carrier group at the island at 6:00 (owner, 2026-12-30)
- [x] Bombs with a braking tail: a hit takes a run at the base, not a toss from 7 NM (owner, 2026-12-30)
- [x] A debrief between the rounds, a full second round, and a start that doesn't tell defenders where the attack comes from (owner, 2026-12-30)
- [x] Bots that defend better, and attacking evened out by team size with Hard bots (37, 27 and 30% at 1v1, 2v2 and 4v4; 33, 60 and 81% before; owner, 2026-12-30)
- [ ] Play-tested

## Paused: find the game
Test both bars from the vision before building more. Resumes after online play.

**Bar 2, strategy you can simulate** *(next)*
- [x] Strategy matrix: bots that follow distinct team plans, run against each other, results as a win-rate table ([strategy.md](strategy.md))
- [x] Find the gaps: Low and Rush never pay, Stack and Bait have no answer, Cap against Cap stalls
- [x] Decide what forces a team to commit: fuel for now; later SAM sites closing in from the edges (owner, 2026-12-10, [decisions.md](decisions.md))
- [x] SAM sites move in from the map's edges and shrink the arena: the SAM ring closes from 35 km to 4 km between 1:00 and 5:30; Cap v Cap no longer draws (#113, [strategy.md](strategy.md) round 19)
- [x] Fuel burn follows the air like thrust: rated at the 4,000 m spawn height, less high up, more low down, no ram factor (#114, [decisions.md](decisions.md))
- [x] Mobile SAM sites replace the closing ring: trucks spawn at 1:00, drive in and fire real missiles (owner, 2026-12-24, [decisions.md](decisions.md))
- [x] SAM sites come up at random all over the map, ring by ring, two missiles at a time, each with a radar sweep on the TSD in place of the line of its reach (owner, 2026-12-30, [decisions.md](decisions.md))
- [x] SAM sites need line of sight, are labelled on the TSD, and say no more on the HUD than "SAM site detected" (owner, 2026-12-29, [decisions.md](decisions.md))
- [x] A mid-air between the last jets is a draw, so ramming can't win, and flares weigh nothing (owner's asks, 2026-12-30)
- [x] No draws and no time limit: SAM trucks come up nearer and nearer the middle until a side has won (owner, 2026-12-29, [decisions.md](decisions.md))
- [x] Fuel cut as a mechanic: the burner costs threat, the SAM ring is the clock, and the HUD shows your own threat (owner, 2026-12-21, [decisions.md](decisions.md)); this retires the two fuel items above and the best-endurance cruise idea (#114)
- [x] Textbook merge: rear-aspect seekers, mid-air collisions, bots aim to miss (#104, owner); play-test the merge and the circle fight
- [x] Mid-airs on the drawn jet: wings, fin and fuselage collide when they touch, not only a centre through an ellipsoid (#156); play-test one-circle gun passes
- [x] Automatic flares: one less button, same results ([strategy.md](strategy.md))
- [x] Manual rapid-fire flares (owner's ask, 2026-12-15): hold E or LT for a fan of 20 a second with thick smoke trails; 60 a jet; automatic dispenser off
- [x] Low-and-fast flank and Pincer plans: Pincer is a top plan, first cycles at 2v2
- [x] Radar gives you away: measured, didn't help silent plans, code on the `radar-rwr-experiment` branch ([strategy.md](strategy.md) round 3)
- [x] Information and stealth, take two: a radar heard as a bearing, silent low roles on the datalink: helped the listener again (High +6 at 2v2, no cycle at 4v4), left in as a switch, off ([strategy.md](strategy.md) round 14)
- [ ] Information and stealth, take three: hiding in clouds and valleys
- [x] Loadout: fuel, missiles and flares traded by weight; picker on the menu; plan roles carry loadouts ([strategy.md](strategy.md) round 4)
- [x] Pylons: four pylons in mirrored pairs (missiles, flare pods, jammer pods), fuel fixed; jammers on the low roles revived Low and Flank, eight cycles at 2v2 ([strategy.md](strategy.md) round 5)
- [x] Low never pays: jammer pods fixed it (20% → 40% at 2v2)
- [x] Speed brake removed: one less control; bots idle the engine to slow down (back as a held button for the player, owner's ask, 2026-12-22)
- [x] Bots that never defend beat full bots (76%): bots now break late and keep fighting until then, and it's even (50 to 55%)
- [ ] Rush needs a new edge (since turning-fight tactics it sits mid-table: 47% and 49% in [strategy.md](strategy.md) round 16)
- [ ] More cycles: eleven at 2v2 and two at 4v4 with rear-aspect seekers and mid-airs (#104, [strategy.md](strategy.md) round 16), from seven and one after the turn for lower ground (#96, round 15); Low trails at both sizes
- [ ] Try strategic mechanics that would create a counter cycle; keep the ones the matrix shows working

**Bar 1, the match plays well**
- [ ] Match approved by play-testing: controls, lock, flares, guns, the large TSD
- [x] Generated sound on the flight sim: missiles, flare pairs, explosions, seeker tone, missile warning
- [x] Master caution replaces the "tracked" buzz and the missile warble (owner, 2026-12-10)
- [x] Seeker growl tuned by the owner: it barely climbs while the seeker settles (2026-12-10)
- [ ] Sound approved in a live match (the master caution, flare pairs, seeker tone on the 0.6 s lock)
- [x] Bots finish 1v1 fights: a stalemated turning fight is left and re-entered
- [x] The two-circle stalemate measured (#155): from a sustained-turn tail chase the bots never lock up (a near shot by 6 s, then re-merges every 8 to 10 s); they seldom leave (1 to 31 of 200 fights for nine ways to go), so no way of leaving is shown to pay; a physics or weapons call is the owner's (#37)
- [x] No fuelled bot flies into terrain: a pull-out check in dives, full g near the ground; the check counts the dive a jet is curving into and the slope on the pull's side, and no steeper dive near the floor, so slow rolling fights over the hills no longer end in the ground (#60); a slow jet turns for lower ground instead of zooming up a slope it can't out-climb, so the harness-only variant jets have one in `jets 200 1` (was five) and none in `jets 100 2` (was one) (#71)
- [x] Turning-fight tactics: lag pursuit, best-turn speed, no running in front of a nose; tactics beat the old bot 63% of turning fights, guns-only bots finish fights
- [x] Bots win turning fights on tactics, not only by extending: they aim ahead of the lead and pull the full g; mirror turning fights end in a kill without an extension, tactics beat the old bot 78% (#34)
- [x] The first head-on pass no longer decides most 1v1 matches: tactics bots jink out of a head-on gun, and the first kill comes at the first merge in 19% of 1v1 matches, was 85% (#33)
- [x] The tactics bot's edge carries into whole 1v1 matches: it points at each head-on re-merge in the turning fight and keeps its pull when slow, and beats the old bot 58% of whole matches in the style matrix and 63% of 800 in `duel` (was 50%) and 86% of turning fights (was 72%); with the 6 m sphere, where it was tuned, 66% (was 54%) (#54)
- [x] Gun rounds hit the jet's shape (an ellipsoid of its length, span and height, turned with it), not a 6 m sphere; four hits kill (#55)
- [x] The tactics bot wins the first pass too: it jinks from 1,800 m, before the other gun reaches, at a 3° lead, and beats the old bot 75% of whole matches in the style matrix, both sides (was 57%), and 74% of 800 in `duel` (was 62%) (#69)

## Next: after online play
- [x] Deterministic replays: a match records as its start and every jet's input per tick (`sim/Replay.cs`) and plays back with the same state hash on every tick, no bots running (`ReplayTests`, `BalanceHarness -- replay`, #65). Same build only (#94 puts the commit in the file); across machines the float maths may differ
- [x] Simpler flying: no yaw control, turns are always coordinated: within 1.4° of sideslip in turns and full-stick reversals at 100 to 300 m/s, the rudder a third bigger to do it, and bots aim the last degree with a small bank (owner's call 2026-12-09, #115)
- [x] Over-pulling bleeds speed, so energy for turn rate is a real decision (owner's call 2026-12-09, #116): the wing loses its suction past 12° of alpha and the burner gives less thrust slow, so full stick bleeds 41 kt/s through the corner and 20 s on the alpha limit leaves 12°/s at 71 m/s against a best sustained turn of 17.9°/s at 180 m/s (before: full stick held was the best turn there was); the best turn and top speeds are unchanged; the buffet starts with the drag rise; the keyboard's pull stops at the buffet (Ctrl for the limit); harness turn section in `jets` mode
- [x] Limiter off (owner's ask 2026-12-12): Space or LB held lets the pull go past the 24° alpha limit to 70°, into an accelerated stall, below the corner speed only (the g limit stays): a cobra that brings the nose round 95° in 2 s from 110 m/s (59° on the limiter) for three times the energy, with a stall horn, STALL on the HUD and a big wing vapour cloud. Bots don't use it yet
- [x] Stalls (owner's asks 2026-12-15): the stall horn starts at 21° of alpha, short of the limit; past the 27° stall the flow stays separated, the flight computer drops out, the nose breaks down and a wing drops, and the jet dives until alpha is under 12° and the speed is back (2.4 x the stall speed); hands off flies out, holding the pull keeps it stalled; HUD STALL; bots let go
- [x] Limiter off when fast pulls to 1.5 times the g limit, energy for turn, and hard turns take a third more threat off a missile (owner's asks 2026-12-22); bots don't use it yet
- [x] Over-g slowly blacks out the screen from the edges in, and clears when you ease off, slowly since 2026-12-25 (owner's asks 2026-12-22, 2026-12-25)
- [x] Quick stall, horn only with the limiter off (owner's asks 2026-12-22): a wing drops at once, the nose falls about 40° below the horizon, control is back in about 2 s; a full pull on the limiter is quiet
- [x] Clear rules (owner's ask 2026-12-23): the front page explains the game in four moving pictures (six at first; winning and the gun taken off 2026-12-24) and a controls strip, and the jet buttons show each jet from above; a donut's size shows its distance, adjustable on F1
- [x] Range read off the TSD only (owner's ask 2026-12-22): no range on the HUD's enemy marks; round-number labelled range rings on the TSD, and a written range on enemies off its edge
- [x] Lock rework (owner's asks 2026-12-24): lock from heat, aspect and boresight with no distance effect, missiles that track for as long as they have lock and lose it by how hard they must pull, four missiles, 120 flares, better missiles and smoke; play-test it
- [x] Speed donut on every enemy (owner's pick 2026-12-19): ring fill = speed from stall to top speed, range the only number, the designated one white with corner brackets
- [x] HUD situational awareness (owner's ask 2026-12-12): heading tape at the top, enemy tags cut to range and airspeed, altitudes in feet, distances in NM, the lock-cone ring around the nose removed
- [x] Tactical situation display (owner's ask 2026-12-13): the radar scope is a heading-up TSD (own ship low, auto range 20 to 2.5 NM; friendlies and held enemies in full, ground-radar pings that fade), and a match starts flying instead of on the map
- [x] Softer guns (eight hits kill, four before) and smoke from hit jets that grows with every hit (owner's ask 2026-12-22)
- [x] Softer guns again (sixteen hits kill, eight before; owner's ask 2026-12-22). Bot 1v1s draw more for it: 18%, 8% before
- [x] Softer guns once more (25 hits kill; owner's ask 2026-12-23)
- [x] Unlimited gun rounds, overheating after 60 instead of 120 (owner's ask 2026-12-23)
- [x] 30% more gun spread, and a spread slider on the F1 Gun page (owner's asks 2026-12-23)
- [x] Tight formation is one dot on enemy radar (owner's ask 2026-12-22): with the first ground sweep at 10 s, its floor at 5,000 ft, and both shown on the TSD
- [x] A resolution cell for each kind of radar: coarse for the ground radar, fine for a jet's, the ground radar's beam on the TSD lighting up each jet it sees, and a jet radar and locks that ground blocks (owner's asks 2026-12-29)
- [x] Large TSD while spectating (owner's ask 2026-12-21): centred on the jet watched, own team's picture only
- [x] Missiles lock the designated enemy only, from any aspect, faster from behind and close in; no seeker box or lock text (owner's ask 2026-12-23)
- [x] Large TSD (owner's ask 2026-12-21): the map key enlarges the TSD and bandits are designated on it; the full-screen map, orders to teammates and the low/mid/high altitude choice are gone
- [ ] Rethink energy management on the HUD (owner, 2026-12-12)
- [ ] Bots that manage energy, and the right energy strategy winning its situation (owner, #125). Built: the harness's `situations` mode (scripted BFM starts, each saying which strategy should win and why) and the pull rules (`PullRule`: always pull, always manage, situational). Measured: the full pull wins 84 to 95% of decided fights in every situation, the manage ones included, under every bot and physics lever tried; bots still pull to the limit. Measured too (#133): a jet handed 1,800-2,800 m of energy height spends it before the first pass (fast always-pull 57%, situational 26%); a zoom when the edge is there gained 5 to 9 points and was not kept. And (#145): an oblique, climbing entry on the burner carries the whole edge to the first pass, and the fast jet still wins at most 33%; not kept, the first-pass measurement is. Measured too (#188, `SITPROFILE=1`): Pull wins the tail at 1.75-2.00 x its stall speed while turning 1.4°/s slower than Manage, and 56% of those tails come in the first turn: it is energy (the drag of the full pull), not slow-end turn rate. Next: why a slow jet at the alpha limit out-turns the managed one and a fast one alike, and what a jet does with an edge after the first pass (see decisions.md, 2026-12-10 and 2026-12-11)
- [x] Debrief, part 1 of 4 (#136): `sim/Debrief.cs` builds every jet's and missile's track (10 samples a second: speed, height, g, energy) and the event list, gun fire grouped into bursts, from a replay, with the picture at any time for seeking; `BalanceHarness -- replay <file> --debrief` prints it
- [x] Debrief, part 2 of 4 (#137): the viewer in the game, from the results screen (D) or the menu (the newest replay): jets with names and fading paths, missiles with tracks, free, follow and top-down cameras, play and pause, 0.25x to 8x, a timeline to seek; `--debrief=FILE` and `tools/smoke-debrief.sh` run it headless
- [x] Debrief, part 3 of 4 (#138): event markers on the timeline and as animations (tracers, flares, flashes, kill marks), the event log (click to go there), the followed jet's speed, height, g and energy graphs with a second jet's energy to compare
- [x] Debrief, part 4 of 4 (#139): online sessions: a friend's results screen fetches the host's replay (chunks with resends, a hash check, paced at 125 KB/s from the host) and opens the same viewer; `tools/smoke-online.sh` fetches and plays it headless
- [x] Debrief reworked (owner's asks, 2026-12-13): online the host drives it and everyone watches (`DebriefSync`; a client keeps its seat while not flying, the fix for the debrief failing in the first internet game); each jet's speed, height, g and energy by the jet (switchable) instead of the graphs; markers always on; the free camera gone; a jet list to follow any jet; top-down fitted to everyone with pan and zoom
- [x] Debrief: drops, bot takeovers and returns in the event list (#152): the host's seat changes go in the replay (format 5) at the world's tick, each with its own mark
- [x] The final kill in slow motion before the results screen (owner's ask, 2026-12-22): `sim/KillReplay.cs`, `game/KillCam.cs`; on every copy online, skippable.
- [x] EM diagrams (owner's ask): `sim/flight/EmDiagram.cs` (lift limit, g limit, sustained turn, corner, radius and g lines, Ps) from each jet type's own airframe; on the front page and lobby for the picked jet and pylons, and in the debrief for the followed and compared jets with a dot where each is at the playhead
- [x] Two jets (owner's ask): the rate jet (F-16 look) and the radius jet (Super Hornet look) as the standard sim spec flies them, picked on the Jet row offline and online; bots draw one each from the seed; drawn from the owner's F-16 and Super Hornet model files since 2026-12-23
- [x] Jet is the only pre-match choice (owner's ask): pylon picker hidden; every jet carries two missiles and 300 gun rounds, spent is spent
- [x] The jet choice measured as the game ships it (#172, `simrun` match rows): decided for the radius jet, which wins 71% ±2 of bot 1v1s; the one-burst gun alone would bring the rate jet to 47% ±2 ([sims/rate-radius-campaign.md](sims/rate-radius-campaign.md) iteration 15). Which rule, if any, goes into the game is the owner's call
- [x] Loadouts measured on today's sim (#163): no loadout but Missiles x2 helped any plan (jammers at most +4.4 points, Bait's flare pods -4.5), so hiding the picker loses nothing ([strategy.md](strategy.md) round 18)
- [x] Debrief: the follow view is the followed player's own HUD, top-down has no clouds (owner's asks, 2026-12-22): `sim/DebriefWorld.cs`, `PilotView` in the replay (format 7) and in online inputs (protocol 17)
- [x] Debrief: the follow view plays what the followed player heard (owner's ask, 2026-12-24): `sim/DebriefEars.cs`, no change to the recording or the protocol
- [x] A simple front menu (#154): the first screen only starts or joins a match (Fly with match size and pylons, Host, Join, Debrief last match, Settings, Quit); sensitivity, pitch invert, flight test, Dev mode, the build and how to play are on Settings; `--menu-dump` checks it headless
- [x] Free for all (owner's ask, 2026-12-22): 3 to 8 jets, everyone for themselves; offline and online ([design.md](design.md#free-for-all))
- [x] Free for all: getting killed respawns you, and the first to 5 kills wins (owner's ask, 2026-12-30)
- [x] Bot difficulty: Easy, Medium, Hard, one choice for all bots, offline and online (owner's ask, 2026-12-22; [decisions.md](decisions.md))
- [x] Bots limited to what a controller can do, with a reaction delay at every level (owner's ask, 2026-12-31; [decisions.md](decisions.md))
- [x] Bots trained under those limits (generation 20) and jet balance measured again: 47% of 2v2s and 72% of 1v1s for the rate jet
- [ ] Free for all: bots in the radius jet stall into the ground when slow and low late in a match (about 2% to 3% of jets at 5 and 8)
- [x] Camera zoom (owner's ask): wheel or D-pad in flight and while spectating, a slider in Settings; the camera starts farther back, and the Settings page is remembered between launches
- [ ] A headless dedicated server program (the host code in `sim/net` is already engine-free)
- [x] Missiles as threat: built by holding a jet from behind, the burner adds to it, a shot carries it, turning, bleeding energy and flare bursts grind it to zero (owner, 2026-12-16; the threat meter from the cartoon experiment)

## Sound
Generated sound is in the game (`game/Audio`, PR #7); `tools/SoundLab` renders it to WAV.
- [x] Recorded music on the menus and over the final kill's replay, none in a match (owner, 2026-12-23)
- [ ] Decide whether to stay generated or move to recordings. Candidate pack the user liked: Magic Sound Effects "Aircraft Engines" (itch.io). An older reworked synth and a half-built recordings loader are parked on the `sound-pass-wip` branch.
- [ ] Flares: rapid-fire clicking (the user's note)

## Later
- [x] Balance benchmark (owner's ask 2026-12-22): 3,000 fights set to each kind of circle, scored against 50/50 overall and 80% each, with a picture on every sim report
- [x] Balance benchmark in 2v2, with position gained and energy spent (owner's ask 2026-12-30)
- [ ] Give the jets two styles: the radius jet spends early for a quick kill, the rate jet saves energy for a long fight (owner, 2026-12-30)
- [ ] Meet the balance goals (owner, 2026-12-22; 50/50 overall and 70/30 each, lowered from 80/20): 51% overall, rate jet 64% of two-circle, radius jet 62% of one-circle on the new mountains, since slow bots stay in their turn near high ground (69%, 76%, 38% before that; 50%, 67%, 68% on the old map)
- [ ] More jets and balance; check whether a rock-paper-scissors comes out of the physics. Measured 2026-12-07 (#21, `jets` mode): no triangle among three airframe variants. Bots now fly to their jet's strength (#52: a faster jet that turns worse slashes, a jet with missiles to spare ripples); still no triangle, the bigger-wing jet dominates (strategy.md, decisions.md). Physics that give speed, fuel and missiles a reason (#58: dry thrust, induced drag, less fuel, longer-burning missiles): none makes a triangle. A turner whose best turn costs (#63: a lower g limit, down to 6 g; slower roll) and an area-ruled speed jet: none either; the edge is wing loading below the corner speed, not the best turn
- [ ] Rounds: best-of-N
- [x] More terrain and seven random start spots (owner's ask, 2026-12-22)
- [x] A new map: a large lake, two high peaks, one river that cuts a gorge a jet can fly, rolling hills round them, and seven new start spots (owner's ask, 2026-12-31); not yet flown by him
- [x] A burner that climbs and speeds up harder, with threat that builds for as long as it is held (owner's ask, 2026-12-22)
- [x] A stronger burner boost for the radius jet, so it gets its speed back (owner's ask, 2026-12-23)
- [ ] A reason for bots to come off the burner: they hold it through every close turning fight and carry a deadly threat there. Telling them to burn in bursts makes them lose (2026-12-22, [decisions.md](decisions.md)); it needs the burner to give less when slow, heat to cost more in a turning fight, or bots that keep their speed
- [x] Bots go by height above the ground (owner's ask, 2026-12-22): crashes 1.6% to 0.7% of jets
- [x] The old loadouts removed (owner's ask, 2026-12-23): pylons, flare pods and jammers, with other code nothing used; the game plays the same, tick for tick
- [x] Bots drop the burner for a missile, turn across it and flare sooner, at every level (owner's ask, 2026-12-24)
- [x] Hard bots break as soon as a missile is near and flare for the lock it has, until it is beaten; Easy and Medium as before (owner's ask, 2026-12-29)
- [x] Hard bots from the bot campaign (since 2026-12-31 a generation for each jet, Rate 22 and Radius 21), Medium the old Hard, a softer Easy for children (owner's ask, 2026-12-30; [sims/bot-levels.md](sims/bot-levels.md)); not yet flown by him
- [x] Hard bots: the rate jet beat the radius jet 86 to 14 with the same bot in both, mostly in the head-on gun pass; with generation 19 it wins 56% of 1v1s and 46% of 2v2s
- [x] Hard bots' 1v1s were short missile duels; with the lock tone rule and generation 20 none ends before the first pass and more kills come from behind than from ahead
- [x] Hard bots: the rate jet beat the radius jet in 63% of 1v1s; with Rate 21 and Radius 21 it wins 49%
- [ ] Hard bots' 1v1s are long (median about 5 minutes after the first pass), and the radius jet no longer gets its quick kill in the first turn
- [x] Hard attackers bomb the base again: it goes down in 12% of 2v2 rounds and 35% of 4v4 rounds (Rate 22 and Radius 21)
- [ ] 2v2: Hard's rate pair wins about 85 to 90% against its radius pair since the stronger flares (goal 50%); the jets are to even it out, not the bots (owner, 2026-12-31)
- [ ] A lone Hard attacker hardly ever destroys the base (0 of 60 1v1 rounds; it wins 7%, with Rate 21 and Radius 21)
- [x] Every enemy within 2 NM is known, all round, unless the ground is in the way (owner's ask, 2026-12-30)
- [x] A slow bot keeps a shot that is nearly on instead of levelling off, with height to spare (owner's ask, 2026-12-30)
- [x] Flares fade with the missile's distance, and a held burst keeps growing instead of stopping at the 4th pair (owner's ask, 2026-12-29)
- [x] Flares do nothing from 1.5 NM (owner's ask, 2026-12-29)
- [x] Locks from as far as the jet's own radar sees, 8.1 NM instead of 5.4 (owner's ask, 2026-12-29)
- [x] A turn beats a missile by the g it needs: small corrections nearly free, only your own turn counts, a late hard break worth the most (owner's ask, 2026-12-29)
- [x] Staggered missiles are hard to beat: a burst of its own for each, flares that work by how hard you pull, and a build-up that ends when you let go (owner's ask, 2026-12-30); play-test it
- [x] Lock builds faster the closer you are (owner's ask, 2026-12-30); play-test it
- [x] Missiles need the lock tone to fire, which ends the point-blank head-on shot on the growl (owner's pick, 2026-12-31); play-test it
- [x] Long shots only growl: full lock inside 3 NM, less than the tone from 4 NM (owner's ask, 2026-12-30); play-test it
- [ ] A cue on the HUD that a locked target is beyond the missile's reach: only bots know it today (`Aircraft.LockInRange`)
- [x] Heavier jets, and a smaller wing for the rate jet (owner's ask, 2026-12-28); not flown by a person yet
- [x] The radius jet's wing 5% smaller (owner's ask, 2026-12-29); in 0.8.0
- [x] The radius jet's wing 10% smaller, tried and put back to 5% (owner's ask, 2026-12-29)
- [x] One normal turn in place of the soft and the full one, a share of each jet's critical angle on F1 (owner's ask, 2026-12-30)
- [x] Settle that share for each jet by flying it: 75% and 57% stay (owner, 2026-12-30)
- [ ] Rebalance the jets with that pull
- [x] A player's normal pull finds the best held turn at any height and speed; the limiter off spends speed (owner, 2026-12-31): he flew it, "should go on main"
- [x] Best is each jet's own: the radius jet's normal pull holds its tightest circle, the rate jet's its fastest turn (owner, 2027-01-01)
- [x] Both jets a step closer to the real F-16 and F/A-18: heavier, and the rate jet at 9.5 g (owner, 2027-01-01); flown as a trial, play-test it with the new pull and flares
- [x] The radius jet 12% heavier, at the real Hornet's thrust to weight without the burner, and thrust set by thrust to weight in both jets (owner, 2027-01-01); flown as a trial
- [x] Half the flares beat almost any missile, and about 24 in a hard, well timed pull (owner's ask, 2026-12-31); play-test it
- [x] A full pull caught at Best Rate or Best Radius, the throttle run for you, Override past them, the same in every jet (owner, 2027-01-01); "build it, merge it"; play-test it
- [ ] Teach the bots the gates (`BOT_GATES=1`), once training is back on
- [x] A calm nose at low speed, for gun kills up close (owner's ask, 2026-12-30); he flew it: "feels good"
- [x] Gun damage by distance: 10 hits kill at 500 ft, 25 at 2,000 ft, none beyond (owner's ask, 2026-12-30)
- [x] The gentle auto aim: the gun locks on from close behind and bends its rounds up to 1.5° (owner's pick, 2026-12-30); not yet flown by him
- [x] One gun: a round does the same damage at any distance, and the cone it leaves in does the rest; the auto aim draws the cone in (owner's ask, 2026-12-30); not yet flown by him
- [x] 25 gun hits to kill again, with an auto aim that locks on twice as fast into a tighter cone (owner's pick, 2026-12-30); not yet flown by him
- [ ] A tight gun beam, and only the middle of a jet counts until the auto aim is half locked (owner's ask, 2027-01-02); on trial, not yet flown by him
- [x] Missiles seen on the wings, and a launch with a drop, a flash and a burst of smoke (owner's ask, 2026-12-30); not yet flown by him
- [x] A new main menu (owner's ask, 2026-12-31): Local | Host | Join over the modes, the same left side on all three, one FLY button under the EM diagram; Settings, Quit and Debrief last match on the Esc menu
- [x] Simple graphics for PCs without a graphics card (owner's ask, 2027-01-02): one choice in Settings, OpenGL instead of Vulkan; still to try on a real old PC
- [ ] Rebalance the jets on Hard bots: the rate jet wins 43% of 1v1s and 45% of 2v2s since the new missile rules (2026-12-24); 58% of 1v1s and 80% of two-circle ones with gun damage by distance (2026-12-30)
- [ ] Mountains favour the rate jet: 64% of mixed 1v1 bot matches, 53% before them
- [ ] Maps of different sizes, terrain masking
- [ ] Stealth and AWACS, if the strategy wants them
- [ ] Matchmaking, ranking, cosmetic progression
