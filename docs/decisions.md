# Decisions

Design and workflow calls, newest last, with the reason. A later entry that replaces one marks it superseded.

## 2026-12-05: The arcade mode is retired for good

**Decision (owner).** The arcade prototype (three jets, the Missile > Boost > Turn triangle, the countermeasure turn rule, shot quality, the jet picker) is gone permanently. There is one game, on the flight sim. Unity is also gone; the game is Godot 4.7 .NET.

**Why.** The flight-sim design is the game; keeping two rule sets split the work. Whether a triangle like the arcade one emerges from the physics is measured on the roadmap ("jets and balance"), not built in as a rule.

## 2026-12-05: Agentic workflow adopted

**Decision (owner).** Agents do about 95% of the work with humans out of the loop. Direction comes from [GOALS.md](../GOALS.md) and issues; agents interpret the commander's intent, make design calls themselves, record them here, and never stop for implementation input.

- Workflow rules come from the `agent-workflow` plugin (Spenda4life/claude-workflow), enabled in `.claude/settings.json`.
- Gate: the worker opens a PR labelled `review-ready`; a reviewer agent on a different model re-runs the checks (build, SimTests, `tools/check-sim-purity.sh`) on a fresh checkout and merges or labels `changes-requested`.
- Gameplay and feel changes merge on passing checks and are labelled `needs-playtest`; play-testing never blocks a merge.
- No GitHub Actions.

**Why.** The owner's time goes to direction and play-testing, not code review. A second model re-running checks on a clean checkout catches what a single agent misses, without CI.

## 2026-12-05: Warnings as errors, starting with the projects a cloud session can build

**Decision (agent, issue #11).** `tools/BalanceHarness` and `tools/SoundLab` set `TreatWarningsAsErrors`. Between them they compile all of `sim/` and `game/Audio/`, so a new warning in the engine-free code fails a build any session can run. `AllTheCircles.csproj` and `tools/SimTests` get the same switch once someone builds them and sees 0 warnings.

**Why.** Both had 0 warnings when measured, so the switch costs nothing today. The game and SimTests restore packages from nuget.org (`Godot.NET.Sdk`, NUnit), which the cloud session that made this change could not reach; turning errors on there without seeing the warning count could break the owner's editor build.

**Alternatives.** A `Directory.Build.props` covering every project: rejected for now because it would switch the unmeasured projects on too.

## 2026-12-06: Warnings as errors in every project

**Decision (agent, issue #11).** Completes the 2026-12-05 entry above. `AllTheCircles.csproj` and `tools/SimTests` now set `TreatWarningsAsErrors` too, so all five projects (game, SimTests, BalanceHarness, NetTest, SoundLab) fail on a new warning. No warning is suppressed.

**Why.** With nuget.org reachable, both built with 0 warnings (the game in Debug, ExportDebug and ExportRelease, including Godot's source generators), so the switch costs nothing and stops warnings creeping back. A probe file with an unused variable failed both builds with CS0168 as an error.

**Alternatives.** One `Directory.Build.props` for all projects: still not taken; the per-project property is explicit and each csproj already carries it, so there is nothing to share yet.

## 2026-12-06: Terrain safety owns the g limit near the ground

**Decision (agent, issue #12).** `Autopilot.ApplySafety` now takes the pilot's g cap by reference and raises it to the airframe's limit when the ground is close, and adds a pull-out check for dives (`Autopilot.PulloutMargin`): the height lost rolling upright and pulling out at 80% of the g the present speed allows, over the highest ground under that arc. Below 350 m of margin the bot pulls for a climb at full g. The harness counts fuelled and empty-tank crashes apart.

**Why.** The one fuelled crash in the 2026-12-05 run came out of an extension in a 60° dive at 200 m/s. The 9 s look-ahead saw the ground and pointed the nose up, but the cruise branch had capped the pull at 4 g, so the jet flew a 1.5 km radius into the ground. The caps exist to save energy in a fight or to fly gently on the map; none of them is worth a jet. The pull-out check makes the trigger depend on speed and dive angle rather than a fixed 9 s window.

**Alternatives.** Lift the 4 g cruise cap: rejected, it keeps map flying gentle and fuel-cheap. Lengthen the look-ahead window: rejected, it would pull up too early in slow, shallow flight and still not know about the g limit. 80% of available g leaves room for the roll and the flight computer's lag; the harness and the dive tests passed with it, so it was not tuned further.

## 2026-12-06: Cloud sessions without nuget.org verify through a shim

**Decision (agent, issue #12).** When `api.nuget.org` is blocked, a worker builds `tools/BalanceHarness` (no packages) offline with an empty package source and runs the SimTests through a small NUnit stand-in outside the repo, and says so in the PR. The game build and the real `dotnet test` are left to the reviewer.

**Why.** The repo's rule is to say so rather than skip checks silently; running the same test code through a stand-in still catches regressions in `sim/`. The stand-in is not committed: it would be a second test framework to maintain.

## 2026-12-06: Network test, step 1: snapshots, inputs and a simulated link

**Decision (agent, issue #18).** The network layer lives in `sim/net` (System.* only) and runs in one process for now:

- **Server-authoritative snapshots.** The server's `World` is the only one stepped. Every 3 ticks (20 Hz, `SimConfig.SnapshotInterval`) it sends the full state of every jet (position, velocity, attitude, body rates, engine, fuel, health, stores, seeker lock), every live missile and the ground-radar blips. A client `World` from the same `CreateMatch` seed has the same ids, so a snapshot overwrites it in place and `Sensors.Update` rebuilds contacts and threats. Flares, bullets and events are not sent yet: no client reading needs them over the network in this test.
- **Inputs every tick, newest wins.** The client sends its `ControlInput` each tick; the server's `RemotePilot` flies the newest one, holds it while nothing arrives and drops anything older than one it used. The one-shot missile button is a running shot count instead of a flag, so 2% loss never eats a shot.
- **`SimulatedLink`**: one-way delay, uniform jitter (which can reorder, like UDP) and loss, seeded. Messages cross it as bytes (`BinaryWriter`), so the serialisation is exercised on every message.
- **Clock.** The network side counts ticks rather than reading `World.Time`, whose float sum drifts by tenths of a second over a match.
- **Bots as the remote pilots.** Each client runs a `BotBrain` on its own delayed world, so the test shows what latency does to a pilot, not only to the picture.

**Why.** Full snapshots are the simplest thing that is correct; at about 6 KB/s per client in 1v1 there is no bandwidth reason for deltas yet. Running bots through the clients turned up the real finding: at 250 ms one way a pilot flying its own jet from stale state cannot hold it, so step 2 (client-side prediction) is required, not a polish item.

**Alternatives.** Lockstep with input exchange: rejected, it needs bit-exact determinism (issue #17) and makes every player wait for the slowest. Delta-compressed snapshots: later, when the bandwidth matters. Real sockets now: the issue asks for a simulated link first, and the message types will carry over.


## 2026-12-06: Turning-fight tactics: don't run in front of a nose, lag a turning target, hold the best turn speed

**Decision (agent, issue #14).** `BotStyle.Tactics` (on for every style but `Classic`, the old bot kept as the harness yardstick) adds:

- **Extension discipline.** A bot leaves a stalemate only when the enemy's nose is at least 150° off it (`SimConfig.BotExtendAngle`), or once the stalemate has lasted 1.5 times its patience (`BotExtendWait`). A bot with only its gun (no missiles, or none left) now extends too; it comes back to a fresh gun pass.
- **Lag pursuit.** Behind a target pulling 3 g or more, closing faster than 40 m/s inside 1,500 m with the lead more than 15° off: aim at where the target was 0.8 s ago, dry power.
- **Best-turn speed.** With no gun shot near, the pull eases from the airframe's limit at the best turn speed to 5 g at 85% of it; below that the nose goes a little low (with 1,500 m of ground under the jet) to get the speed back.

**Why.** Measured in 1v1 fights started just past a neutral merge (now a harness section), 400 matches a variant against the classic bot. Lag pursuit and the speed hold alone: 44 to 47%. The deciding moment was the extension: a bot that runs while the enemy's nose is on it takes a missile or a gun burst up the tailpipe (without the rule the tactics bot died 36 of 209 times while running; with it, almost never). With the nose rule the tactics bot won 56% at 60°, 59% at 90°, 65% at 120°, 68% at 150°; and with the rule in place lag pursuit was worth about 8 points (58% → 66%) and the speed hold about 3. Never extending at all wins 99% against the classic bot but two tactics bots then circle at the terrain floor until the tanks run dry (414 s), so the 1.5× patience fallback keeps mirror fights at 73 s. Guns-only bots that stay circle the same way (433 s, 2 kills in 200 matches); extending, they finish in 74 s with 200 gun kills. In team fights flameouts went from hundreds to none and timeouts more than halved ([strategy.md](strategy.md) round 7).

**Not reached.** The issue asks for a tactics bot to beat the old one in over 60% of the harness's 1v1 style-matrix matches: it is 46 to 50%, because about 84% of those matches are decided within 8 s of the jets first closing inside 1.5 km, by a head-on gun pass that is a coin toss (#33). It also asks for fewer fights ending through an extension: nearly every turning fight still has one (#34).

**Tried and dropped.** A high yo-yo (climb when fast in lag) never triggered in the harness; an oblique loop (pull up when above the best turn speed) and a low yo-yo cost 3 to 15 points; passing a head-on enemy 300 to 1,500 m to one side and lead-turning in lost 21 to 42% or ran matches into the time limit, because the classic bot still tracks and shoots. Nose-low turns and a g governor tuned for the mirror only changed who ran out of fuel first.

**Alternatives.** Making the old bot's extension smarter for everyone: that is what this does, behind the style flag, so the harness can still measure the difference.

## 2026-12-06: Sim tests pin the numbers design.md states

**Decision (agent, issue #13).** The weapon and flight rules in [design.md](design.md) each have a behaviour test (`tools/SimTests/WeaponTests.cs`, `tools/SimTests/EngineAndLimitTests.cs`) that reads its threshold from the definitions (`WeaponDefs`, `Airframe`, `FlyByWire`), so it keeps testing the rule if the number is retuned. Separately, one test per file asserts the numbers themselves (160 m/s, 30 s, 6 and 22 m, 0.4 s, 3 s, the gun's figures, and the fly-by-wire's 9 g and -3 g). Retuning one of those means changing that test and design.md together.

**Why.** The issue asks for a test that fails if a number *or* the behaviour regresses. Behaviour tests alone follow any retune silently, and the design doc would drift; numbers alone don't prove the sim uses them.

**Alternatives.** Hard-coding the numbers in every behaviour test: rejected, a deliberate retune would break many tests instead of one. Dev-menu changes are unaffected: they change values at runtime, the tests run on the defaults.

## 2026-12-06: Turning fights are won by aiming ahead of the lead, not by extending

**Decision (agent, issue #34).** Three changes to tactics bots (`BotStyle.Tactics`; the `Classic` yardstick is untouched), and one to the terrain safety every bot and the map orders use:

- **Aim ahead.** The nose goes where the fight's aim point (the gun's lead, or the lag point) is moving to 0.9 s from now (`SimConfig.BotAimAhead`), measured from how fast it moved over the last tick. A jump (a change of aim mode) is not motion.
- **Pull the full g.** `BotSustainG` goes from 5 g to 9 g: the pull no longer eases below the best turn speed. The nose-low rule for a slow jet stays.
- **A near shot is not a stalemate.** Either jet's lead within 10° of its nose inside 1,100 m (`BotNearShot`) resets the stalemate clock, as a shot does.
- **Pull out through the canopy.** The steeper the dive, the more the terrain safety pulls out in the plane the jet already lifts in rather than toward the nose's or the wanted heading (past 30° nose down, also for the look-ahead pull-up).

**Why.** Traces of the stuck circle (#34) showed the nose never on the lead: in the first 25 s of a turning fight, inside gun range, the lead was within 2° of the nose for no measurable time and within 5° for 0.2 s per jet. `Autopilot.Steer` pulls in proportion to the nose's error, so a nose chasing a lead that sweeps round with a turning target settles about its turn rate divided by the steering gain behind it (0.4 rad/s over 2.2/s is about 10°), whatever the geometry. Pointing ahead by the steering's lag fixes that without any bot-only physics: the stick and fly-by-wire are the same, only where the bot points changes. 0.45 s (one over the gain) alone took the mirror from 100% to 85% extended; with the full pull, 0.9 s did best (the roll and the g onset add lag), 1.2 s and more cost win rate against the classic bot. With the nose on the lead the eased pull was now the thing holding it back, and the near-shot rule stopped bots running in front of a gun that was about to come on. Measured with the harness's turning fights (200 each, extended share of fights): tactics v classic 99% → 63% (wins 63% → 78%), guns-only v classic 99% → 58% (49% → 61%), the tactics mirror 100% → 0% (73 s with 2 timeouts → 41 s, none), the guns-only mirror 100% → 2% (200 of 200 still gun kills, 74 s → 73 s). Ablations: without aiming ahead the other two left the mirror at 98% extended and 140 s with timeouts; without the full pull 87% and 19%; without the near-shot rule the win rate against the classic bot fell to 66%.

The pull-out change came from the team-size runs: with bots now chasing harder, two fuelled 4v4 jets in 100 matches corkscrewed into the ground from a vertical dive. Pointed nearly straight down, both the nose's heading and the target's swing about with every roll, and the safety's pull-up steered after them, so the jet rolled from stop to stop at 9 g without bringing the nose up. Pulling through the canopy needs no roll. 0 fuelled crashes in 300 matches at each size since.

**Tried and dropped.** Holding the fight off the floor (no nose below level, or below -6°, under 2,500 m), and a yo-yo for an attacker with the lead out of reach (pull up out of plane to 400 or 800 m above the target, then come down on it): neither moved the extended share, because the first extension comes about 25 s in, before the fight reaches the floor; the strong yo-yo did end floor circles with extensions off but cost 12 points against the classic bot. A near-shot rule alone, without aiming ahead, kept bots in fights they could not finish (2 timeouts and 7 empty-tank crashes in 200 mirror fights).

**Not reached.** Against the classic bot 63% of fights still see an extension: almost all of them are the classic bot running on its own clock (17 to 33 s without a shot), which only a kill inside that time prevents, and the tactics bot kills it in the first 30 s in about a fifth of fights.

**Alternatives.** A feed-forward turn rate inside `Autopilot.Steer` would serve the map orders and the player's follow mode too, but changes how every order flies; the aim point is the bot's business. A longer patience would hide the stalemate rather than end it.

## 2026-12-06: The sim is deterministic on one machine; what that does and does not cover

**Decision (agent, issue #17).** `tools/SimTests/DeterminismTests.cs` runs seeded 2v2s (teams 8 km apart over the real ground, so missiles, flares and guns all come into it) back to back until 60 s of ticks have been hashed, and folds every tick's state into a 64-bit FNV-1a hash: each jet's body (position, velocity, attitude, rates, surfaces, engine, fuel, alpha, beta, g), health, stores, gun heat and cooldowns, seeker lock, stick and buttons, contact sets in iteration order, every missile, flare and round, the radar blips and the tick's events. It then runs a different 1v1, and reruns the chain ticked in lockstep with a third (3v3) world, and requires the hashes to match on all 3,600 ticks. Chaining (issue #34, 2026-12-07): once the bots turned-fought at the floor they decided the seeded 2v2 in about 34 s (other seeds 19 to 45 s), so one match no longer filled the minute. Match k of the chain uses seed + 100 k; the test still hashes a full minute of live combat and requires missiles, flares and gun rounds, and at most six matches (10 s each on average) so the chain cannot be a string of instant endings. Rejected: a lower minimum length (the done criterion says 60 s), spawning further apart (it would hash a minute of mostly cruising and break again as bots change), and ticking past the end (a decided match stops stepping). The interleaving and the match in between catch static state shared between `World` instances or left behind by an earlier match, so a pass cannot come from a warm-up. `TerrainTests.SameSeedSameGround` now compares every height of two builds bit for bit.

Nothing needed changing. The audit of `sim/`: every random draw goes through a seeded `SimRandom` (the world's, or each bot's, seeded from the world's); no wall clock, `System.Random`, `System.HashCode` or string-keyed collections; the only `HashSet`/`Dictionary` are int-keyed (contacts, radar blips), whose iteration order depends only on the sequence of adds and removes, which the sim repeats; the only parallelism is the terrain build's `Parallel.For`, where each row writes only its own cells; static fields are configuration (`SimConfig`, the defs, `Tuning`), read but never written by a match. The hash uses FNV-1a rather than `System.HashCode`, which is seeded per process.

**Limits (not covered).**
- **Same machine and runtime only.** Floats are IEEE single precision, but `MathF.Sin/Cos/Pow/Sqrt` and friends call the platform's maths library and may differ in the last bit between OSes, CPUs (x64 vs Arm) and .NET versions; the JIT may also use FMA or vector instructions differently. Server authority does not need more: the server's `World` is the only one stepped. Lockstep or replay-by-inputs across machines would need fixed-point or a software maths library, and was rejected for networking (see the 2026-12-06 network entry).
- **Tuning is global.** Changing a `SimConfig` or `Tuning` value mid-run changes every world in the process; matches are deterministic only for the same tuning.
- **Pilots.** Bots are deterministic; a human or network pilot is deterministic only given the same input per tick, so a replay must record inputs per tick (and missile shots as counts, as the net layer already does).
- **`World.Time`** is a summed float (#27): repeatable, but not exact.

**Alternatives.** Hashing by reflection over every field: slower and it would pick up derived properties; the hand-written list names what the game shows and the bots read. Checking a fixed hash value baked into the test: rejected, it would break on every sim change and on any machine whose maths library rounds differently.

## 2026-12-06: The terrain build-time test measures CPU time, not wall time

**Decision (agent, issue #31).** `TerrainTests.BuildsQuickly` times `new Terrain(3)` by the process's CPU time (`Process.TotalProcessorTime` before and after, so the `Parallel.For` worker threads count) and fails above 8 s of CPU. It still reports the wall time beside it.

**Why.** On the 2-core cloud box the build takes about 2.6 s wall when idle but 4.3 to 10 s when other builds run, so the old 4 s wall limit failed on load alone. CPU time barely moves with load: 4.4 to 5.1 s with sibling worker builds running, 4.7 to 5.8 s with three extra busy loops on top (load average 13, wall 10 s). A real doubling of the build's work would pass 8 s.

**Alternatives.** Calling thread CPU time: misses the worker threads. Best of several builds: each build costs seconds and a long load spike still fails every try. A ratio against a reference workload timed in the same run: the reference and the build see different slices of a changing load, so the ratio is noisy too.
