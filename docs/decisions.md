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
- **Inputs every tick, newest wins** (superseded by the 2026-12-07 entry: one input slot per server tick). The client sends its `ControlInput` each tick; the server's `RemotePilot` flies the newest one, holds it while nothing arrives and drops anything older than one it used. The one-shot missile button is a running shot count instead of a flag, so 2% loss never eats a shot.
- **`SimulatedLink`**: one-way delay, uniform jitter (which can reorder, like UDP) and loss, seeded. Messages cross it as bytes (`BinaryWriter`), so the serialisation is exercised on every message.
- **Clock.** The network side counts ticks. (`World.Time` was then a float summed every tick and drifted by tenths of a second over a match; since #27 it is the tick count too.)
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

## 2026-12-07: Network test, step 2: client prediction and interpolation

**Decision (agent, issue #19).**

- **The server flies inputs in slots** (`RemotePilot`): each server tick flies the input made `Delay` ticks earlier, every input exactly once. A lost input's slot flies on the freshest input that has arrived. `Delay` is the longest trip seen lately: it rises at once when an input would miss its slot (one slot is flown twice) and falls a tick after 120 arrivals that all came early (one slot is skipped). This replaces step 1's "newest input wins", whose ack did not line up with server ticks: every lost input then moved the predicted jet a whole tick (3.7 m).
- **Prediction replays from the full flight state.** Snapshots carry the flight computer's memory (`FlightBody.ControlState`: surface positions and filtered requests), so replaying the unacknowledged inputs from a snapshot is exact. `Aircraft.Fly` is the one flight step for the server and the client. The first snapshot after the server has an input syncs the jet; corrections are measured from then on.
- **Interpolation** 100 ms (two snapshots) behind the client's estimate of the server clock, which is the shortest trip lately (falls at once, creeps up 2% a snapshot). Positions on a cubic Hermite through both snapshots' positions and velocities; dead reckoning past the newest snapshot for at most 250 ms.
- **Snapshots carry each jet's pylons** (one byte), applied with `UpdateStores`, so the client's jet has the server's mass, drag and jammer pairs whatever loadout it spawned with; **and gun rounds** (27 bytes each). Missiles and rounds are shown from the newest snapshot, not predicted or interpolated.
- **Thresholds** at 150 ms one way and 2% loss, checked by `NetTests.PredictionAndInterpolationStayCloseToTheServerAt150ms`: corrections under 1 m at the 99th percentile and under 10 m at most; other jets within 0.5 m on average and 2 m at the 95th percentile of where the server had them at the time shown. Measured: 0.1 m at most, and under 0.01 m.

**Why.** Prediction against an authoritative server is the standard answer, and in a single-process test with the same code on both ends it is exact apart from lost inputs and delay steps, so the thresholds have room for real machines. Sending the flight computer's memory (36 bytes a jet) was cheaper than predicting it and keeping a history of it. Two snapshots of interpolation delay survive one lost snapshot at 20 Hz.

**Alternatives.** Smoothing corrections visually: left to the game client (#20), the bots need the true state. Extrapolating the other jets to the present: it would cut the 60 m "behind now", but at the cost of jets that jump when they turn; that trade belongs with lag compensation for hits. Delta-compressed bullets: 7.6 KB/s per client is not yet a reason.

## 2026-12-07: Network test, step 3: lag compensation for gun rounds

**Decision (agent, issue #47).** The server rewinds the other jets for gun rounds; clients keep showing them interpolated in the past, not extrapolated to the present.

- Each input carries its **view lag**: ticks between the input and the render time the client showed the others at. The server's `RemotePilot` adds the input's own delay and sets `Aircraft.ViewDelay`, clamped to `SimConfig.MaxRewind` (0.7 s, enough for 250 ms one way with jitter). A lost input's slot reuses the freshest input's view lag.
- Each round takes its shooter's `ViewDelay` when fired (`Bullet.Rewind`) and keeps it for its whole flight: it is tested against each jet where it was that long before the current tick (`World.History`, an `IPoseHistory`; `sim/net`'s `PoseHistory` keeps 2 s of positions and reads between ticks). The shooter is not rewound: it is predicted, so the server already has it where its pilot saw it. Too old for the history: the round tests against the present.
- A world without a history (every local match, the harness) is unchanged, bit for bit.
- Missiles are not rewound: they fly for seconds and steer themselves, so where the target was when the shot was taken barely matters.

**What it does to the victim.** A jet can be hit up to the shooter's rewind (about 0.4 s at 150 ms one way, at most 0.7 s) after it left the shooter's lead on its own screen: it breaks, sees the tracers pass, and still takes the hit. The air has little cover, so this is mostly felt as hits after a jink; a jet that died in the meantime is never hit (rewound positions are tested only for jets alive now). The cap bounds what a client can claim: a client that lies about its view lag gains at most 0.7 s.

**Why.** The shooter's lead is aimed at what it sees, so testing against that is the only way to make a well-led burst hit at any latency, and it costs nothing locally. Measured (40 matches a link, 1v1): at 150 ms, 7.5 gun hits a match with it, 6.8 without, 7.8 locally; accuracy 26.5, 21.4 and 22.4 hits per 100 rounds.

**Alternatives.** Extrapolating the other jets to the present on the client: a jet pulling 9 g moves tens of metres off a straight line in 0.4 s, so the picture would jump at every snapshot and leads would be aimed at guesses; it would also feed the bots' and missiles' sensors a guessed world. Both together: possible later for drawing (#20 may smooth), but hits stay rewound. Rewinding the whole world state (rotations, other rounds): positions are all the hit test reads.

## 2026-12-07: The fly-by-wire brakes alpha changes by what the elevator can do

**Decision (agent, issue #30).** The pitch loop's alpha term (`PitchSharpness` times the alpha error) is capped by a stopping profile: the alpha rate from which the elevator, braking with `FlyByWire.PitchBrakeShare` (0.5) of its full pitch acceleration at this dynamic pressure, after swinging over for `PitchBrakeShare * SurfaceLimit / SurfaceRate` seconds, stops exactly on the wanted alpha. The tighter of the two wins. It is a dev-menu slider ("Pitch braking share").

**Why.** Traced at 110 m/s and 5,000 m, a full push spun the nose down at 1.2 rad/s; by the time the loop asked it to stop, the elevator needed 0.35 s at its 2.1 rad/s rate limit to swing from full nose-down to the nose-up it needed, so alpha ran 0.07 rad past `MinAlpha` and bounced back. The issue was the actuator and the weak elevator when slow, not the limit itself, so the fix is in the loop's planning, not a stiffer gain. Measured over 80 to 300 m/s and 1,000 to 9,000 m: full push overshoot fell from up to 0.175 rad to at most 0.010, the slow full pull's from up to 0.08 rad to at most 0.007, half-stick pushes stopped wobbling, and from 150 m/s up the response is unchanged (the sharpness term binds there). The limit is reached about 0.1 to 0.3 s later when slow. BalanceHarness (20 a size) moved within its noise, with no fuelled crashes.

**Alternatives.** A lower `PitchSharpness`: slows every pitch change at every speed to fix a slow-speed problem. A faster elevator (`SurfaceRate`): changes the airframe, and the visible surfaces, for a flight-computer problem. Predicting alpha a fixed time ahead (not tried): the time needed depends on dynamic pressure, which the stopping profile already accounts for.

## 2026-12-07: The match clock is the tick count

**Decision (agent, issue #27).** `World` counts ticks (`World.Ticks`) and `World.Time` is derived from it, `Ticks / SimConfig.TickRate`, instead of a float summed with `+= dt` every tick. The sim always ticks at `SimConfig.Dt` (the game's fixed step, the harness, NetTest, the tests), so the count is the clock. Setting `Time` (a network snapshot applying the server's clock) snaps the count to the nearest tick, so `sim/net` needed no change. After 720 s the clock is exact to float precision (`ClockTests`).

**Why.** The float sum was a few tenths of a second off `tick * Dt` after 400 s, and the time limit, sweep period, bot timers and blip ages all read it. Dividing by the integer `TickRate` rather than multiplying by the float `Dt` (1/60 rounded) keeps whole seconds whole: 24,000 ticks is 400 s, not 400.00003 s.

**Side effect.** Every timer now fires on slightly different ticks, so every seeded match replays differently. Harness numbers moved within noise. The 40-match test that tactics beat the classic bot (#14) fell to 21:19 against its 1.2× bar; over 240 matches it was 145:94 before and 137:102 after, both clear, so the test now runs 240.

**Alternatives.** A `double` sum: also within 1 ms, but still a sum, and a tick number is what snapshots and the determinism hash (#40) already think in.

## 2026-12-07: Harness numbers as JSON, diffed as a Markdown table

**Decision (agent, issue #16).** `tools/BalanceHarness` takes `--json out.json` in every mode (standard, `plans`, `loadouts`): one row per table line (section, row, seed range, every metric the tables show, rounded to 3 places), plus the matches per pairing and the changed tunables. `--compare before.json after.json` prints only the metrics that moved, as a Markdown table to paste into a PR, plus rows added or gone and changed settings. `--determinism` runs the chosen mode twice (2 matches a pairing unless given) with the text muted and exits 1 unless the two JSON files are byte-equal. The writer and the diff live in `tools/BalanceHarness/Report.cs`, which needs neither the sim nor Godot, so `tools/SimTests` compiles it and tests it.

**Why.** No wall-clock time in the file, so a byte compare is the determinism check; matches already run in parallel into a per-seed array and are summed in seed order, so threading doesn't change the floats. Markdown because the diff's only reader is a PR. The plan matrix's per-plan "all" row now sums the flipped cells, so its wins are that plan's wins (the text table never printed them).

**Alternatives.** A `Tally` serialiser inside `Program.cs`: rejected, it would put the format in the file other PRs edit most, and SimTests couldn't reach it. Per-metric thresholds to hide noise: not yet; at 20 matches a pairing most metrics move a little on any sim change, and the reader judges.


## 2026-12-07: The purity check guards sim/, game/Audio/ and tools/, and SimTests runs it

**Decision (agent, issue #22).** `tools/check-sim-purity.sh` scans `sim/`, `game/Audio/` (SoundLab compiles it without the engine) and the tool projects under `tools/` (their `bin/`, `obj/` and `out/` skipped) for Godot references. It uses only POSIX character classes in GNU grep, so it runs the same under Git Bash on Windows, and `[[:space:]]` absorbs a CRLF checkout's `\r`. It takes an optional root folder, so `tools/SimTests/PurityCheckTests.cs` runs it against the repository and against temporary fixtures with a planted `using Godot;` in each folder. On Windows the test looks for Git Bash (never WSL's `bash.exe`, which can't read Windows paths) and is ignored, not failed, without it.

**Why.** The check was a step people had to remember; with SimTests calling it, `dotnet test` catches a slip too. The fixtures prove the script still fails, so a broken pattern can't pass silently.

**Alternatives.** Re-implementing the scan in C# inside SimTests: rejected, two copies of the pattern would drift. Scanning the whole of `game/`: no, the rest of it is the Godot layer.

## 2026-12-07: Tactics bots point at a re-merge and keep their pull when slow

**Decision (agent, issue #54).** In a fight, when the other jet's nose is within 90° of a tactics bot inside 3 km (`SimConfig.BotRemergeAngle`, `BotRemergeRange`, F1 Bots page), the bot points at it (its nose on the lead or the target, as in a shot) instead of dropping the nose for speed: the next pass is a fresh head-on merge. And a tactics bot below 80% of its best turn speed no longer takes the classic bot's 5 g cap while it has 1,500 m of ground under it (`BotVerticalFloor`, the height it wants before dropping the nose for speed); its pull eases only by `BotSustainG` (9 g by default: not at all), which is what #34 measured and design.md already said. Lower down it keeps the cap: with no height to dive for speed, a full pull at the stall sank jets into the ground (`plans 50` at 4v4: four fuelled crashes without the floor, two with it, none on main; see Measured). The classic bot is unchanged. The harness gains `duel` mode (`tools/BalanceHarness/Duel.cs`): one 1v1 pairing from the normal start and from a neutral pass, each kill sorted by the phase it came in (before the merge, the first pass, the first turning fight, while one jet runs, the re-entry after a run, later), with the victim's aspect, how the jets leave the first pass, and `DUELTRACE=seeds` for second-by-second traces.

**Why.** The measurement (harness `duel 400`, Full v Classic) found that the premise of the issue was wrong: the tactics bot did not win the turning fight. Before anyone ran, the classic bot took 56% of the kills from a neutral pass (385 to 304) and 59% in whole matches (102 to 72), and every one of those kills had the victim facing the killer. Traces showed why: after a pass both bots turn into each other, so they meet nose to nose again every half circle, slow (120 to 160 m/s), and each re-merge goes to whoever gets the nose on first. The tactics bot came round second: below 85% of its best turn speed it dropped the nose for speed whenever no shot was near, and below 80% it was held to 5 g like the classic bot. Its 72% from a neutral pass came almost entirely from the classic bot leaving a stalemate in front of its nose: 96% of the kills while one jet ran or just after went its way (781 to 34). From a neutral pass that happens in most fights (the classic bot ran 0.7 times a fight); in whole matches, where the fights that get past the first pass are mostly settled by a re-merge first, it ran 0.3 times a match. Not the jink (with it switched off the style result was the same, 57%), the health or energy each jet carries out of the pass (even ones went 48%), nor missiles spent before the merge.

**Measured** (harness `-- 100`, before → after; [design.md](design.md#measured-bot-vs-bot)). Full v Classic in the style matrix, both sides: 54% → 66% (50% → 67% as the row, 58% → 65% as the column); in `duel` 53% → 65% (400 matches) and 67% (800). The first turning fight now goes the tactics bot's way: 58% of the kills before anyone runs in whole matches, 77% from a neutral pass. First kill at the first merge: 19% → 19% (style matrix 18.8% → 19.1%). No fuelled crashes in the team sizes, style matrix or turning fights. Turning fights from a neutral pass: tactics v classic 72% → 88%, guns-only v classic 60% → 74%, the tactics mirror 51 s → 49 s. Style matrix timeouts 31 → 30 of 2,000 (Missiles-only v Classic 9 → 15, both sides; elsewhere fewer), flameouts 66 → 50. Plans (measured then; [strategy.md](strategy.md) round 11 has the rerun with the gun's shape): every plan within 5 points; fuelled crashes 1 → 0 matches at 2v2 and 0 → 2 at 4v4, both low-fuel jets mushing into the ground in a stall pull-up, the failure round 9 also showed (2 at 2v2) and the slow-cap floor did not remove; filed as #60.

**Ablations** (`duel 800`, whole matches, before the floor on the slow cap, which leaves it at 67%): with neither, 53%; without the slow cap only, 60%; both, 67%. The re-merge angle from 60° to 120° gives 67 to 70%, and its range from 2 to 4 km makes no difference (a nose within 90° farther out isn't yet a pass). Pulling the airframe's full 9 g at a re-merge whatever the pilot's skill (rather than 7.5 to 9 g by skill) gave 69%, within noise, and was left out so skill still shows.

**Tried and dropped.** Staying off the burner when the other jet's nose is on us inside 4 km, to stay cold to its seeker: 50% (the speed mattered more). Separating more, with the tactics bot's patience cut to 30% or 10%, to fight where it was winning (the re-entry): 50% and 46%; it then runs too, and the re-merges are still lost. Jinking at a head-on pass only when the other jet's gun is closer to its lead than ours: 54%.

**With the gun's shape (#55), merged while this was in review.** Everything above was measured with the 6 m sphere and 12 damage a round. Rerun on the two together at the merge (`-- 100`, `duel 800`, `plans 50`): Full v Classic in the style matrix, both sides, 50% → 58% (61% as the row, 56% as the column), 63% of 800 whole matches in `duel`; the first turning fight 59% of the kills in whole matches (175 to 121), 73% from a neutral pass; turning fights from a neutral pass 72% → 86% and 63% → 71%; first kill at the first merge 24% → 24%; no fuelled crashes in the team sizes, style matrix or turning fights; plans within 5 points, fuelled crashes 1 → 0 matches at 2v2 and 0 → 2 at 4v4 (#60). The gain is smaller than with the sphere (12 points then, 8 now): with four hits to kill, a head-on re-merge more often ends in a kill for either jet. The before-side `duel` phases and the ablations were not rerun with the shape (#62).

## 2026-12-07: Gun rounds hit the jet's shape; four hits kill

**Decision (agent, issue #55).** A gun round hits when its path over the tick goes through an ellipsoid of the airframe's span, height and length (11.5 × 3 × 15 m: new `Airframe.Length` and `Airframe.Height`, the existing `Span`), turned as the jet was halfway through the tick (`World.RoundHits`, `SimMath.PassesThroughEllipsoid`: the relative path is taken into the body frame and squashed to a unit sphere, so the test is exact for straight relative motion). `GunDef.HitRadius` is gone; a sphere round the largest half-axis is checked first as a cheap broad phase. `GunDef.HitScale` (F1 Gun page) scales the shape; the jet page sets length and height. With lag compensation the shape is rewound too: `PoseHistory` keeps each jet's attitude beside its position (`IPoseHistory.PoseAt`), and the round is tested against the jet as it was turned at the moment its shooter saw it. Gun damage rises from 12 to 25 a round.

**Why.** "A gun that needs lead" (GOALS.md): the 6 m sphere made every aspect the same 113 m² target, so a nose-on or dead-astern shot was as easy as a full deflection shot across the top of a turning jet. The ellipsoid shows about 135 m² from above, 35 m² from the side and 27 m² nose-on or from astern: where you shoot from now matters, and it comes out of the jet's size rather than a rule. Alone (12 damage) it cut gun kills by about a quarter and lengthened fights (harness `-- 20`: guns-only mirror turning fights 72 s → 103 s, 2v2 82 s → 91 s, three more empty-tank crashes in the turning fights), as the #33 trial found. Damage was retuned by hits to kill, since only that matters against 100 hull, before the jink (#33) was merged (harness `-- 50` and `-- 20`): 16 (seven hits) still left fights long; 20 and 22 (five hits) restored the turning fights but left 2v2 at 93 s with 2 flameouts; 25 and 30 (four hits) gave identical results, and 25 was kept. Measured again with the jink in (harness `-- 100`, sphere → shape): team sizes 106/104/129 s → 99/97/113 s, no timeouts, fuelled crashes or flameouts either way; first kill at the first merge 19/36/55% → 24/45/68% (style matrix 19% → 24%): a nose-on jet is a smaller target, but a pass that connects now kills; style-matrix timeouts 31 → 18 and flameouts 66 → 38 of 2,000; turning fights Tactics v Classic 72% → 72%, Guns-only v Classic 60% → 63%, guns-only mirror 90 s → 65 s with 3 extended fights (was 8); plan matrix timeouts 323 → 312 (2v2) and 186 → 173 (4v4), no plan moved more than 4 points ([strategy.md](strategy.md), round 10). Bots hit about half as often against the shape (NetTest, local: 49 → 26 hits per 100 rounds), and gun kills rose (1v1 40 → 47, 4v4 239 → 293) as missile kills fell.

**Not reached.** The first merge decides more matches again (1v1 24%, 4v4 68%), most in team fights, where a jink dodges one enemy's gun; it stays far below the 85 to 99% before the jink. The classic mirror in the turning fights (the yardstick bot, which circles until the clock) went from 4 to 10 flameouts and 2 to 5 empty-tank crashes of 400. Both are measured, not fixed.

**Alternatives.** Two ellipsoids, fuselage and wing (nose-on about 9 m², a third of the single ellipsoid): truer still, but the jet has no fuselage or fin dimensions yet, and with the bots' 0.003 rad spread it would make head-on and tail shots rare enough to need the gun's spread or rate retuned as well; worth trying if play-testing finds the gun too easy head-on. A per-aspect radius (a sphere that shrinks nose-on): not a shape, and no cheaper. Raising the rate of fire instead of damage: more rounds in the air for the snapshot and no different in hits to kill. Interpolating the attitude over the tick instead of taking its midpoint: a jet rolls at most about 5° a tick, so the midpoint is off by at most about 20 cm at the wingtip.

## 2026-12-07: Tactics bots jink out of a head-on gun pass

**Decision (agent, issue #33).** Nose to nose inside 1,200 m (`SimConfig.BotJinkRange`; both noses within about 25° of the line between them), with the other jet's gun lead within 2° of its nose (`BotJinkCone`), a tactics bot pulls the full g across the line of sight, toward the side the other jet will pass on and a little up, until half a second after that gun is off it. Its gun still fires if the nose crosses the other jet. The `Classic` yardstick holds its nose as before. The gun, the missile and the approach are unchanged. The harness gains an "at merge" column: the share of matches whose first kill came within 8 s of two enemies first closing inside 1.5 km.

**Why.** Traces of the first pass (1v1, 50 matches a pairing) showed what decides it: both jets nose to nose at 300 to 400 m/s closure, both holding the gun's lead, and the kill 2 to 4 s after closing inside 1.5 km, at 200 to 600 m with the jets 170° to 180° apart. Two thirds of those kills were the gun, a third front-aspect missiles fired from 500 to 1,400 m that burst 8 to 14 m from the jet (the proximity fuse's outer ring, 65 damage and up). Whoever held still on the lead first won: a coin toss between equal bots, and in reality the reason pilots don't joust. A nose-on jet gives the shooter no deflection to solve, so the only defence is not being where the lead says: a jink. It is a choice the bot makes with the player's stick, and a player can make the same one. Measured (harness `-- 100`, before → after): first kill at the first merge 85% → 19% of 1v1 matches (style matrix 81% → 19%; 2v2 97% → 36%, 4v4 99% → 55%); 1v1 matches 74 s → 106 s; no fuelled crashes in any table, and no timeouts or flameouts in the team sizes or the turning fights. The style matrix's timeouts rose from 2 to 31 of 2,000 matches (flameouts 4 → 66): 26 of them have the missiles-only bot, which once out of missiles has nothing to kill with and is no longer killed head-on either; the other 5 are Full, Guns-only, No-defence and Classic pairings, which had none. Full v Classic in the style matrix 55% → 54%; in the turning fights from a neutral pass 73% → 72%, and guns-only v Classic 63% → 60%: a classic bot returning from an extension meets the tactics bot head-on, and the tactics bot no longer trades shots with it.

**Tuning** (50 matches a pairing, so read turning fights to ±5 points). With a 4° cone and the head-on test at 60° either side, bots also jinked in turning-fight reversals and guns-only v Classic fell to 53%; the head-on test at about 25° gave 57%, and the 2° cone (bots fire inside 0.9 to 1.6°) 65%. Jinking only inside 800 or 600 m left the first-merge share at 32% and 50%. A world-fixed random direction re-chosen every 0.4 to 0.8 s did about as well as the fixed pull (6% against 12% at the merge, 54% against 53% guns-only v Classic, both at 4°); the fixed pull toward the side the other jet passes on was kept because it doubles as the lead turn.

**Tried and dropped.** The **gun model**: the 6 m hit sphere makes a nose-on jet a much larger target than it is, so the gun was tried as an ellipsoid of the jet's length, span and height (15 × 11.5 × 3 m: a fifth of the area nose-on that it shows from above). Alone it moved the first-merge share in the style matrix only 78% → 69% (missile kills at the merge rose as the jets survived the gun) and slowed every fight. With the jink as well it added timeouts and flameouts and cut guns-only v Classic to 41%. Worth doing for its own sake later, with the gun's damage retuned (#55). The **missile's fringe bursts**: damage falling with the square of the miss distance (fragments spread over a sphere) instead of linearly took the share to 60% with the ellipsoid (55% and 50% with the ellipsoid 2 m and 1.5 m tall), but changes every missile number for a merge-only problem. The **approach** (passing 300 to 1,500 m to one side) was tried in #14 and lost to a bot that still points and shoots.

**Not reached.** The tactics bot wins 72% of turning fights from a neutral pass against the classic bot but only 54% of whole 1v1 matches, though three quarters of those matches now get past the first merge (#54; addressed by the re-merge entry above).

**Alternatives.** Not firing head-on (a firing rule): a bot that holds fire loses to one that doesn't, and the merge stays a coin toss between two that do. Bigger merge offsets from the map (team plans already offset, Bracket and Flank): the freelance 1v1 still meets nose to nose.

## 2026-12-06: Speed brake removed

*Superseded for the player by 2026-12-22, "A slow-down button".*

**Decision (agent, PR #23).** The jet has no speed brake. Releasing the throttle gives cruise power; the pilot slows down by pulling g. The map's autopilot and bots can wind the engine back to idle (details in [design.md](design.md)).

**Why.** One control fewer, following the vision's rule that fewer buttons is better when the game plays the same ([vision.md](vision.md), principle 1). PR #23 gives no other reason.

**Measured.** The plan matrix moved a little: at 2v2 every plan sits between 36% (Rush) and 58% (Flank), with seven cycles (eight before); at 4v4 Cap still leads (66%), Low trails (35%), no cycles ([strategy.md](strategy.md#round-5-pylons-2026-12-05), end of round 5). How it feels to a player is not known yet: it waits on play-testing.

## 2026-12-06: Automatic flares

**Decision (agent, PR #23).** The flare button is gone. The missile warning sensor drops a pair every 0.5 s while a missile it has seen is 2.5 to 0.3 s from impact, until the 24 flares run out. The pilot's part is to throttle back and put the missile on the beam so the flares work. Dev mode can turn the button back on (F1, Flares page).

**Why.** "If the game plays the same with an input automated (like flares), automate it" ([vision.md](vision.md), principle 1), and the measurement showed it does.

**Measured.** Bots pressing the button with reaction time against the automatic dispenser, same bots and plans: missile hit rate 15% / 17% (2v2 / 4v4) against 16% / 16%, plan results within noise. The dispenser spends flares on every missile it sees, so a jet runs out 20 to 50% sooner (14 / 42 flares a match against 21 / 50), which is the intended "eventually you're toast" pressure ([strategy.md](strategy.md#round-2-automatic-flares-flank-and-pincer-2026-12-04), round 2). Feel waits on play-testing.

## 2026-12-06: Loadouts are pylons in mirrored pairs; fuel is fixed and is the match clock

*Superseded in part by 2026-12-12 below (the jet is the only pre-match choice; #163's measurement): the picker is hidden and no plan role carries pods. The pylons, the six loadouts in `Loadouts.All` and fixed fuel stay.*

**Decision (agent, PR #23).** Every jet carries the gun, 24 flares and 1,500 kg of fuel, plus four pylons filled in mirrored pairs (outer and inner) with missiles, countermeasure pods or jammer pods: six loadouts, picked on the menu. Everything carried is real weight and drag. Plan roles carry their own loadout: jets that go in low take Missiles + Jammers, Bait's bait Missiles + Flares, everyone else Missiles x2. Fuel is no longer a loadout choice; the backstop drops from 12 to 8 minutes. This replaces the round 4 loadouts (Standard, Heavy, Long range, Light, Defensive), which traded fuel, missiles and flares by weight.

**Why.** Fuel is the clock (vision principle 4: time pressure is physical, sized for a 5 to 8 minute match), and the vision says of fuel "nobody wants to carry more", so it is the same for everyone. The round 4 loadouts were a dial, not a rock-paper-scissors (no cycles), and anything with fewer missiles lost. PR #23 states no further reason for fixing fuel, and no pylon variant with a fuel choice was measured.

**Measured** ([strategy.md](strategy.md#round-5-pylons-2026-12-05), round 5). Whole-team loadouts are still a dial: every loadout without missiles loses (18 to 47%), flare pods never pay (Missiles + Flares loses to Missiles x2 at 13 to 50%), and one jammer pair is worth about one missile pair. As role tools, jammers revived going low (Low 20% → 40% at 2v2, Flank 42% → 53%), and the 2v2 plan matrix has eight counter cycles, up from four; 4v4 has one. Rush lost the most (to 28% and 39%) because it lived on Long range's extra fuel; giving it a new edge is open on the [roadmap](roadmap.md).

## 2026-12-06: Radar warning receiver measured and parked

**Decision (agent, PR #23).** Not merged. The radar warning receiver (a radar that is on can be heard by any enemy inside its cone out to 30 km, shared with the team; the low plans fly silent; amber ticks on the HUD scope) was parked on a `radar-rwr-experiment` branch, which is not on GitHub (owner's PC, if anywhere).

**Why.** It helped the listener, not the hider ([strategy.md](strategy.md#round-3-radar-gives-you-away-2026-12-05-not-kept), round 3). High, the simplest plan, got stronger (62% → 68% at 2v2) because it hears everyone who uses radar; going silent cost the low plans more sight than it gained them in stealth. Flank fell from 40% to 28% (47 of 50 matches against Cap were draws), and the 2v2 counter cycles went from seven to none (two at 4v4).

**Alternatives.** The version where hearing a radar gives only a direction, not a position, and silent jets still get their team's radar picture over the datalink: measured 2026-12-08 and left switched off ([strategy.md](strategy.md#round-14-a-radar-heard-as-a-bearing-silent-roles-on-the-datalink-2026-12-08-67-not-kept), round 14; the entry below).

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

*Superseded in part by the 2026-12-07 entry below (issue #79): the test now builds on one thread.*

**Decision (agent, issue #31).** `TerrainTests.BuildsQuickly` times `new Terrain(3)` by the process's CPU time (`Process.TotalProcessorTime` before and after, so the `Parallel.For` worker threads count) and fails above 8 s of CPU. It still reports the wall time beside it.

**Why.** On the 2-core cloud box the build takes about 2.6 s wall when idle but 4.3 to 10 s when other builds run, so the old 4 s wall limit failed on load alone. CPU time barely moves with load: 4.4 to 5.1 s with sibling worker builds running, 4.7 to 5.8 s with three extra busy loops on top (load average 13, wall 10 s). A real doubling of the build's work would pass 8 s.

**Alternatives.** Calling thread CPU time: misses the worker threads. Best of several builds: each build costs seconds and a long load spike still fails every try. A ratio against a reference workload timed in the same run: the reference and the build see different slices of a changing load, so the ratio is noisy too.

## 2026-12-07: How the in-game network toggle plays a match

**Decision (agent, issue #20).** The Network test page of the dev menu (off by default) routes the local player through `sim/net/NetSession.cs`: the match `GameRoot` sets up becomes the server, a second world from the same `CreateMatch` call becomes the client's, and `GameRoot.World` points at the client's world for the whole match, so the HUD, map, sound and kill feed all show the client's picture with no other change to the game layer. Calls inside it:

- **Bots stay on the server**, flown from the true world, as on a host. Only the player is behind the link.
- **Events arrive with snapshots.** Snapshots carry no events, so the session holds each server event until the client has a snapshot at or after its tick, then delivers it once. A real client would get them on a reliable channel; this is the same timing without building one. The player's death cause is copied across with the kill, since snapshots do not carry it.
- **Map orders cross at once.** Orders are slow map commands; this is a test of flying feel. Order latency can be added when there is a real order message.
- **On or off from the next match; delay, jitter and loss live.** Switching a running match between local and networked would need its two worlds rebuilt mid-flight. The sliders change both links each frame.
- **Saved like every other slider** (the tuning file), so it survives a restart. To keep a networked match from passing for a local one, an amber line at the bottom of the HUD names the link and the round trip whenever it is on.

**Alternatives.** Driving the HUD from the server world and only delaying the player's jet: cheaper, but it would show the others in the present and hide the very lag the owner is meant to feel. Running the bots as network clients too (as `NetMatch` does): costs a client world per bot each tick for nothing the player can see.

## 2026-12-07: No second jet yet; airframe variants stay in the harness

**Decision (agent, issue #21).** The jet triangle was measured with three harness-only variants of the default airframe (`tools/BalanceHarness/Jets.cs`, `jets` mode): Burner (+25% burner thrust, paid in weight, fuel flow and a hotter plume), Turner (+25% wing area, paid in weight and drag) and Carrier (a third missile pair, paid in weight and rail drag). No triangle: within noise from the normal start, and a ladder (Turner > Burner ≈ Standard > Carrier) from a neutral pass ([strategy.md](strategy.md)). So no second jet goes in the game. The next step is bots that fly to their jet's strength (the burner jet slashes and extends instead of turning, the carrier shoots from range), and the head-on merge deciding fewer fights (#33); then rerun `jets`.

The burner plume's heat moved from a constant in `Heat.Of` to an airframe number, `Airframe.BurnerHeat` (3, unchanged, and in the dev menu), so a bigger engine can be a hotter one. `Airframe.Clone()` lets the harness change a copy without touching the shared jet.

**Why.** GOALS item 4: measure first; add jets only when one plays well. A jet that only wins by turning better, or only loses, would be a straight upgrade or a trap, not a choice.

**Alternatives.** Per-jet missile energy for the carrier (a longer motor) instead of more pylons: needs a per-aircraft missile definition in the sim, a larger change for a first measurement; tried if the carrier ever needs a reason beyond shot count. A different fly-by-wire g limit per jet: left out, since the limit is the pilot's and the flight computer's, not the airframe's.

## 2026-12-07: Bots fly to their jet's strength; the jets still make no triangle

**Decision (agent, issue #52).** A tactics bot reads its edge over the jet it fights from the two airframes and fights to it (`sim/Matchup.cs`, design.md, Bots): a jet that turns worse and is faster **slashes** (fights fast, one pass, then zooms away on the burner and comes back), and a jet that turns worse with more missiles left **ripples** (no pause before a shot, a second one with the first still flying). The edges come from the airframes as built (empty mass with the start fuel, wing, alpha and g limits, burner thrust, clean and transonic drag), not from fuel burnt or missiles fired: a pilot knows the other jet's type, not its tank, and two jets of one type then read exactly even, so the standard jets fly as before (harness `-- 20`: no differences in any table). The `Classic` yardstick doesn't do it. A slashing bot that loses sight of the jet it is running from keeps fighting it for 8 s (`BotSlashTally`): without it a run put the enemy in the eyes' blind cone behind, the bot dropped to cruise at 4 g and was gunned. That is the bot knowing for a few seconds where a jet it just passed is, which a pilot does; it is perception, not physics, and only while slashing.

**Measured** (strategy.md, "Jets"). Still no triangle: the Turner (+25% wing) dominates. From the normal start in 1v1 the slashers take 13 to 26 points back from it (Turner overall 80% → 61%); from a neutral pass and in 2v2 little or nothing. Rippling moves the Carrier against the Standard inside the noise.

**What's missing for a triangle.** (1) **A run must be survivable.** The heat seeker makes speed a trap: a jet only uses its speed edge on the burner, the burner is four times as hot as dry power (5.5 for the Burner jet), and a run shows the plume to a jet that turns round in 6 s. A faster jet needs either a cooler way to be fast (dry thrust, i.e. a jet that buys dry thrust, not burner) or a missile that can't take a tail shot at a jet opening the range (a shorter seeker reach, or motor energy that runs out on a tail chase). (2) **The Turner pays too little.** Its 42 m/s of top speed only matter to a jet that can leave, and its drag costs no fuel that a 100 s fight notices. Fuel is the clock (vision), so a bigger wing that burns more fuel at fight speeds, or carries less, would make waiting it out a strategy. (3) **Missile count is worth little while flares beat most missiles** (Pk 12 to 14%); more missiles only matter if each one is a real threat, so the Carrier needs a different buy (per-jet missile energy, #21's alternative). Each of these is a physics or weapon change to measure with `jets`, not more bot behaviour; no second-jet issue is opened until one gives a triangle (measuring them: #58).

**Tried and dropped** (1v1 Standard and Burner against the Turner, 100 to 200 a pairing). A flat run straight away (blind cone; 1 to 5%, from 5 to 11% staying), with the tally kept but flat (the Turner chases and fires up the tailpipe: 1 to 8%), a dry run (gunned: 2%), running only once the enemy's nose is 150° off (5 to 10%), a short run to 1.5 km (3 to 4%), fighting fast without ever running (28 and 32% from the normal start, 10 and 13% from a neutral pass: the kept part of the slash, the run on top adds 8 to 10 points from the normal start). The same rule against the Standard, whose turn the Burner is within 2% of, cost the Burner up to 9 points, hence the 2% margin (`BotEdge`).

## 2026-12-07: The jets' candidates give no triangle; what the physics says instead

**Decision (agent, issue #58).** Four more harness-only jets measure the physics changes the #52 entry named, one each: the **Cruiser** (+40% dry thrust, burner total unchanged: fast and cool), the **Delta** (the Turner's wing at the standard span, so induced drag ×1.25), the **Dry** (the Turner with 900 kg of fuel, not 1,500) and the **Striker** (four missiles whose motor burns 60% longer, heavier on the rails). For the Striker a jet now carries a reference to its missile (`Aircraft.MissileKind`), the shared tunable `WeaponDefs.Missile` unless the harness gives it another; the standard jets are unchanged bit for bit (`-- 20 --json` against `origin/main`: no differences). Network snapshots still rebuild missiles with the shared one: no jet in the game carries another. No second jet goes in the game, and no follow-up second-jet issue is opened.

**What was learnt** (strategy.md, "Giving speed, fuel and missiles a physics reason"; all eight jets, 200 matches a 1v1 cell from each start, 100 a 2v2 cell).

1. **There is no cool speed.** The transonic drag rise sits just above the dry top speed, so 40% more dry thrust buys 27 m/s (313 → 340 m/s at 4 km), and the chaser on its burner does 405. Speed in this physics means the burner and its plume; a jet can't be fast and cool, only less hot (a lower `BurnerHeat`) or less draggy through the sound barrier (a lower `WaveDrag`, an area-ruled jet).
2. **Fuel is not a clock in a duel.** Jets end every matrix with 72 to 83% of their fuel. Less fuel only makes a jet lighter, and the Dry is the strongest jet measured. A turner pays in fuel only in fights long enough to drain it: that is arena size and the fuel game of the vision, not an airframe number.
3. **The best turn at the g limit decides, and the wing area sets it.** The Delta pays in sustained turn (1.5°/s) and loses 6 to 8 points against the Turner's results, but keeps its best turn and still wins 70% from a neutral pass. A turner loses its edge only if its best turn costs something: a lower g limit for a bigger, heavier wing structure, or slower roll (a bigger span's roll inertia).
4. **Missile energy doesn't decide fights that come to a turn.** Longer-burning missiles stay within noise: the shots that count are short ones in a turning fight, where flares beat them.
5. **Since #57 the normal start is near even** (Turner 58%, the rest 45 to 52%); the dominance is in the turning fight.

**Why keep all four in the harness.** They are numbers in the `jets` table that the next candidate is measured against, and they cost nothing in the game. Speed, fuel and missiles were the three physics reasons GOALS item 4 named; each now has a measured answer.

**Alternatives.** A bot that runs dry on the Cruiser (a slash read from dry thrust): not tried, since the chaser's burner is 65 m/s faster than its dry top speed, so the run is caught (#52 measured a dry run at 2%). Combining candidates (a Delta with less fuel): each was measured alone first, as the issue asks; none moved the Turner far enough that a combination would close the gap.

## 2026-12-07: The fuelled crashes were slow dives over the hills, not a stall; the terrain safety looks ahead further

**Decision (agent, issue #60).** The issue read the crash lines as jets mushing into the ground at the stall in a pull-up, and proposed pulling to the alpha of best climb instead of the limit. Traced tick by tick (Bracket v Pincer 4v4 seed 34, Flank mirror 4v4 seed 31, `plans 50` on 9ad4f76), both were something else: a slow jet (0.85 of its best turn speed) in a rolling fight 600 to 700 m over the mountains rolled over and pushed or pulled on into a vertical dive while the pull-out margin still read the shallower path it was on; when the margin finally went negative it pulled out through the canopy, at the alpha limit, toward a slope the margin had never scanned (it looked only along the flat velocity, which points nearly anywhere in a vertical dive), and hit the slope nose up and climbing. The crash line is the moment of impact, which is why it looked like a mush. Three changes to `Autopilot.ApplySafety`:

1. **The dive the pull starts from** is the worse of the present path and the one the jet's acceleration is carrying it into over the reaction and roll-out time (at most 1.5 s).
2. **The ground the margin scans** is under the pull-out heading (through the canopy) as well as under the path.
3. **No steeper near the floor:** with the margin under twice the minimum clearance, a wanted direction is lifted to no steeper than the present path, more firmly the closer. Without it a bot could roll over and push into a vertical dive inside the margin's 350 m buffer faster than the pull-out could start.

Fixing those, a third crash appeared in `plans 50` (Bracket v Flank 4v4 seed 18) that is the issue's failure: a low-fuel jet (under bingo, so dry power) hung at the alpha limit at 0.3 to 0.5 of its best turn speed for a minute of a slow fight a few hundred metres up, its speed bleeding to 40 m/s, until it couldn't out-climb a slope. So a fourth: **slow and low, unload.** Under 60% of the best turn speed and 1,500 m over the ground the pull is capped at the lift of an alpha that falls from the limit at 60% to half the limit at 45%, never under 1 g, unless a pull-out is due or the ground is close ahead (`SimConfig.SlowUnloadShare`, `SlowUnloadHeight`, `SlowUnloadAlpha`, on the F1 General page). Below best turn speed the alpha limit is still the right pull-out (it gives the most lift and the tightest arc), so the cap never applies to a pull-out; it applies to the fight that bleeds the speed in the first place.

**Measured.** `plans 50`: no crashes at 2v2 or 4v4 (was three fuelled at 4v4); `-- 100`: no fuelled crash; `-- 20` and the plan matrix otherwise within noise (strategy.md, round 12). SimTests replay the two crashes from a few seconds before impact (both fail on 9ad4f76), and check the margin counts a curving dive and the slow-and-low cap.

**Alternatives.** Pull at the alpha of best climb in every slow pull-up, as the issue proposed: it gives less lift exactly when the jet is pointed at the ground, and neither traced crash was a pull-up that more alpha would have lost. A turn toward lower ground when a slow jet can't out-climb a slope: not needed once the jet stops bleeding its speed low down; left until a crash asks for it. A hysteresis on the unload (a bot flag): the ramp from 60% to 45% gives the jet an equilibrium instead of switching, and keeps the safety stateless.

## 2026-12-07: Online play, hosted on a player's PC

**Decision (owner, then agent).** The owner made locally hosted online play the only milestone: one player hosts a match on their own PC and friends join over the network. How it plays is in [network.md](network.md).

- **On the network test's netcode, not a second one.** The client is the `NetClient` the simulated-link test proved (prediction, cubic interpolation), and the host flies friends' jets with `RemotePilot` and rewinds gun rounds through `PoseHistory`. An earlier attempt on a stale branch had its own prediction and no lag compensation; it was rebuilt on main so there is one netcode to tune. `NetClient` now talks to an `INetLink`, which the simulated link and the online client's packet pipes both implement.
- **Server-authoritative snapshots, not lockstep,** as for the network test: the physics is float, so only the host steps the real world.
- **The host's game is the server (listen server).** No separate program to start; the host code is engine-free, so it can run headless on a rented machine later.
- **Plain UDP from `System.Net.Sockets`, not Godot's ENet or high-level multiplayer.** It keeps the network code free of Godot (the rule for `sim/`), lets the command-line tests run the real host and client, and adds no dependency. Nothing needs reliable ordered delivery: inputs repeat the last two in every packet, snapshots replace each other, events and orders are numbered and repeated until confirmed. It sits behind `ITransport`, so a relay is one new class.
- **The snapshot envelope carries what `Snapshot` leaves out** (each jet's order, whether a person flies it, numbered events with a kill's cause), so `Snapshot` itself is unchanged and the network test keeps measuring the same thing. (Superseded in part by "Every packet fits one datagram", 2026-12-07: `Snapshot` is now made per client and packed.)
- **The client's clock starts at the first snapshot's tick.** Any offset left is absorbed by `RemotePilot`'s measured delay, and the view lag each input carries is in the client's own ticks, so lag compensation rewinds by the right amount without a clock sync.
- **The host takes each tick's input once, and only if it can still make its slot.** A repeated or hopelessly late copy offered to `RemotePilot` would raise its delay for nothing.
- **Online names are global** ("Blue 2", "Red 3", players' own names) because event text is written on the host and read by everyone. Offline keeps "You", "Wing", "Bandit".
- **No pause online.** Esc opens the menu but the match keeps going and your jet flies its map order meanwhile. Fast-forward while spectating is off too.
- **The host's dev-menu changes apply to everyone for the match,** or a client's prediction would fly a different jet from the host's. Camera values are marked local and stay on each PC.
- **LAN games are found by broadcast** (no typing, so a controller can join); internet play is by address and a forwarded UDP port. A relay or rented server is out of scope for now.
- **A client who drops out is replaced by a bot; the match ends if the host leaves.** Host migration is not worth it for friends' matches. Late joiners wait in the lobby for the next match (elimination has no respawns).

**Measured.** Two copies on one PC, 4v4 with a bot in each person's seat, 40 ms and 3% loss added on the client's sends: 83 to 100 ms round trip, snapshots of 1.4 KB at 20 a second (about 29 KB/s from the host per friend), corrections 0 m except one-tick steps (under 4 m) when the host's input delay moves.

**Alternatives.** Keeping the earlier attempt's own netcode (full flight-computer state in every snapshot, 30 a second, its own prediction): it predates lag compensation and would have left two netcodes. Godot's high-level multiplayer: ties the server to the engine.

## 2026-12-07: The jink starts before the other gun reaches

**Decision (agent, issue #69).** A tactics bot jinks out of a head-on pass from 1,800 m (`SimConfig.BotJinkRange`, was 1,200 m), before the other jet's gun reaches at 1,100 m, and when the other jet's gun lead is within 3° of its nose (`BotJinkCone`, was 2°; bots fire inside 0.9 to 1.6°). Nothing else in the jink, the gun or the bot changes. This updates the tuning of the 2026-12-07 jink entry (#33).

**Why.** Harness `duel 800` (Full v Classic) on main e210d24 had the classic bot winning the first pass 117 kills to 104, 85 of them with its gun. Logging every one of those gun kills showed the same thing: the tactics bot had already jinked and was still pulling 6 to 9 g, 30 to 45° off the line, 500 to 700 m out, with the classic bot's nose within 1 to 5° of its lead. The gun's lead counts the target's acceleration (`Gunnery.Aim`), so a steady pull begun inside the gun's reach is solved, and a jet pulling across the shooter's sight line shows it its top, about five times its nose-on area. Started before the gun reaches, the jink has the jet well off the line, and turning away, when the shooter could first fire. Measured (`-- 100`, before → after): Full v Classic in the style matrix 57% → 75% (59% → 76% as the row, 55% → 74% as the column); `duel 800` 62% → 74% (first pass 104–117 → 83–47, the classic bot's gun kills there 85 → 40; first turning fight 170–124 → 170–106; kills while one jet runs 153–5 → 242–3: more fights reach a stalemate the classic bot runs from); first kill at the first merge 23/44/69% → 10/30/61% (1v1/2v2/4v4), style matrix 24% → 13%. No fuelled crash in any table, `plans 50` included.

**Cost.** Turning fights from a neutral pass: Tactics v Classic 85% → 81%, Guns-only v Classic 72% → 69%, the guns-only mirror 62 s → 75 s with 2 empty-tank crashes and 4 flameouts of 400 (none before): jets re-merge inside 1,800 m, so a jink now starts at more of the slow passes in a turning fight. 1v1 team-size matches run 96 s → 105 s; the style matrix has 22 timeouts (was 19) and one empty-tank crash. In `plans 50` Bracket falls 12 points at 2v2 and 8 at 4v4 and Stack rises 11 at 2v2 ([strategy.md](strategy.md), round 13).

**Tried and dropped** (`duel 800`, Full v Classic, whole matches; 62% before). Holding the jink longer after their gun is off (`BotJinkHold` 1 s, 1.5 s, 2 s, 3 s): 65%, 65%, 63%, 57%; it won by making the classic bot run more, while the tactics bot lost the turning fight (first turning fight 170–124 → 78–101: jinking on through slow re-merges showed the classic bot its side). A jink that pulses (pull, unload, at 0.4 s): 59%; one whose pull turns about the sight line (a corkscrew, 180°/s and 360°/s): 62% and 55%: each swung the nose back across the shooter. Ending the jink once the range opens: no change. A longer gun shot (1,400 m or 1,700 m) at a nose-on target that isn't pulling: no change from the jink range alone (70% at 1,500 m, 73% at 1,800 m, 72% at 2,200 m). The 3° cone alone gave 62% (fewer classic first-pass kills, 98, but no more wins); 1,800 m with the 2° cone, 67%.

## 2026-12-07: Flares reach clients on their event, not in the snapshot

**Decision (agent, issue #75).** The host's flare-pair event carries the pair as it was at the end of the release tick (the tick, the age, each flare's id, position and velocity). The client takes the event once, through the numbered event channel, and flies the pair itself with the host's own step (`World.StepFlare`, split out of `World.StepFlares` with the same arithmetic), removing each flare when `World.FlareGone` says so. `Snapshot` is unchanged, so the network test still measures what it did. `NetConfig.ProtocolVersion` is 3.

- **Clock.** Another jet's flares are flown to the render time, the clock that jet is drawn on, so they leave it where it is seen. Our own are flown to the host tick our predicted jet stands for (this tick plus the host's input delay, newest snapshot tick minus its ack), so they leave our jet where we see it rather than a round trip behind it. If our jet is dead they use the render time. A clock that moves back holds the flare still; one that jumps steps it more than once.
- **Sound.** The pair's event goes to the game when the pair appears, not when the packet lands, so the pair is heard where it is seen. Other events keep the host's order; flare events can come later than them.
- **For show only.** Client flares never steer anything; missiles come from the snapshot as the host flew them.

**Why.** Flares are deterministic once released: same start, same float steps, same terrain, so the client's flare is the host's to the bit (the test finds 0 m difference), and burns out on the same tick. Sending state instead costs every snapshot: at 4v4 with every jet flaring there are up to 64 flares in the air, about 1.8 KB a snapshot at 28 bytes each, on a 1.45 KB snapshot. The event costs about 86 bytes a pair, once: the envelope averages 1.51 KB with every jet flaring, 2.1 KB on the one tick when all eight jets drop a pair together (they do in the measurement because every dispenser starts ready; in play the automatic dispensers fire as missiles close, so pairs spread out).

**Alternatives.** Flare state in the envelope: simple, but over a kilobyte a snapshot when it matters. A bare "pair released" event the client turns into flares from the jet's interpolated pose: fewer bytes, but the interpolated pose is not the host's, so flares would start metres off and missiles decoyed on the host would turn toward nothing.

## 2026-12-07: The terrain build-time test builds on one thread

**Decision (agent, issue #79).** `Terrain` gains a second constructor, `Terrain(seed, threads)`, which caps the `Parallel.For` at `threads` workers (`ParallelOptions.MaxDegreeOfParallelism`; `new Terrain(seed)` passes -1, no cap, as before). `TerrainTests.BuildsQuickly` builds `new Terrain(3, 1)` and keeps the process-CPU-time measure and the 8 s limit; a new `SameGroundOnOneThread` test checks the one-thread build matches the parallel one bit for bit. The game's build is not capped.

**Why.** Process CPU time over a parallel build counts every worker thread, idle spinning and hyper-threaded slowdown included, so it grew with the core count: about 4 s of CPU on the 2-core cloud box, 15 s on the owner's 12 threads, a failure on every run there. On one thread the CPU time is the work itself, whatever the machine has: 4.9 to 5.7 s on the loaded cloud box with `DOTNET_PROCESSOR_COUNT` 2 and 16 alike. Doubling the work per cell (each cell's height computed twice) took it to 11.2 s and failed the test.

**Not capped in the game.** On the 2-core box the parallel build's wall time halves (4.4 s on one thread, 2.2 to 2.5 s uncapped) and its CPU time is the same as one thread's within the noise, so there is no idle cost to save here; a 12-thread machine wasn't available to measure, and capping without a measurement could slow the owner's match start. Left as is.

**Alternatives.** Counting height samples instead of time: wouldn't catch the per-sample cost growing, which is the likelier regression. Timing the parallel build at a fixed `MaxDegreeOfParallelism` above one: the workers still spin and still share cores differently by machine.


## 2026-12-07: A lower g limit or slower roll doesn't take the bigger wing's edge

**Decision (agent, issue #63).** Four more harness-only jets, each the Delta paying for its best turn in one more way: the **Delta8g** and **Delta7.5g** (the flight computer holds the bigger wing to 8 g, and to 7.5 g, where its best turn rate equals the Standard's), the **DeltaRoll** (roll inertia ×1.4, roll rate ×0.75), and a speed jet, the **AreaRule** (transonic wave drag ×0.5, +300 kg). A **Delta6g** (6 g) is kept as a probe and measured only against the wings. For the g limit and roll rate a variant now flies its own copy of the flight computer (`FlyByWire.Clone`, `Jets.Variant.ChangeFbw`); every jet in the game still flies the shared `FlightDefaults.Fbw`, so the standard jets are unchanged bit for bit (`-- 20 --json` against `origin/main` 8d01a94: no differences). The `jets` mode takes an optional list of jets (`jets 200 1 Standard,Delta,Delta6g`), so a probe needn't fly the whole matrix. No triangle (strategy.md, "Making the turner's best turn cost something"), so no second jet goes in the game and no follow-up second-jet issue is opened.

**What was learnt** (200 matches a 1v1 cell from each start, 100 a 2v2 cell).

1. **#58's reading was wrong: the best turn at the g limit doesn't decide.** The Delta7.5g has exactly the Standard's best turn rate (29.7°/s) and beats it 85% from a neutral pass, as the 9 g Delta does; the Delta6g turns 3°/s worse at its best and still wins 64%. The edge is lift per kilogram at the alpha limit (wing loading): below its corner speed a jet turns at the alpha limit, and there the bigger wing turns faster at every speed and on a smaller circle. A g limit only caps the rate above the corner speed, where these fights aren't decided.
2. **So a g limit and roll each cost a few points, no more.** 9 → 8 or 7.5 g: 5 points from a neutral pass (69 → 64%), none from the normal start. A quarter less roll: 4 and 3 points. The normal start is near even for every jet (41 to 59%), and 2v2 is even (47 to 54%), as before.
3. **Speed is worth nothing in a duel, however it is bought.** Burner thrust (#21), dry thrust (#58) and now half the transonic drag (51 m/s faster at the same heat) all stay at or under the Standard: a fight flown at twice the best turn speed never reaches top speed.
4. **The bots' turn reading assumes the same g limit.** `Matchup.TurnLoading` reads the edge from the best turn speed (weight × g limit over the wing's lift), so a lower g limit reads as turning *better*: against the Delta7.5g the Standard reads itself the worse turner and slashes, as it does against the Delta. Given point 1 that reading is the right one in practice (a smaller circle, a better turn below the corner); it is left as it is.

**What would cost a turner, then.** Only something that touches lift per kilogram at low speed, or keeps the fight above the corner speed. In the airframe that means a smaller `MaxAlpha` or `StallAngle` for the bigger wing (a thin, high-speed section), which is less wing by another name; outside it, a fight that doesn't come to a slow 1v1 turn: 2v2 is already even, and the vision's fuel clock and bigger arenas (#58) are the other road. Neither is a second jet yet, and the current milestone is online play, so this is recorded rather than queued.

**Alternatives.** Combining the costs (a Delta at 8 g with slow roll and less fuel): each is a few points, and the 6 g probe shows even the deepest g cut leaves a 64% edge, so a combination would stack a few points at a time and still leave the bigger wing ahead. A roll cost from the physics alone (more roll inertia, the same flight computer): the flight computer's roll loop scales its command with the inertia, and at fight speeds (170 m/s) the ailerons have about 1.5 times the moment a full-stick roll asks of the standard jet, so 1.4 times the inertia rolls as fast as before (by the numbers, not flown); the rate the flight computer allows is what slows it, so both change.

## 2026-12-07: Every packet fits one datagram

**Decision (agent, issue #76).** No packet the host or a client sends carries more than 1,200 bytes of UDP payload (`NetConfig.MaxDatagram`): under the 1,472 bytes an Ethernet MTU leaves, with room for VPN and tunnel headers, so nothing is split into IP fragments. Losing either fragment of a snapshot lost the snapshot, and some home routers and VPNs drop fragments outright. `NetConfig.ProtocolVersion` is 4. How it is met, cheapest first:

- **Each client gets its own snapshot.** Its own jet goes in full (134 bytes: prediction replays inputs from it, so every float stays). Every other jet is packed to 55 bytes for drawing and interpolation: position exact, velocity, acceleration and rates in 16-bit steps (0.05 m/s, 0.02 m/s², 0.001 rad/s), attitude in 8 bytes, the three control surfaces in a byte each (the model moves them), engine, fuel, health, heat and stores in a byte or two, and no flight-computer memory (nothing flies another jet on a client). Only the client's own team's radar blips and map orders go (the map shows nothing else). A 4v4 envelope fell from about 1,445 bytes to about 635.
- **Gun rounds are named, not sent.** A round is ballistic, so the snapshot says which rounds were fired since the last two snapshots: shooter, serial, tick, how late in the tick, spread (5 bytes, against 27 for a round's state, which every snapshot repeated for the round's 2 s life). The client makes each from the shooter's pose at that tick, interpolated between the snapshots around it as the jet is drawn, with the host's own arithmetic (`World.NewRound`, split out of `FireGun`), and flies it with the host's step (`World.StepRound`, split out of `StepBullets`). Two snapshots carry each round, so one lost snapshot loses no tracers. The host still decides every hit: the rounds that hit (`World.SpentRounds`) ride in the snapshots too, so the client stops each at the host's tick. Rounds are flown on the clock their shooter is drawn on, as flares are: another jet's at the render time, ours at the tick our predicted jet stands for. This moved from `OnlineClient` into `NetClient`, so the dev menu's network test and `tools/NetTest` draw rounds the same way.
- **The host's dev-menu values travel as (index, value) pairs,** 6 bytes each, so all 117 shared values changed still fit the lobby packet (1,061 bytes with eight players).
- **A fixed order for what doesn't fit.** The header, every jet and the radar always go (about 660 bytes at 4v4). Then unconfirmed events, up to 240 bytes (more since 2026-12-30, when missiles and rounds leave room; the first always if it fits; the rest wait, since events are repeated until confirmed anyway); event texts are clipped to 64 bytes. Then missiles chasing or fired by this client; rounds fired since the last snapshot; the other missiles; repeats of older rounds; each nearest first. Rounds go before far missiles because they are cheap and a round left out of both snapshots it could ride in is never drawn, while a missile is back in the next snapshot that has room. A packet over the budget is never sent (counted as `Oversized`; the tests assert none).

**Measured** (`OnlineTests`, 4v4, eight people, 60 ms and 5% loss each way, 25 s; before = main 1ff6794 with the same scenario). Every gun firing and every flare button held: envelope mean 14,502 → 932 bytes, largest 15,255 → 1,051, nothing left out, every client draws 99% of the rounds. With 8 missiles in the air too: 14,870 → 1,140 mean, 15,623 → 1,200 largest, about one repeat or far missile left out a snapshot, 98% of rounds drawn. With 32 missiles and a standing backlog of long events: 17,442 → 1,196 mean, 18,775 → 1,200 largest, about 31 far missiles or repeats left out a snapshot, at least 93% of rounds drawn. A client's round is within 0.5 m of the host's for 99% of rounds (worst 4.6 m, a round made from a pose carried past the snapshots after losses); prediction corrections and interpolation error are unchanged. `BalanceHarness -- 20`: no differences.

**Alternatives.** Splitting a snapshot over several datagrams, each useful alone: keeps every byte but doubles the packets and the code paths for no gain once the content fits. Delta compression against an acknowledged snapshot: the most bytes saved, but it needs snapshot acks and a baseline per client, and was out of scope while cheaper steps met the budget. Rounds as full state, quantised: still about 15 bytes a round each snapshot for 2 s, so eight guns firing (480 rounds in the air) could never fit. Sending a "firing" bit per jet and letting the client fire its own rounds: fewer bytes, but the rounds would not be the host's (spread and timing), and the hits the host decides would not land on them.

## 2026-12-07: A guns-only jet is a handicap against a missile jet

**Decision (agent, issue #70).** The guns-only bot keeps losing to a bot with missiles of the same jet (30% and 31% against the bot that never defends in the `-- 100` style matrix, main 1ff6794), and that is intended: a jet that leaves its missiles at home, or has fired them all, gives away its best close-range weapon. No bot change; the harness's `duel` now counts missiles launched inside 500 m, their hits, and hits by a missile a flare had already decoyed.

**Why.** The loss is not the approach from 30 km, as #70 guessed: from a neutral pass it is the same 33%. In the turning fight the gun is even (547 to 512 gun kills, 1,600 matches from a neutral pass) and the missile adds 514 kills, all but a handful fired inside 500 m at a slow jet meeting it nose to nose at a re-merge. A 25° seeker cone held for 0.6 s comes on before a 1 to 2° gun lead, and flares don't save a jet that close (about two thirds of those hits burst passing the jet after a flare decoyed the missile). This matches the whole-team loadouts ([strategy.md](strategy.md), round 5: every loadout without missiles loses, 18 to 47%) and the north star's "missiles, flares, a gun that needs lead": three tools are worth more than one. Whether a missile should be able to fire point-blank at all (a minimum range) is a weapon question (#85), not a bot one.

**Tried and dropped** (guns-only bot only, or any tactics bot with no missiles left against a jet that has some; `-- duel`, 400 matches from the normal start and 1,600 from a neutral pass against the bot that never defends, 200 and 800 against the classic bot; before: 33% and 33% against no-defence, 52% and 67% against classic):
- **Jink on the tone** (the "tracked" warning the player hears: an enemy seeker holding a tone of 0.3 inside 1,500 m, nose to nose): 12% and 4%. With 0.5 inside 700 m: 14% and 6%, though missile kills fell by 40%: turning off the re-merge hands the other jet its gun from behind.
- **Slash** (fight at twice the best turn speed, make a pass and run, as a faster jet does, `Matchup.Slash`): 48% and 30% against no-defence, but 10% and 13% against the classic bot. Running shows a hot tail to a jet that still has missiles, and a fast jet loses the head-on pass to one that holds its nose steady.
- **Slash, turning back as soon as the other nose comes within 45°**: 65% and 20% against no-defence (it baits the no-defence bot into firing its missiles head-on at range, where they miss), 17% and 18% against the classic bot.
- **Fast fight without running** (twice the best turn speed, no runs): 40% and 34% against no-defence, 16% and 54% against the classic bot, 37% and 34% against the full bot (was 32% and 33%).
- **No re-merge** (don't point at the other jet as its nose comes round): 31% and 27%; 51% and 61% against the classic bot.

Every change that helped against one missile bot cost more against another; none got above 50% against both from a neutral pass.

## 2026-12-08: Replays are the match start plus inputs per tick, recorded from outside the world

**Decision (agent, issue #65).** `sim/Replay.cs` holds a recording: the online `MatchStart` (seed, team size, each team's plan, people's slots and loadouts, the shared tuned values as text), a tuning fingerprint, and per jet its `ControlInput` on every tick it was alive at the start of (only those jets' pilots think in a tick). `ReplayRecorder.Capture()` is called after each `World.Tick` and reads `Aircraft.Input`, which the tick's pilots just set: no hook or flag in `World`, so recording off is the code as it was (the harness `--compare` says no differences). Playback is `Replay.Build(terrain)`: `MatchSetup.Create` rebuilds the jets with the same ids, places, plans and loadouts, and every jet's pilot becomes a `ReplayPilot` returning the recorded inputs in order; no bot brain runs. The state hash moved from `DeterminismTests` to `sim/StateHash.cs` (with its FNV-1a) so the tests and the harness share it; it leaves out the bots' own memory (`BotBrain.Extending`), which `DeterminismTests` still adds on top since its bots fly both runs.

**Format (version 1).** Magic `ATCR`, a 16-bit version, the 64-bit tuning fingerprint (FNV-1a over every shared tunable's key and value bits, and the tick rate), the tick count, the `MatchStart` bytes as online, the jet count, then the jets' inputs through `DeflateStream` (`System.IO.Compression`, part of the runtime): a flags byte per tick (pitch, roll, yaw, throttle changed since the jet's last tick; gun, missile, flares held) and the changed axes as float bits XORed with their last value. `FromBytes` refuses another magic or version and cut or corrupt bytes; `Build` refuses another tuning fingerprint and names the recording's tuned values. All with `ReplayException`.

**Why.** Floats must be stored exactly: a stick rounded to a byte flies a different match. The missile button is a per-tick bit, not the net layer's running shot count: a recording has every tick, so nothing can be lost, and the bit is the exact input the world saw. Map orders are not recorded: they steer only pilots (bots and the player's follow-order autopilot), and playback replaces every pilot, so they cannot change a replayed match. The MatchStart rather than raw `CreateMatch` arguments, because it already is what builds an identical match on another copy of the game (online), people and plans included. The check lives in BalanceHarness (`replay [matches] [size]`) rather than NetTest: it is a whole-match bot run with seeds, like the harness's other modes, and has nothing to do with links.

**Size.** About 34 KB per jet per minute for bots (4v4, 2026-12-08); raw floats deflated were 47 KB, the XOR with the last tick took it to 38 KB on the test 2v2. Bots move pitch and roll by a hair every tick, so the low mantissa bits are noise; a person's keyboard input repeats and should come out far smaller (not measured).

**Limits.** Same machine and build: the platform maths that stop cross-machine determinism stop cross-machine replays too. The terrain is not in the recording (`Terrain.Shared` is built from a fixed seed). Values outside the dev menu (code constants) are not in the fingerprint: a build with other constants is a different build.

**Alternatives.** A world hook (an `OnInputs` callback in `Tick`): unneeded, `Aircraft.Input` already holds the tick's inputs afterwards. Wrapping each pilot in a recording pilot: breaks code that checks `Pilot is BotBrain` (plans, the hash). Storing snapshots: hundreds of times larger and not a test of determinism. Quantised sticks: lossy, so they diverge.

## 2026-12-08: The host trusts a packet's address, not its contents, and bounds everything it reads

**Decision (agent, issue #77).** A datagram speaks only for the peer its address joined as: inputs fly the sender's jet whatever jet they name, orders go only to the sender's jet and its team's bots, and hello and leave change only the sender. Every packet is read whole and checked before any of it is used; a broken one is dropped and changes nothing. The limits chosen (`NetConfig`):

- **3 inputs and 32 orders a packet** (`MaxInputsPerPacket`, `MaxOrdersPerPacket`): what an honest client sends at most (the newest input and the two before; the 32 unconfirmed orders it keeps). A packet over either is dropped whole, not trimmed: no honest client sends one.
- **An input exactly `InputMessage.Size` (33) bytes,** at a tick from 0 to 10 s ahead of the host (`MaxInputLead` = 600 ticks). A client's clock starts at a snapshot's tick, so it is never negative; one further ahead could never be flown and would sit in the remote pilot's queue. Old ticks are left to the pilot, which drops them on its next tick.
- **64 inputs waiting a peer** (`MaxArrivedInputs`), so a burst can't grow a list between ticks.
- **An event ack below the next event number,** so a broken ack can't cost a client its events.
- **512 datagrams a `Poll`** (`MaxPacketsPerPoll`): an honest 4v4 brings fewer than 10 a frame; a flood waits in the socket and overflows there.
- **10 s for a snapshot's tick to jump** on a client (`MaxSnapshotJump`): longer than the 6 s timeout, so only a broken packet jumps further.
- **32 games in the LAN list** (`MaxFoundGames`).

Addresses that haven't joined are dropped from the transport as soon as their packet is handled. A join while a match runs stays a real join for the next match (the menu promises it), bounded by the 8 seats; its lobby packets no longer carry the match start. A seated player who says hello, or sends inputs for another match, is sent the start again, so a client knocked out of its match by a broken packet rejoins. Each packet is handled inside a guard that counts a throw (`Faults`) and goes on; the tests require zero, so a crash is found rather than hidden. The wire format did not change, so `ProtocolVersion` stays 4.

**Why.** With the port forwarded anyone can send the host bytes, and the match ends if the host goes. Checking the address and bounding every count is the cheapest defence that covers every packet, and dropping a whole packet keeps the rule simple: a packet either is what an honest peer sends or it does nothing.

**Alternatives.** Trimming over-long packets to the limit: keeps a little more of a broken packet for no honest gain. A per-address rate limit or ban list: out of scope (#77) and the 512-a-frame bound already keeps a flood from stalling the host. A join cookie (the host answers a hello with a token the client must echo): would stop a forged address drawing lobby packets, but changes the protocol for a bounded cost; left for later. Signing or encrypting packets: needs keys and accounts; out of scope.

## 2026-12-08: A radar heard as a bearing stays switched off

**Decision (agent, #67).** The direction-only radar warning with silent roles is in the code behind `SimConfig.RadarWarning` (F1 General page), **off by default**. Off, nothing changes: every radar is on, nothing is heard, and the harness matches `origin/main` bit for bit.

**What it does, on.** A jet inside an enemy radar's ±45° cone and within 30 km hears it as a flat unit direction (`Aircraft.Heard`): no range, no height, no track. A bot that sees nobody turns to face the heard radar nearest its nose, at its role's height; nothing else reads a bearing, so no bot flies to a point or shoots from one. Low, Stack's low half, Flank and Pincer's hammer fly silent (`Role.Silent`): radar off until within 10 km of where the enemy should be, still getting the team's contacts over the datalink.

**Calls made.**
- **Bearings are per jet, never shared.** Sharing them across the team invites putting two together into a position (the issue rules that out), and a pilot's warning receiver is in their own jet. Flat, because a bearing with an elevation angle and a known height of the listener gives the emitter's height band.
- **Which roles go silent:** the four that fly at 600 m, the same as round 3, so the two rounds compare. Stack's low half is the purest case of the idea (its high half radiates and shares).
- **When a silent jet turns its radar on:** within 10 km of its best guess of the enemy (round 3's rule), which also covers a fight (contacts closer than 10 km become the guess). Every other role always radiates.
- **What a bearing does to a bot:** it only turns the nose, and only when the bot sees nobody and its role neither flanks nor holds a patrol (a Cap stays on its orbit, a flank keeps its route). Turning away was the other choice the issue allowed; facing gives the bot's own radar the look, which is the reason a pilot would want the warning.
- **Not sent online, no HUD.** `RadarOn` is not in the snapshot, so a client would draw silent jets' radars as on; the switch is shared through the tuning sync like every non-local tunable, so it is the same on every machine. Both wait for the switch to be kept on.

**Why off** ([strategy.md](strategy.md#round-14-a-radar-heard-as-a-bearing-silent-roles-on-the-datalink-2026-12-08-67-not-kept), round 14). The vision's test was more cycles at 2v2 or 4v4, no plan under about 35%, and High not the gainer. 2v2 went from five cycles to six and no plan fell under 39%, but High gained the most there (44% → 50%), 4v4 lost its one cycle, and the plans that go silent did not gain (Pincer 49% → 43% at 2v2, Flank 53% → 45% at 4v4). Hearing helps the listener, as in round 3, now mostly by finding the fight sooner (timeouts 330 → 294 at 2v2, 142 → 82 at 4v4).

**Next.** The switch is a base for the next information experiment: hiding in clouds and valleys (terrain masking), or making silence pay by something other than not being heard.

## 2026-12-08: A slow jet turns away from rising ground instead of zooming up it

**Decision (agent, issue #71).** Traced with the harness's new `TRACE=seed` (the jet's last 50 s before a fuelled crash), every fuelled crash of `jets 200 1` and `jets 100 2` on main 15e67ba (six: Standard v Turner seed 93, Burner v Turner 139, Carrier v Delta 164, Delta v Delta6g 10, Turner v Carrier 139 from a neutral pass, Burner v DeltaRoll 24 at 2v2) was the same: a jet under bingo, so on dry power only, at 0.3 to 0.55 of its best turn speed, fighting or running out a few hundred metres over a slope that kept rising ahead of it. Each time the ground came inside the look-ahead, the safety pulled up at the alpha limit; each zoom bled the speed it had, the slope rose faster than the jet could climb, and in the end it mushed into the hillside nose high. #60's slow-and-low unload never applied, since it stands aside while the ground is close ahead. This is the alternative #60 left "until a crash asks for it". In `Autopilot.ApplySafety`:

1. **Slow among hills, turn for lower ground.** Under `SimConfig.SlowEscapeShare` (0.6) of the best turn speed and not diving steeper than about 15° (a dive is the pull-out's), when the ground is close ahead or the way the jet wants to go leads into ground its speed can't zoom over (v²/2g, with the 350 m minimum clearance to spare), it doesn't climb: it takes the way it wants to go if that is clear, else the heading, in 30° steps all round, whose highest ground within `SlowEscapeRange` (3 km) is lowest (a wider turn counting 20 m of ground against it, a turn against the present bank 100 m: a jet that swapped sides between two equal ways rolled through inverted and pulled itself into a dive). It climbs only if no way is lower (`Autopilot.EscapeHeading`). Both numbers are on the F1 General page.
2. **Flown as a level turn.** The autopilot rolls its target into the lift plane, so a target on the horizon off to the side asks for a bank near 90°, and a slow jet with little lift sinks through the turn (one did, into the ground). The target is raised above the horizon by the bank the lift at that speed can hold level (0.9 of it, 10° to 75°).
3. **No roll reversals on its back.** In `Autopilot.Steer`, on its back with the target above the horizon and about half a turn of roll away, the roll keeps going the way the wings already turn. Chosen afresh each tick, the way flipped with the smallest wobble, the wings stopped inverted, and the pull went on into a dive 450 m over the hills (Burner v Dry seed 180, a crash the first version of the escape exposed). Only there: applied to every roll, it changed the turning fights (a guns-only mirror circled to the time limit in `BotTacticsTests`).

**Measured** (`CRASHES=1`, before → after, same seeds). `jets 200 1`: fuelled crashes 5 → 1 (empty-tank 32 → 35); `jets 100 2`: 1 → 0 (empty 9 → 6). `-- 20`: no crash either way; the rest moved within the noise of 20 matches a cell (the PR has the table). The one left is Burner v Delta7.5g seed 79 (normal start): a slow 1v1 turning fight just over the minimum clearance, where the escape's raised level turn and the fight's own pull took turns and pushed the nose up to the vertical at 45 m/s, then nothing could bring it back before a slope; filed as a follow-up. SimTests replay five of the six crashes as whole matches (all five fail on main; the neutral-pass one needs the harness's start) and check the escape heading.

**Alternatives.** A cap on how far the turn's target is raised (0.15) or none at all: on the same seeds, 8 and 11 fuelled crashes in `jets 200 1` against 1 with the full raise. Escaping only while the look-ahead sees the ground, not when the wanted way leads into it: the jet turned away, then back toward the hill as soon as the ground left the look-ahead, and flew into it rolling from side to side. Trusting the zoom height when the ground ahead is within it: a jet at 0.57 of its best turn speed zoomed for a ridge v²/2g said it could clear and didn't (drag at the alpha limit). A hysteresis flag in the bot: the safety stays stateless; the bank preference does the same job.

## 2026-12-08: A dropped friend gets their seat back by a token, not their address or name

**Decision (agent, #78).** Each install has a random 64-bit seat key (`user://player-token.txt`, or `--token`), sent in every hello (protocol version 5). When a seated player with a key drops out mid-match the host keeps a record of the seat until the match ends; a hello with that key while the match runs gets the same lobby player and jet back. The client retries by itself for 30 s after 6 s of silence. Calls made:

- **A token, not the address or the name.** The address changes in exactly the cases this is for (a restarted game gets a new port, a router renumbers, Wi-Fi to cable), and the name is unique-ified by the host and anyone can type it. A token made once per install survives a crash. It is a seat key among friends, not authentication: the host keeps it to itself and never sends it out.
- **Seated ids are reserved while the match runs.** `FreeId` skips ids seated in the match, and newcomers' full check and team pick count the dropped players, so a returning player always fits and keeps their id, name and team: everything keyed by id (the start's seats, the lobby list) stays right without a remap.
- **Ignore until timeout.** A hello from a new address with the key of a seated peer the host still holds gets no answer and creates nothing; the old peer times out within 6 s and the next hello takes the seat. Taking the seat at once would let a second copy with the same key steal a live player's jet; refusing would need the client to show an error for a case that fixes itself in seconds.
- **A duplicate key is stored as none.** Two copies with the same key (a copied install, or `--token` mistyped) both play; the second just can't rejoin. Mid-match the "held by a live seated peer" rule applies first, so a duplicate never claims a live seat.
- **A bot flies the seat until the player's first input.** On a rejoin (and when the host still heard a player who heard nothing and said hello again) the seat's remote pilot starts afresh, so a returning client that counts its missile shots from zero fires none by accident, and the bot keeps flying until that client's first input of the match arrives. The jet's "person" flag turns on then, which is how every client learns "X is back" (and the flag turning off, "X lost connection"): no new packet or event for it, the smaller of the two ways the issue allowed.
- **No replay of missed events.** The returning client starts from the next event, as at a match start; replaying would need the host to keep every event of the match.
- **A broken start can't empty a running client** (found by the fuzz once the hello grew): a start whose seat isn't in its match leaves the client flying the match it had, instead of clearing it.

**Alternatives.** The address as the key (fails on the restart and new-network cases); the name (anyone can type it, and the host renames duplicates); a handshake with a host-issued key (#90's ground, and a crash loses a key held only in memory); taking the seat from a still-held peer at once (lets a duplicate steal a live seat).


## 2026-12-08: Flare pairs fly in `NetClient`, which holds each until a snapshot covers its tick (#82)

**Decision.** The flying of flare pairs moved from `OnlineClient` into `NetClient` (`AddFlares`, flown at the end of `NetClient.Step` on the same two clocks as gun rounds, one `Clocks` helper for both), and the capture of a released pair into one helper, `NetClient.ReleasedFlares`, used by `OnlineHost` and by the dev menu's `NetSession`. `NetSession` hands each pair to its client on the server tick it is released, and `NetClient` never draws a pair before it has a snapshot at or after that tick.

**Why.** The Network test drew no flares at all; now online and the test draw them with one copy of the code. Handing the pair over at once with that gate is the same as a reliable channel delivering the event with the first snapshot at or after it (how the session's other events reach the client), and it lets the pair be drawn on the tick that snapshot arrives; delivering it after `Client.Step`, as the other events are, would draw every pair a tick later. Online the gate never binds: a pair arrives in the envelope of a snapshot at or after its tick, which the same `Step` takes in. `OnlineTests`, NetTest output and the harness are unchanged.

**Alternatives.** Keep the session's own event queue for flares and hand pairs after `Client.Step` (a tick late, the gate not needed); put flares in `Snapshot` (ruled out by the issue: no wire change).

## 2026-12-08: Play-tests leave a replay and net logs; the replay checks itself and names its build

**Decision (agent, #94).** The game records every offline match and every match it hosts, and writes it to `user://replays/<UTC yyyyMMdd-HHmmss>-<n>v<n>.atcr` when the match ends, is left, or the game quits; the host writes `<same name>.netlog.txt` beside it, and each online client writes `user://netlogs/<UTC time>-client.netlog.txt`. The newest 20 of each are kept. On by default; the dev menu's Network test switch (a local value) and `--norecord` turn it off. The line formats live in `sim/net/NetLog.cs` so SimTests read exactly what a file holds; `game/PlaytestRecorder.cs` only writes files. Calls made:

- **Replay format 2.** A state hash (`StateHash`) at tick 0 and after every 60 ticks: once a second is the resolution a "around 2:10 it felt wrong" report needs, and costs 8 bytes a second against about 2 KB of inputs. Playback (`Replay.Play`) compares each and goes on past a difference, so the events are still there to read. The header adds the git commit and the protocol version, and the jets' names (they appear in event texts, which the hash covers; offline names its bots "Wing" and "Bandit"). Version 1 is refused: none exist outside tests.
- **The commit is stamped at build time** by `Directory.Build.targets` (`git rev-parse --short=12 HEAD`, "-dirty" with uncommitted changes) into the informational version, which `sim/BuildInfo.cs` reads. No package; without git the .NET SDK's own source-control stamp (the full hash) or "unknown" stands. Without it an agent opening the owner's file after `main` moved could not tell "the match diverged" from "wrong commit". The harness prints the file's commit beside its own and warns, rather than refuses: the events are useful even when the hashes miss.
- **Exact shared tuning.** `ExportShared` and the start's text now write the shortest round-trip form ("R") instead of "0.###". Import still snaps to the slider's steps, which already restored values entered on the menu, but the text no longer relies on that. `BalanceHarness -- replay <file>` imports the file's own values (`Replay.UseItsTuning`) before playing, so a file recorded with F1 values changed plays in a harness at defaults.
- **A change to shared tuning ends the recording** at the last tick flown with the old values: `ReplayRecorder.Capture` compares the fingerprint each tick (about 130 values, cheap), and stops when it differs, since the tick just flown already used the new ones. One file per tuning would need a second start mid-match; the host's net log says where it stopped.
- **What a hosted match needs to play back.** A remote jet's gun rounds look back by its `ViewDelay`, which its `RemotePilot` sets; the recording stores it per tick beside the input (a flag bit, nearly always unchanged), and the playback keeps a `PoseHistory` like the host. Map orders and the "a person flies it" flag change between ticks but steer only pilots, which playback replaces. The test flies a 2v2 with two friends on a lossy, laggy link, one dropping and coming back from a new address, and requires every checkpoint to hold and the unrecorded match to end on the same hash.
- **Offline matches are built from a `MatchStart`** (`MatchSetup.Create`, as online) so a replay can build them again. The enemy plan is now drawn from the seed like the host's, not from the world's random stream; offline matches are seeded from the clock, so nothing a player sees changes.
- **What each log holds** is what that side can measure: the host knows packets and arrivals per friend (inputs taken that second, input delay, slots stood in, snapshot sizes, left out, seconds since heard) and its own dropped and broken packets; round trip and corrections exist only on each client. Lines are once a second by the wall clock, plus a line for each join, drop, return, bot takeover and tuning change with its tick (`OnlineHost.LogEvents`, which unlike the notices name the seat). Logs are written as they go (flushed each line), so a crash keeps them; the replay needs the whole match and is written at the end.

**Alternatives.** Recording on clients (their world is a mirror of the host's: nothing to replay that the host's file lacks, and what they saw is in their log); a protocol message carrying client figures to the host (a protocol change for what a second file already gives); a hash every tick (8 bytes a tick, 60 times the cost, for a resolution nobody's report has); refusing a file from another commit (loses the event list when it would still help).

## 2026-12-08: Rear-aspect seekers, mid-air collisions, bots aim to miss

**Decision (owner, #104; the debate gate bypassed by the owner).** Three changes so the merge and the turning fight play like textbook BFM:

- **Rear-aspect seekers.** A jet's heat seen from dead ahead is 0.005 of its tail's (`MissileDef.NoseHeat`, was 0.1) and skin heat 0.01 at Mach 1 (`SkinHeat`, was 0.04). A seeker now sees a nose at a few hundred metres at most, even on the burner, and a beam or tail as before. The head-on pass is a gun pass; a missile shot is earned by getting behind, or at least on the beam.
- **Mid-air collisions** (`World.CheckCollisions`, friend or foe): two jets collide when one's centre passes through the other's shape times `SimConfig.CollisionScale` (1.5; 2 is the shapes touching), swept over the tick since a head-on closure covers ~13 m a tick. (The shape is superseded by 2026-12-12, "Mid-airs on the drawn jet's hull".) Both die and nobody scores ("collided with …"). The kill travels as an ordinary `Kill` event with no killer, so the wire protocol does not change.
- **Bots aim to miss** (`BotBrain.AvoidCollision`, every style): a jet passing closer than 40 m in the next 1.5 s (`BotAvoidMiss`, `BotAvoidTime`) gets a full pull toward the side it would miss on; dead on, each breaks right, which takes two head-on jets apart. It overrides fighting but not the terrain check.

**Why.** The owner's BFM review: front-aspect locks made the re-merge point-and-shoot (in the harness nearly every close-in missile hit was fired point-blank at a head-on re-merge), and with no collisions a nose held through a head-on pass cost nothing. Rear-aspect missiles keep the circle fight meaningful; collisions make pressing a gun snapshot to the last a real gamble. Without the bots' avoidance half of 1v1 matches ended in a mid-air.

**Alternatives.** A new `Collision` event type (old clients drop packets with an event type they don't know; a `Kill` with no killer already says it); collisions only between enemies (a wingman flying through his lead is a mid-air too); a collision-course warning on the HUD for the player (left for play-testing). The corner-speed cue the review asked for already exists: the speed turns green near the best-turn speed and the tape marks it.

## 2026-12-09: The LAN list says when a host is on another version, and asks every adapter

**Decision (agent, #107, passed debate).** `LanFinder` no longer drops an answer from another protocol version without a word: it records when one was last heard and whether that host is newer or older, and the join screen shows one line ("A game on your network is on a newer (older) version of the game: everyone plays from the same build") for 3.5 s after. The search also goes to each up IPv4 adapter's directed broadcast address (`address | ~mask`, `LanFinder.BroadcastOf`) besides the limited broadcast and loopback. Answers are handled by `LanFinder.Accept`, so the list's merge, expiry and sanity rules are tested without a LAN peer.

**Why.** The protocol version changed three times in two days and friends will soon play from zips (#101), so two builds on one LAN is the likely first failure, and it showed only "Looking…". A notice and not a row because only the version can be trusted in another build's answer: its name, counts and layout are not ours to parse, and joining it would only get a refusal. On Windows the limited broadcast leaves by one adapter (the preferred route), so a VPN client or a virtual adapter can take it into the wrong network; asking each adapter's own network is a few sends a second and adds to what was there.

**Alternatives.** A greyed row for the other-version host (its fields can't be trusted; the turn-1 debate version); a wire change so the version and a name sit in a layout fixed across versions (out of scope: no wire change); only the limited broadcast (leaves the VPN case to the play-test).

## 2026-12-10: Fuel forces the fight for now; later SAM sites close in from the edges

**Decision (owner).** Two cautious teams that both wait at home are not stopped by a new rule yet: fuel is the clock, and a team that hides runs dry. When the strategy work resumes after the online play-tests, SAM sites move in from the map's edges over the match and shrink the arena, so the teams have to meet (a shrinking map, the way battle-royale games force the end). Separately, the jet that flies its most fuel-efficient flight condition should have the most flight time.

**Why.** The owner picked the shrinking map from the four options in [strategy.md](strategy.md) (shrinking arena, ground radar on your own half, a scored zone, a draw that counts as a loss for both), and made it SAM sites: a threat in the world the jets already fly in, not a rule. Online play is the only milestone, so nothing is built now.

**What the code does today.** Fuel flow follows the throttle setting only (`FlightBody.Engine`: `DryFuelFlow` times the dry power, plus the burner's share), while thrust lapses with air density. So a jet burns the same at a given throttle at any speed or height, gets less thrust for that fuel up high, and with the triggers released always sits at `CruiseThrottle` whatever it is doing. Flying slower or at the best-drag speed only saves fuel if the pilot pulls the throttle back, and height costs rather than saves. Real jets burn roughly in proportion to the thrust they make, so a given throttle burns less up high, and they stay up longest near the best lift-to-drag speed. The fix (burn following thrust made, perhaps a cruise that holds the best-endurance speed) is a roadmap item; it changes how long matches run, so it needs harness numbers and a debate first.

## 2026-12-10: No yaw: the flight computer coordinates every turn, with a bigger rudder; bots aim the last degree by banking

**Decision (owner's call 2026-12-09, #115; implementation calls by the agent).** The stick has no yaw axis for anyone: `PilotInput.Yaw`, `ControlInput.Yaw`, the sideslip request and its four tunables and dev-menu entries are gone, Q/E and L1/R1 are unbound, and the sideslip loop always steers to zero. The input message and the snapshot's control state drop their fields (`NetConfig.ProtocolVersion` 6, `Replay.Version` 3). Three calls along the way:

- **The roll is kept within what the rudder can coordinate.** With no pedal the rudder alone makes the yaw a roll at angle of attack needs, and in full-pull roll reversals at 100 and 170 m/s it was pinned at its limit while sideslip reached 11.4° and 10.1° (the issue asks for under 2°). The old inertia-coupling limit counted only the twist of rolling while pitching; it now also counts the yaw rate itself against the jet's yaw damping, eases the pull first (down to 30%, `MinRollPull`) and then the roll, and lets a roll speed up only with the rudder left over from that steady load, but slow down with the whole share (otherwise a bot's roll could not be stopped and overshot by 50°).
- **The rudder is a third bigger** (`RudderPower` 0.12, was 0.09). With the old rudder the limit above held sideslip under 2° but cut slow pulled rolls by a third (100 m/s pulling 0.3: 75 to 86° in a second, was 118 to 139°), which put a slow bot's nose 25° low in a turn-in and a rolled-over dive over the hills into the ground. A jet whose computer now does all the yawing needs the fin for it; with it, the same rolls turn 133 to 144° with under 1° of sideslip.
- **Bots aim the last degree with a small bank** (`Autopilot.FineAimTime` 0.5 s, `FineAimBank` 30°), not a rudder: close to the nose the "wings level" target becomes a bank toward the sideways error that turns it out in about half a second. Over 1,200 `duel` matches gun hits in the 8 s after the first merge fell 7.9% from the normal start and 8.1% from a neutral pass (without the bank: 12% and 15%), inside the issue's 10%.

**Why.** The owner wants flying simpler; a coordinated-only stick is how most arcade-sim hybrids fly. Losing deliberate sideslip also loses slipping to bleed speed, which #116 gives to the pull.

**Alternatives.** Keeping the old limits and accepting 10° of sideslip in hard reversals (fails the issue's 2°, and the jet visibly skids); slowing rolls with the old rudder (cost a third of the slow roll rate and bot safety); a bot-only rudder for fine aim (the issue rules it out: bots fly the player's stick); narrowing the autopilot's roll-toward-target zone to 0.75 to 3° (helped gun hits a little more but broke the lead-aiming tests).

## 2026-12-10: Over-pulling bleeds speed: the wing loses its suction and the burner its ram air; the keyboard pulls to the buffet; bots still pull to the limit

**Decision (owner's call 2026-12-09, #116; implementation calls by the agent).** Two physics changes, both in `FlightBody` with their numbers in `Airframe` and the F1 Flight jet page:

- **Suction loss.** Drag due to lift blends from `InducedDrag` CL² to the flat plate's CL tan(alpha) with a smoothstep from 12° to 22° of alpha (`SuctionLossStart`, `SuctionLossFull`), the issue's prototype values: they met every band, and the start sits just under the alpha of the best sustained turn (about 14°), so the drag rise starts where turning harder stops paying.
- **Thrust grows with Mach, mostly the burner's.** The prototype's single share (0.7 at Mach 0, all of it at Mach 0.9, rising linearly) left the jet 74% of its sustained rate after 20 s on the limiter (the band is 70%), cost 8% of cruise speed, and its kink at full thrust pinned every jet's best sustained turn to the kink's speed. Lowering the share far enough for the band took dry power with it, and slow fights over the hills then ended with fuelled jets mushing into slopes on dry power (three in a `-- 50` run). So the dry thrust and what the burner adds have separate shares standing still (`StaticDryShare` 0.7, `StaticBurnerShare` 0), both rising fastest at first and reaching all of it at Mach 0.75 (`RamMach`; quadratic, no kink). An afterburner gains far more from ram pressure than the dry engine, so this is also closer to a real engine. On full burner the jet has 64% of its thrust at 70 m/s, 75% at 100, 89% at 150; at and above Mach 0.75 everything is as before (top speed unchanged).
- **Fuel follows the throttle, not the thrust** (as before; #114 decides that separately). A slow jet on the burner burns the full burner flow for less thrust.
- **The buffet starts with the drag rise** (`FlightBody.BuffetAt`: 0 at `SuctionLossStart`, 1 at the alpha limit; the HUD's LIMIT shows past 60%). Before it started at 65% of the alpha limit (15.6°), unrelated to drag. The speed tape's best-turn mark stays at the corner speed; no mark for the best sustained speed, which the sim does not compute cheaply (it depends on thrust, weight and height and is found by a search).
- **Keyboard: the pull key stops at the buffet; Ctrl pulls to the limit.** A key is all or nothing, so W/S could only over-pull. Now the pull key asks for the g that puts the wing at the buffet onset at the present speed (`FlightBody.BuffetStick`, computed each frame in the game layer, so the network and replays still carry a plain stick value), never past the g limit; above about 240 m/s that is the full 9 g. Holding Ctrl with it pulls to the alpha limit: over-pulling is a deliberate act, which is the decision the owner wants. Pushing is unchanged, and so is the gamepad stick. Considered: a slow ramp while the key is held (a pilot can't tell where on the ramp they are, and the ramp's top is still the over-pull); a second key for "half pull" (the half is a g, not an alpha, so slow it still over-pulls).

**Measured** (harness `jets` turn section, `Jets.MeasureTurns`, pinned in `TurnPerformanceTests`; 4,000 m, start fuel, full burner): best turn 29.3°/s (29.7); bleed through the corner 41 kt/s (25); 20 s on the limiter 12.2°/s at 71 m/s and still falling, 68% of the best sustained 17.9°/s at 180 m/s (1.07 times the corner; before, full stick settled at 20.4°/s, 113%); from 199 m/s full stick 227 / 376 / 558° in 10 / 20 / 40 s against 187 / 366 / 725° holding 180 m/s; top speed 405 / 313 m/s, cruise 194 m/s (195). Every band of the issue's criteria 1 to 6 is met.

**Bots: no energy rule by default** (`BotStyle.Energy` became `BotStyle.Pull`, `PullRule`, in #125; see that entry). `BotStyle.Energy` with `SimConfig.BotPullDepth` caps a tactics bot's pull, with no shot near and the other nose not coming round, at the lift of an alpha between the buffet onset (0) and the alpha limit (1). It is in, at 1 (off). Measured in the harness's turning fights from a neutral pass (200 a pairing, against the same bot with the rule off, `Full v Limit` and `Guns v Guns limit` in `-- N`): at the onset 32 to 41% and 38 to 42% of decided fights, applied only below 0.7 to 1.15 times the corner speed 36 to 41%; halfway to the limit 41 to 47%; never over 50, against the issue's bar of 55%. The fights are decided early (about 45 s on average, most kills in the first turning fight, 30 s after the pass), and the race above says over-pulling is ahead for the first 20 s: the bot that eases gives the angles away before the bleed is paid for. So the physics alone does not yet make easing win in bot fights; the follow-up is a proposal, not this PR. The classic bot, which caps its pull at 5 g when slow, got better at the first turning fight against the tactics bot (`duel`, neutral pass: its kills there 110 → 241 of 1,600), which suggests a rule keyed to the fight's phase (pull for the first turn, ease once the bleed has started) rather than to the shot alone.

**Not reached.** Timeouts and empty tanks in guns-only mirrors rose a little (the jets fight slower): the guns mirror test allows one of its 12 seeds to circle to an empty tank. Fuelled crashes: none in `-- 20`; one in `plans 50` at 2v2 (none before), a slow jet at the alpha limit nose up over the hills on dry power at 47 m/s (the #71 pattern, which the lower slow thrust makes a little likelier); in `jets 200 1` crashes are about as many as before (normal start 16 → 21, neutral pass 25 → 16, counting each jet's), and timeouts from the normal start rose (34 → 62, mostly the Cruiser and DeltaRoll).

**Alternatives.** The prototype's single thrust share (fails the limiter band unless dry power loses too much); raising wing loading or lowering the g limit (changes the jet everywhere, and #63 found neither moves the 1v1); a flight-computer limiter that protects energy (the owner wants it to be the pilot's call); more drag than the flat plate (not physical).

## 2026-12-10: BFM situations in the harness and pull rules for the bots; the full pull still wins everywhere, so bots keep pulling to the limit

**Decision (owner's ask on #125; implementation calls by the agent).** Measure before changing the fight: the harness gets a `situations` mode (`tools/BalanceHarness/Situations.cs`) and the bots a pull rule (`BotStyle.Pull`, `PullRule`, replacing `BotStyle.Energy`). The default stays `PullRule.Limit`, so every bot flies exactly as before (`-- 20` before and after: every row the same but the renamed proof rows). This does not meet #125's criteria 2 and 3; the issue stays open.

- **Three rules, the same bot otherwise.** `Limit` sells out every turn (the bot as it was). `Manage` never sells out: once under `BotManageSpeed` (1.07) times the corner speed, about the best sustained speed, it pulls no deeper than `EnergyAlpha` (`BotPullDepth` of the way from the buffet onset to the alpha limit, now 0: the onset) on full burner; faster, it fights as any bot (speed above the sustained one only widens the circle). `Situational` sells out when a shot is in reach (`BotBrain.SellOut`: our nose onto the lead, or theirs onto us, inside `BotSellOutTime` 4 s at the turn rate the limit gives now, less the sightline's swing, inside `BotSellOutRange` 2,500 m) and manages otherwise. Every rule tracks a gun solution already inside `BotNearShot` (10°, 1,100 m) at whatever g it takes, and none drops the nose for speed with a shot near or the other nose coming round (`Remerge`): measured, a managing bot that dropped its nose there lost the race to point at every re-merge (the #54 finding again).
- **The situations** (symmetric 1v1s, abeam on opposite headings, full loadout, each writeup in the harness output): a tight pass (300-700 m, near the corner: BFM says pull), a wide pass (3-4 km, fast: manage), a slow wide pass (2-3 km, near the corner: manage), a low wide pass (the same at 900-1,300 m, where a bot cannot dive for speed: manage), then the neutral pass and the normal start for the mixed set.

**Measured** (`situations 200`; row's share of decided fights):

| situation | BFM says | Pull v Manage | Situational v Pull | Situational v Manage | secs |
|---|---|---:|---:|---:|---:|
| Tight pass | pull | 95% | 11% | 93% | 77 |
| Wide pass | manage | 89% | 21% | 86% | 75 |
| Slow wide pass | manage | 86% | 16% | 90% | 71 |
| Low wide pass | manage | 84% | 35% | 81% | 52 |
| Neutral pass | - | 90% | 13% | 91% | 78 |
| Normal start | - | 87% | 18% | 79% | 130 |

Mixed set: the situational bot wins 19% against always-pull and 87% against always-manage. Guns only (`SITGUNS=1`, 100 a pairing) the same: Pull v Manage 85 to 97%. Mirrors (`SITMIRROR=1`) sit at 35 to 67% at 100 a pairing, so differences under about 15 points at that size are noise.

**What the numbers say.** The critics' explanation on #125 (fights end before easing pays back, about 20 s) is not the mechanism here: these fights last 50 to 80 s and the manager still loses. The level race of #116 does not carry into a bot fight. A jet that sold out sits at 110-150 m/s, not at the race's 71: it drops the nose and unloads in pulses, buying speed with height, and at 120 m/s the alpha limit still turns about 22°/s, more than the best sustained 17.9°/s at 180 m/s, while the managed jet at the buffet onset turns 14-16°/s and, slow on the burner (little ram thrust), wins its speed back only slowly. The jet that gets its nose round first in the first few seconds then holds that lead with a turn rate the manager cannot beat, and kills from the tail. Every lever tried moved the always-manage bot toward the always-pull bot only by managing less: the more a rule eases, the worse it does.

**Levers tried** (`situations 100`, Pull v Manage in the tight / wide / slow wide / low wide passes; base 94 / 88 / 90 / 85%): burner thrust 180 kN 96 / 78 / 85 / 94; suction loss 10-15° 97 / 88 / 94 / 90; alpha limit 17° 95 / 92 / 91 / 90; turning drag 0.32 100 / 89 / 97 / 83; managed pull halfway to the limit 96 / 86 / 89 / 69; managed speed 0.9 times the corner 95 / 90 / 88 / 84; the situational bot selling out within 15 s inside 4 km is level with always-pull (about 50%), because it nearly always sells out. An energy-advantage rule (a jet 600 m of energy height up fights like a slashing jet: one pass, zoom, come back) gained 5 to 10 points; not kept.

**Why ship it.** The situations and the rules are the measuring stick #125's criteria need, whichever fix comes next; switching a bot to a rule that loses 85 to 95% would make every bot worse. Follow-ups are proposals: an energy fighter that uses its height and speed instead of joining the slow jet's rate fight, and a look at the physics of the slow end of the envelope (the alpha limit's turn rate at 0.7 times the corner against the best sustained rate, and how fast a slow jet on the burner gets its speed back).

**Alternatives.** Turning a rule on by default anyway (it loses every situation); tuning the physics until the managed bot wins (none of the levers above came close, and a change big enough would move the jet everywhere: the owner's call with numbers, not a guess); asymmetric situations (an offensive jet against a defensive one) instead of symmetric ones (they answer whether the offender should sell out, not which strategy wins; a follow-up if the symmetric ones ever split).

## 2026-12-10: Friends install from a Setup.exe on GitHub Releases

**Decision (owner's ask; implementation calls by the agent).** Releases are an Inno Setup installer, `AllTheCircles-Setup-<version>.exe`, attached to a GitHub Release tagged `v<version>` and cut on the owner's PC by `tools/Release.ps1`. This supersedes #101's plan of a zip with no release.

- **Inno Setup** over NSIS or a zip: one small declarative script (`tools/installer/AllTheCircles.iss`), free, a winget install, and it gives shortcuts, an uninstaller and in-place upgrades (a fixed AppId) with no code. It is a build tool on the owner's PC only, not a game dependency.
- **The version comes from the git tag.** `Directory.Build.targets` reads `git describe --exact-match` and stamps `0.1.0+<commit>` into the assembly; `Release.ps1` tags before exporting and removes the tag if anything fails before publishing. No version number to keep in sync in a file. Untagged builds say "dev".
- **Admin install with a firewall rule** for the game's program and UDP only, on every profile (Windows often files a home network as Public, which would hide the host). "Install for me only" works without admin and skips the rule.
- **A smoke test gates the release**: the exported game hosts a match headless with a bot in its seat and must print its version and reach the match.
- **Not code-signed**: SmartScreen's "Run anyway" is accepted for friends. No icon yet (no art assets), so the export skips rcedit.
- **The installed game's desktop shortcut is "All the Circles"**; the owner's from-source launcher became "All the Circles (latest main)" so the two do not overwrite each other.

**Alternatives.** A zip (no shortcuts or uninstaller, and friends unzip over old builds); a cloud build (needs the Godot templates and Inno Setup in the cloud, and Windows for Inno); itch.io (another account; GitHub already hosts the repo, and the repo is public).

## 2026-12-10: The host opens its port by UPnP, after asking, with a short lease

**Decision (owner's call 2026-12-10, #102; implementation calls by the agent).** Hosting asks once in the lobby whether to open UDP `Port` (47800) on the router; yes maps that one port over UPnP while hosting, with a 10-minute lease renewed at half, and removes it when the host leaves the lobby or quits (quit waits at most 1 s, only when a mapping is held). "Always open it" stores the yes. The calls:

- **Godot's built-in `Upnp` (miniupnpc), not our own SSDP and SOAP.** No protocol code, no package; it is tested against real routers. The engine-free part (`sim/net/PortMap.cs`: the sequence, states, lobby text and the ordered thread) is tested against a fake router.
- **One mapper thread for the life of the game, commands in order**, so "Stop hosting" then "Host" always removes the old mapping before adding the new one (the debate on #102 found the race), and a late result never labels a newer lobby.
- **Only the one port: no fallback to 47801 and up.** The owner asked for 47800 only; a conflict is reported, not worked around.
- **A router miniupnpc calls "disconnected" is used anyway when its internet side is merely private or hidden**, and reported as double NAT. On the owner's PC the TP-Link Deco X60 (192.168.68.1) sits behind the provider's router (192.168.0.1): miniupnpd on it hides its private WAN address, miniupnpc marks it disconnected, and Godot then refuses every call on it, though the router maps fine. `game/UpnpGateway.cs` reads the router's description (only from a private address, 64 KB at most, no DTDs) for the WAN connection's control URL and fills in what miniupnpc would have. Measured on that router: the mapping appeared with a 600 s lease and was gone after quit; the lobby says to forward the port on the outer router too.
- **The 100.64/10 shared range is its own state**, because no forward helps there, unlike a second home router.

**Why.** The hand-made port forward is the step most likely to stop an internet match; most home routers open a port for a program that asks. Asking first, one port, and a short lease keep it the host's choice and limit what a crash leaves behind.

**Alternatives.** Opening silently on every host (the owner wanted to be asked); a permanent mapping (left open after a crash); NAT-PMP/PCP (Godot has none; most routers that speak it also speak UPnP); STUN with join codes and hole punching (a likely follow-up, needs no box but more code); a relay (needs a server).

## 2026-12-10: The update notice asks GitHub with HttpClient, and the host's refusal carries the link

**Decision (agent, issue #127).** An installed release makes one GET of `api.github.com/.../releases/latest` at start with `System.Net.Http.HttpClient` on a background task (5 s timeout, 1 MB cap, every failure silent) and hands the result to the main thread with `CallDeferred`. What to ask and what to show is `sim/UpdateCheck.cs`, engine-free: only `vX.Y.Z` tags count, and the menu line holds the constant text, three parsed integers and the constant releases URL; a click opens that constant, never a URL from the answer. The host's "newer version" refusal now ends with the same link. Screenshot (`--shot`) runs are treated as `--quit` runs and never ask.

**Why.** `HttpClient` needs no node in the scene tree, is async, and keeps the decision logic testable in SimTests; Godot's `HttpRequest` would tie the check to a node and the engine. The refusal is written by the host and only displayed by the client, so putting the link there reaches friends on old builds today, which a client-side change cannot; the reject's format is unchanged (a string up to 255 bytes) and the link fits.

**Alternatives.** Godot's `HttpRequest` node (engine-bound, untestable headless). Checking periodically (the issue asks for one check per start). Showing the release's name or URL from the answer (text from the network on screen; rejected).

## 2026-12-10: Online play is same-build only, strictly

**Decision (owner, Mike, on #128; built by agent).** The host refuses a friend on any other build, even at the same protocol number. A build is the release version plus the commit; uncommitted changes ("-dirty") are another build too, either way round. There is no warn-and-admit path and no host override. The side that is behind is told to update, with a button to the releases page; when the host is behind, the friend reads "the host is on an older build" and the host's lobby gets the update button.

- **Who is behind** (agent): two different releases compare by version; otherwise the commit's time decides, stamped into every build by `Directory.Build.targets` (`git rev-list --timestamp`; until 0.9.0 `git log -1 --format=%ct`, which stamped no time on Windows, where cmd drops the percent sign; as `AssemblyMetadata` "AtcCommitTime") and carried in the handshake. Squash merges on `main` give later commits later times, which is what friends on `Play.ps1` run. Without times (a build made without git) nobody can tell, and both are told whoever is behind updates; the friend still gets the button.
- **Wire** (agent): protocol 7 freezes the start of the hello (protocol, build), the Reject (reason, host build) and the LAN reply (protocol, build, host name) for every later version, so refusals can name builds across protocol bumps. The Reject's own reason stays under 120 characters so older clients show it whole; a protocol-7 client writes its fuller message itself from the host's build.
- **One host notice per refused friend** (agent): a refused client repeats its hello four times a second until it hears back; the host keys its "Refused" line by seat key, else name and build.

**Why.** The client predicts its own jet with its own flight code; a build a commit apart flies differently and the play-test would report it as netcode. The debate's revised proposal (warn on dirty builds) was rejected for no consensus; the owner reopened it stricter: "Different builds can't play together."

**Alternatives.** Warning instead of refusing for dirty or unknown builds (the debate's version): the owner chose strict. Hashing the code or the tuning: out of scope. Ordering dev builds by commit graph: needs git at run time; the commit time travels in four bytes.

## 2026-12-10: Energy edge: a jet handed an energy edge spends it before the first pass; the energy fighter is not kept (#133)

**Decision (#133's ending b, "the bot cannot use it"; calls by the agent).** The harness gets one more start, Energy edge, and a count of the energy-fighter windows; no bot behaviour changes. `-- 20` before and after: no differences. `situations 200`: the six existing starts and the mixed set are unchanged to the fight, with 0 fuelled crashes and 0 timeouts.

- **The start** (`Situations.EnergyEdge`, should: energy): the wide pass's geometry (abeam 3-4 km, opposite headings) at one height, 3,500-6,000 m, the row's jet at 230-260 m/s and the other at 110-130 m/s, about 1,800-2,800 m of energy height apart. The row is always the fast jet (on team 1 on even seeds, where `Play` puts the row) and flies Pull, Manage and Situational against a slow always-pull jet. It is not in the mixed set; the existing rows and `--json` keys are as they were. `SITMIRROR=1` flies fast Pull v slow Pull on seeds 1-200 and 201-400.
- **The windows** (every fight, not only traced ones): the managing jet (the fast jet in Energy edge) at least 300 / 600 / 1,000 m of energy height (height plus v²/2g) above the other while the other nose is more than 90° off it and neither lead is inside `BotNearShot` within 1,100 m. `SITTRACE` now prints each jet's energy height and whether it is running out (EXT).

**Measured** (`situations 200`; row's share of decided fights). Energy edge: fast Pull 57% (113/87), fast Manage 19%, fast Situational 26%; 60 s; kills facing / beam / tail 288 / 154 / 157. Mirror: 57% and 57% on the two seed sets (at 100 a pairing, 58% and 55%). Guns only: 55%, 23%, 26%. The baseline was under 70%, so the behaviour was written and swept.

Windows, share of fights that reach it and mean seconds in it per fight that does:

| start | pair | >= 300 m | >= 600 m | >= 1,000 m |
|---|---|---:|---:|---:|
| Wide pass | Manage v Pull | 55%, 3.5 s | 32%, 3.8 s | 10%, 4.8 s |
| Wide pass | Situational v Pull | 54%, 2.4 s | 22%, 3.0 s | 7%, 5.6 s |
| Slow wide pass | Manage v Pull | 63%, 2.4 s | 39%, 1.9 s | 8%, 2.9 s |
| Slow wide pass | Situational v Pull | 52%, 1.6 s | 10%, 1.3 s | 0% |
| Low wide pass | Manage v Pull | 49%, 3.6 s | 23%, 3.4 s | 7%, 5.3 s |
| Low wide pass | Situational v Pull | 34%, 2.3 s | 5%, 5.2 s | 2%, 5.3 s |
| Energy edge | fast Pull v slow Pull | 100%, 1.9 s | 100%, 0.8 s | 100%, 0.6 s |
| Energy edge | fast Manage v slow Pull | 100%, 2.5 s | 100%, 1.6 s | 100%, 0.8 s |
| Energy edge | fast Situational v slow Pull | 100%, 2.4 s | 100%, 1.3 s | 100%, 0.8 s |

In the symmetric starts the trigger exists in a third to two thirds of fights at 300 m but for 2 to 4 s, and at 1,000 m in under a tenth. In Energy edge every fight has it, for under a second at 1,000 m.

**The behaviour tried** (`PullRule.Situational` only, two tunables: the margin in energy height and the zoom's climb share). Trigger: the margin over the other jet, no shot near, the other nose not coming round (`Remerge`) and more than `BotSlashAngle` off us. Action: the slash run (burner, the other jet 120° off the nose, the tally kept), climbing at the climb share; it ends on a shot, their nose inside the angle, or our speed under `BotManageSpeed` times the corner. The traces showed the zoom almost never fired: on the way to the first pass the fast jet throttled back toward the corner speed (`speed = best * 1.05`), so a second version also kept its speed while the edge was over the margin. Fast Situational v slow Pull in Energy edge, and Situational v Pull over the mixed set:

| margin | climb | zoom only | + keep the speed | mixed set (zoom only / + speed) |
|---:|---:|---:|---:|---:|
| 300 m | 0.3 | 25% | 29% | 18% / 17% |
| 300 m | 0.6 | 25% | 30% | 19% / 18% |
| 300 m | 1.2 | 26% | 31% | 20% / 18% |
| 600 m | 0.3 | 25% | 30% | 19% / 18% |
| 600 m | 0.6 | 25% | 30% | 19% / 18% |
| 600 m | 1.2 | 26% | 31% | 19% / 18% |
| 1,000 m | 0.3 | 26% | 35% | 19% / 20% |
| 1,000 m | 0.6 | 25% | 35% | 19% / 19% |
| 1,000 m | 1.2 | 26% | 35% | 19% / 19% |

Base 26% and 19%. `Pull v Manage` was unchanged in every start in every setting (`Limit` and `Manage` untouched). The best, 35%, is 20 points short of the 55% (a) asks for and 22 under fast Pull. Guns only at the best setting: 28% (kills facing / beam / tail 309 / 138 / 144), so missiles up the zoom are not what limits it.

**What stops it** (traces, seeds 1-5). The fast jet throws the edge away before the first pass. From the abeam start it throttles back toward the corner speed, then pulls 8-9 g at 220-230 m/s to point at the slow jet, which turns to meet it at its own corner, nose low on the burner, and gains speed. Between about 6 and 10 s the fast jet's energy height falls by 1,000-1,500 m; kept-speed or not, at the merge it is 200-600 m up, and the window (their nose more than 90° off) opens for a second or two after the pass, under the margin. From there it is the slow fight #125 measured, where the jet at the alpha limit wins. A zoom from the edge never gets a chance to be tried: the edge does not survive the turn to the first pass.

**Why not keep it.** Ending (b): the best of the 9 settings falls short of (a). The behaviour code is left out (the PR's description has the diff). What #125 lacks is not a way to cash an edge at the merge but a way to arrive at the merge with one: a lead turn into the vertical or an oblique turn on the way in, rather than a level 9 g pull to point, is the next proposal if any.

**Alternatives.** Changing the start's speeds to move the baseline, or tuning past the 9 settings (both outside #133). Shipping the 35% setting anyway (it does not beat the fast always-pull jet, so it would be a worse bot handed an edge).

## 2026-12-10: One master caution instead of the "tracked" buzz and the missile warble

**Decision (owner).** The headset's defensive sounds are now a single master caution: a short phrase of alternating notes, repeated while an enemy heat-seeker the jet has seen is homing on it (`Aircraft.Threat`), and silent when that missile is beaten or gone. The "tracked" buzz (an enemy seeker holding you before launch) and the launch warble that sped up with the seconds to impact are gone. The sound is the owner's pick from five rendered takes in the style of a fighter's missile warning: a low, buzzy warble between 900 and 1,250 Hz, about 13 note changes a second.

**Why.** The owner's ear: one clear alarm for "fox 2 coming at you" reads better than two warning families and a countdown in the sound. It also fits the physics: heat-seekers give no real lock warning (the tracked buzz was already marked as a stand-in), and with automatic flares the pilot no longer needs the sound to time the flare window. The HUD's MISSILE countdown and the map's warning stay.

**Alternatives.** Keeping the tracked buzz under the caution (the owner asked for one sound); a caution that speeds up as the missile closes (that is the countdown he dropped); a caution that stops after a few rounds (left as the `Repeats` field, default 0: until the missile is gone). `Aircraft.Tracked` stays in the sim, which still computes it, in case the HUD wants it later.

## 2026-12-11: The game always opens fullscreen

**Decision (owner).** The game starts fullscreen (`window/size/mode=3` in `project.godot`), from the editor, `tools/Play.ps1`, the desktop shortcut and the installed release alike.

**Why.** The owner asked for it: a dogfight wants the whole screen, and a 1600x900 window on a bigger monitor left the desktop showing around it. The UI already stretches to any size (`canvas_items`, `expand`).

**Alternatives.** Exclusive fullscreen (mode 4): slower alt-tab and a display mode change on some monitors, for little gain on Windows. A fullscreen toggle in the menu: not asked for. For two copies on one PC, Godot's built-in `--windowed` switch still gives a window, so no game code was needed.

## 2026-12-11: Debrief samples 10 times a second; a burst is fire less than 0.25 s apart

**Decision (agent, #136).**
- **Sample rate.** The debrief keeps each jet every 6 ticks (10 Hz), plus the tick it went down and the last tick; missiles every 6 ticks plus their first and last tick in the air. At about 48 bytes a sample that is 29 KB per jet per minute, under 2 MB (1.8 MB) for an 8-minute 4v4. Between samples the viewer gets a lerp of position and numbers and a slerp of attitude: at 250 m/s a jet moves 25 m between samples, and a 9 g turn turns it about 20° in that time, which a straight line between samples draws close enough for a debrief. Exact samples at the tick of death and at the end keep the kill and the match's last picture exact.
- **Bursts.** A burst is a run of ticks in which the jet fired rounds (`Aircraft.RoundsFired` went up, so an overheated gun with the trigger held is not firing) with no gap longer than 15 ticks (0.25 s). Bots pulse the trigger a few ticks at a time while tracking, and a person taps it; both read as one burst at that gap. A gun hit counts to its shooter's latest burst: rounds still in the air when the next burst starts are credited to the new one, which is rare at a 2 s round life and a 0.25 s gap. A burst names the jet it hit most.
- **Built on playback, no new hooks.** `Replay.Play` takes optional callbacks (the world as built, then after each tick with its events still there); nothing in `World` changed (`BalanceHarness -- 20 --compare`: no differences).
- **Same build only.** `Debrief.Build` refuses a recording whose commit is not this build's, as online play does (#128), with the reason; the harness's `replay <file>` still plays one with a warning, for diagnosing.

**Alternatives.** Keeping every tick (60 Hz): 6 times the memory for no visible gain. Recording the debrief while the match is flown instead of from the replay: two code paths, and an online client could not build it from the host's replay. Grouping by the trigger input: counts held-but-overheated time as firing.


## 2026-12-11: The debrief viewer's paths, cameras and start (#137)

**Decision (agent, issue #137).** Flight paths show the last 20 s of match time, fading with age, rather than the whole match: at 8x the screen holds the last few seconds of real time, and a 4v4's full tracks turn into a tangle. Jets and paths are drawn larger with distance (a jet at least 0.4% of its range, a path 0.4%) so the top-down view and a far free camera still show them; the follow camera's own jet stays life-size. The follow camera holds the horizon level and sits behind the jet's heading, not its attitude: a debrief is for seeing the geometry, and a camera that rolls with the jet hides it. The viewer opens on the follow camera at real time, on the player's jet (offline jet 0; the host's own slot). A file recorded with other shared dev-menu values is built with its own values (as the harness does) and the menu's are put back once the build is done, rather than refused: the owner tunes between matches and still wants to see the last one. The build runs on a worker thread while the menu or results screen is idle; nothing else ticks a world then. The Over screen's key is D (D is roll in flight, but only a fresh press counts, and the match is over).

**Why.** What the debrief is for (#131): seeing what happened from any angle, quickly. Each choice is the simplest that does that; the 20 s window and the scale factors are constants in `DebriefPlayer`/`DebriefScreen` for play-test feedback to move.

**Alternatives.** Whole-match paths (unreadable in 4v4); the in-game chase camera for follow (rolls with the jet, needs a `FlightBody` the debrief doesn't have); refusing a file made with other tuning (the harness already shows putting its own in place works).

## 2026-12-11: The debrief's markers, animations, graphs and log (#138)

**Decision (agent, issue #138).** Every event the model has gets a marker, the match's end included, so the timeline and the log are the model's event list one for one (the smoke test checks the count). Clicking a marker or a log line seeks 1 s before the event, not onto it, so its animation plays from the start, and switches to following its jet (the shooter, else the jet it happened to). Animations last as long as they need to be seen at 1x and no longer: a burst's tracers while it fires plus 0.3 s, flashes 1.5-2 s, flares 3 s; a kill's X stays to the end, since where each jet went down is the debrief's main picture. Tracers are drawn along the shooter's nose (the model keeps no rounds; the burst's rounds and hits are in its log line). The graphs show the followed jet (the same jet the follow camera has, so one choice drives both) and are sampled at 300 columns over the whole match, not a scrolling window: the point is seeing the whole fight's energy at once. The second jet is compared on the energy graph only, on a shared scale, because energy is what #125 asks about; speed and height would crowd four small graphs. Speed reads in knots like the in-flight HUD, the rest in metres and g. The log follows the playhead while playing and scrolls freely when paused. A scripted two-jet head-on is the mid-air test, through a public `Debrief.Recorder` (the builder `Debrief.Build` already used), because no seeded match has a mid-air.

**Why.** #131's criteria 3-5: who shot, who bled their energy, and when, readable at a glance and one click from the moment it happened.

**Alternatives.** Seeking exactly onto the event (its animation would already be half over at 8x); a graph window around the playhead (hides the trend); comparing every quantity for two jets (crowded); finding a seed with a mid-air (slow to find, breaks when tuning moves).

## 2026-12-11: Energy edge, the entry: the fast jet can carry its edge to the first pass, and still loses (#145)

**Decision (#145's ending b, "it arrives with the edge and still loses"; calls by the agent).** The harness keeps the measurement: one definition of the first pass (`sim/FirstPass.cs`) and, for Energy edge, each jet's energy height at the start, at the first pass and 5 s after it, the share of first passes by range and the mean range at the pass (console and `--json` section `situations-pass`). The entry was written in `PullRule.Situational` and swept; the best of the 9 settings reached 29% (33% with #140's zoom after the pass) against the 55% that ending (a) asks for, so the behaviour is left out (the PR's description has the diff). `-- 20` before and after: no differences. `situations 200`: all 32 existing rows unchanged, 3 new rows.

- **The first pass**: the first time the 3-D range stops closing (by the sign of the closing speed) after it has been closing by more than 1 m/s, at any range; or the first shot by either jet (gun fire, a missile launch, either lead inside `BotNearShot` within 1,100 m); else 30 s after the start. The 5 s after it are sampled at the last tick both jets were alive, if one dies sooner.
- **The entry tried** (agent's reading where the issue was loose): armed on the first fight tick after a tick out of the fight, or a change of target, if 1,000 m (`BotEnergyMargin`) of energy height up; held until the first pass, a shot or a run out (`_extendUntil`), without re-checking the margin; while on, after the throttle-back, the slow cap, the height bank and `Tactics`: burner, the pull capped at `BotEntryG`, the aim `BotEntryClimb` above the line of sight. The issue's `speed = Math.Max(speed, me.Speed)` was replaced by full power (`speed = 1000`, as the run out and the managed turn ask): `HoldSpeed` is a proportional throttle with a 0.25 bias, so asking for the present speed set the throttle to a quarter, not the held throttle and burner the trace check asks for.

**Measured** (`situations 200`). Before (no entry): the fast Situational jet starts 2,326 m of energy height up (7,836 m against 5,510 m), is 939 m up at the first pass and 492 m 5 s later; every first pass is a shot (in practice a missile launch), at 1,406 m on average. Fast Pull and fast Manage are the same within 90 m. The sweep, fast Situational v slow Pull in Energy edge (base 26%), Situational v Pull over the mixed set (base 19%), the energy-height difference at the first pass and 5 s after it, and the share of first passes by range; the entry alone, then with #140's zoom brought back (item 4: the edge at the pass was at least half the start's at every setting):

| `BotEntryG` | `BotEntryClimb` | entry: Energy edge | mixed | edge at the pass / +5 s | by range | + zoom: Energy edge | mixed | edge at the pass / +5 s |
|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 4 g | 15° | 26% | 19% | 2,359 / 1,155 m | 0% | 23% | 19% | 2,360 / 1,418 m |
| 4 g | 30° | 29% | 19% | 2,395 / 1,200 m | 6% | 22% | 19% | 2,395 / 1,490 m |
| 4 g | 45° | 24% | 20% | 2,377 / 1,202 m | 7% | 24% | 20% | 2,377 / 1,441 m |
| 5.5 g | 15° | 26% | 19% | 2,243 / 1,098 m | 0% | 26% | 19% | 2,246 / 1,392 m |
| 5.5 g | 30° | 25% | 19% | 2,288 / 1,071 m | 8% | 25% | 19% | 2,288 / 1,469 m |
| 5.5 g | 45° | 23% | 19% | 2,310 / 1,176 m | 13% | 28% | 20% | 2,310 / 1,365 m |
| 7 g | 15° | 27% | 19% | 2,088 / 1,031 m | 0% | 21% | 19% | 2,094 / 1,270 m |
| 7 g | 30° | 27% | 20% | 2,185 / 989 m | 10% | 22% | 20% | 2,185 / 1,405 m |
| 7 g | 45° | 29% | 20% | 2,226 / 1,177 m | 16% | 33% | 20% | 2,226 / 1,346 m |

The mean range at the first pass went from 1,406 m to 2,300-2,560 m: the entry still ends on a shot, earlier. `Pull v Manage` was 95 / 89 / 86 / 84 / 90 / 87% in the six existing starts at every setting. 0 fuelled crashes in every setting but one (entry alone, 5.5 g 15°: 1). Timeouts, none before: the entry alone 0 in six settings and 1 to 2 in three (Neutral pass, Normal start); with the zoom 2 to 4 in every setting (#140's diff also changes the tally when the zoom never fires: 25% and 1 timeout with the margin out of reach). Guns only (`SITGUNS=1`): base 26% (edge 699 m at the pass, 387 m 5 s later); entry 4 g 30°: 6% (3,101 / 2,133 m, 11% by range); entry 7 g 45° with the zoom: 12% (2,499 / 1,826 m, 42% by range).

**What happens** (traces, seeds 1-3, 7 g 45° with the zoom; the slow jet won all three). The fight starts once the jets see each other, 5 to 7 s in, with the fast jet sinking from the turn it made before that. On the entry it holds the burner (throttle 1.0, power 2.0) and climbs: in seed 1 it reaches the pass (by range, at 1,040 m) 1,030 m above the slow jet with 9,316 m of energy height against 6,212 m. The zoom does not fire (the slow jet's nose is never more than 90° off it); the fast jet turns straight back in at 8-8.6 g on a throttle of 0.3 (#140's keep-the-speed line asks `HoldSpeed` for the present speed, which is a quarter throttle), and by 8 s after the pass its edge is down from 3,100 m to 800 m: the same spend as before, a pass later. The slow jet, at its corner on the burner, wins the turning fight that follows. In seed 3 the slow jet fires its missile at 3 km before the fast jet's fight has started, and the defence spends the edge.

**Which case.** The fast jet's own loss to the first pass fell from 1,540 m to 250-570 m, and the slow jet does not gain (it loses about 300 m): the edge arrives, at or above its starting size, and with the gun only it is still 1,800-2,100 m 5 s after the pass. It still loses, worse with the gun only. By #145's test that is the second case, "it arrives with the edge and still loses", and the slow end of the envelope is the lever left: physics, the owner's call (#134 was rejected). The traces add one thing the issue did not ask: after the pass the fast jet spends the edge the way it used to before it, turning back in level at 8 g on a quarter throttle, so a bot that does something else with the edge after the pass (a zoom that fires with their nose on it, or a turn back in the vertical) has not been tried either.

**Alternatives.** Keeping the 33% setting (below the fast always-pull jet's 57%: a worse bot). Tuning past the 9 settings, or changing the start (both outside #145). Ending the entry on missile launches only from the fast jet (the definition of the first pass is fixed by the issue).

## 2026-12-11: The debrief online fetches the host's replay, pulled in chunks (#139)

**Decision.** A friend's debrief is built from the host's recording, which the friend's game fetches when its player picks Debrief. The client pulls: it asks for numbered 1,024-byte chunks (up to 32 in flight, asked again 0.6 s after a chunk that hasn't come), and every chunk carries the file's size and FNV-1a hash, so the first one says what is coming and the whole is checked at the end. The host queues each peer's asks (at most 64 chunks) and sends at up to 80 chunks a second a peer and 120 in all, round robin; it offers the replay from the match's end until the next match starts. Protocol 8: two new packet types, `ReplayAsk` (5) and `ReplayData` (15).

**Why.** The host is authoritative and records every match it hosts, friends' sticks included; online play is same-build only, so a client can always play the host's file. A client's own recording could not rebuild the match: it has its own stick but not the other jets', and a rejoined client missed part of it. Pulling on demand means a friend who never opens the debrief costs the host nothing, and the client, which knows what it is missing, drives the resends: no per-chunk acks, no host-side timers. The rate is what a busy 4v4 match's snapshots took to seven friends (about 125 KB/s), so a link that carried the match carries the transfer beside the lobby; a full 4v4 match (about 700 KB) reaches one friend in about 9 s. The host ignores an ask for a chunk it sent that peer within half the resend time, since that ask crossed the chunk on the wire: without it, seven friends sharing the rate got 16% of their chunks twice.

**Alternatives.** The host pushing the file to everyone at the match's end (costs every friend's bandwidth whether they watch or not). Each client recording its own view (can't rebuild the match). Stop-and-wait or sliding-window acks from the host (more state on the host, the side that must stay cheap). A shared, host-driven playhead (not asked for).

**Joins, drops and rejoins** (#136 found the replay doesn't carry them) stay out of the debrief's event list for now: adding them changes the replay format, and they are a separate proposal. *Superseded by 2026-12-12 (#152): drops, takeovers and returns are in replay format 5.*

## 2026-12-11: The front menu's Settings is a page of the menu phase, not a phase (#154)

**Decision (agent, issue #154).** The menu has two pages: the front page (Fly with match size and pylons, Host, Join, Debrief last match, Settings, Quit, and the messages a player acts on) and Settings (sensitivity, invert, flight test, Dev mode, the build, how to play, Back). Settings is a flag on the HUD (`Hud.SettingsOpen`) while `Phase` stays `Menu`; any phase other than Menu clears it, so a return to the menu always lands on the front page. `Hud.Tick` handles Settings in its own branch that reads only Escape and acts through `_pending`, so Enter never launches from Settings and the Start press that leaves it is not also the one that launches (Start maps to Enter and Escape in menu pad mode, and `Pressed` is an edge). The pylon picker stays on the front page beside Fly: it is the pre-game choice. The build label moves off the menu's corner onto Settings; the newer-release button stays on both pages.

**Why.** `Phase.Menu` is read in many places in `GameRoot` (pad mode, the orbit camera, the debrief's way back, the flight HUD's visibility, `OpenLastDebrief`); a new phase would have to be added to each, and every one would treat Settings exactly as the menu. A page flag keeps the change to the HUD, where the drawing and the input for the page already are.

**Alternatives.** A `Phase.Settings`: rejected for the reason above. A focus-navigation system for controllers: out of scope; the pad cursor already reaches every button.

## 2026-12-12: Limiter off opens the alpha limit, not the g limit; the payoff is the nose

**Decision (agent, owner's ask).** A held switch (`PilotInput.OverPull`: Space, LB) raises the flight computer's alpha limit from 24° to 70° (`FlyByWire.OverAlpha`). The 9 g limit stays. The aerodynamics are unchanged: past the 27° stall the existing lift curve falls toward a flat plate's, so the over-pull points the nose (a cobra) and dumps energy, and the flight path does not turn faster or tighter. The switch travels as a bit in the input message (protocol 9) and in the replay's flag byte (the old yaw bit, format 4). Stall horn, HUD STALL and the big vapour start 1.5° past the limit, which the flight computer alone never reaches.

**Why.** The owner asked for jets that can pull too hard, bleed energy and enter an accelerated stall, a classic cobra. Lifting the g limit too would have made the switch a free better turn above the corner speed, where alpha stays small and nothing bleeds; keeping it confines the switch to the slow fight, where it is a real trade: nose now for speed later. A path-rate gain would need a different stall (more lift past 27°, or thrust vectoring), which changes physics the harness has measured; that is a call for the owner after he has flown it.

**Alternatives.** Over-g allowed with the switch (free rate when fast, rejected above). Encoding the switch in the pitch value past 1 (no protocol bump, but a hidden meaning in a number). Bots using it (not asked; a follow-up once it has been flown).

## 2026-12-12: Seat changes in the replay, format 5 (#152)

**Decision (agent, issue #152).** The online host keeps the running match's changes of who flies a seat as records (`OnlineHost.SessionEvents`: drop, bot takeover, rejoin, flying again; tick, seat, player name, and for a drop whether a bot took the seat), a new list each match. The game's recorder takes that list at the match's start and puts it in the replay when the file is written (`ReplayRecorder.Finish`), dropping records past the last tick recorded. Replay format 5 writes them after the inputs; the debrief lists each as an event of its own kind, at its tick, with the jet's position then. A drop's line says "dropped out", not the host's reason ("lost connection" or "left"), which the record doesn't carry.

**What a record's tick means.** The match world's `Ticks` when the host made the change: the ticks already flown, so the next tick is the first flown under it. The host makes every change in `Poll`, before the frame's tick, so this is exact. It is not the net log's stamp, which is the tick of the next `Sample`, one later (`OnlineTests.AnOnlineMatchRecordedOnTheHostPlaysBackTrue` checks both).

**Why no version-4 reader.** `Debrief.Build` refuses another build's replay anyway, and replays play on the same build only, so a version-4 file (#158, the limiter-off bit, one format earlier the same day) could never be debriefed by this build: a reader would be dead code. `FromBytes` refuses every version but 5 with the same message as before.

**Why no Join kind.** A lobby join happens before the match and has no tick or seat to change; refused joins never get a seat. The seatless drop (a player who left before the match) is left out for the same reason.

**Why a new list per match, not a cleared one.** `GameRoot` starts the host's next match before the recorder writes the last one, so a list cleared in place would be empty by then; the recorder holds the last match's list object instead.

**Alternatives.** Reading `LogEvents` (the net log takes and clears it, and its ticks are the sample's). Keeping the records outside the replay in a side file (two files to keep together). Drawing on a jet's track the stretches a bot flew (left for after a play-test).

## 2026-12-12: EM diagrams are worked out, not flown; the debrief's dot is the level-turn rate of the jet's g

**Decision (agent, owner's ask).** The EM diagram is computed from the flight model's own coefficients and engine (`EmDiagram.For`) at one height, fuel and stores load, for level coordinated turns with thrust along the path: the textbook chart. It is not measured by flying the jet as the harness's turn section does. In the debrief the dot sits at the jet's speed and the level-turn rate its load factor makes, not its measured flight-path rate, and the diagram under it is redrawn for the jet's height, fuel and stores at the playhead. Each `AircraftDef` carries its own `Airframe` and `FlyByWire`, and `Aircraft` builds its body on them.

**Why.** Flying it takes seconds per jet (the harness's sustained search is about 45 runs of 40 s); the menu and the debrief need it every frame. The worked-out lines match the flown ones within a few tenths of a degree a second (corner 29.7°/s, top speed 404 against 405 m/s; `EmDiagramTests`). The measured path rate includes gravity (a loop's bottom turns faster than its g says, its top slower), which would put the dot outside the envelope for reasons the chart doesn't draw; the g-based rate keeps the dot on the chart's terms, so "on the g line", "inside the sustained curve" read true. The per-type airframe is what lets the coming rate jet and radius jet each get their own diagram for free.

**Alternatives.** A fixed diagram at the start height for the whole match (the dot would sit off its lines as the jet climbs, descends and burns fuel). The measured path rate for the dot (above). Ps contours across the whole chart (busier; Ps is read out at the dot instead).

## 2026-12-12: The two-circle stalemate: bots don't lock up, no way of leaving is shown to pay; bots keep their run out (#155, ending b)

**Decision (agent, issue #155).** The harness gets the two-circle stalemate start, a per-bot patience override (`BotStyle.Patience`) and five knobs for the shape of a stalemate run (`SimConfig.BotExtendRunAngle`, `BotExtendPitch`, `BotExtendDryRange`, `BotExtendG`, `BotExtendRunRange`, F1 Bots page; their defaults are the run as it was, and `-- 20` shows no difference). No row of the sweep passed, so the bots' behaviour is unchanged (the issue's ending b). The numbers below are the evidence a physics or weapons proposal would need; the call is the owner's (#37).

**The start.** The harness's speed-holding test pilot flies the best sustained turn (`Jets.BestSustained`: 180 m/s, 17.9°/s, so a 575 m radius and 5.83 g, 80° of bank, 4,000 m, start fuel, full burner) for 50 s; both jets start in its settled state, one turned 180° round the circle's centre, the circle at a random place and 300 m up or down, each jet's speed ±2 m/s. Both turn right. Two equal always-pull tactics bots (`PullRule.Limit`, no slash).

**The lock-up (both patiences infinite, `situations 200`, seeds 1-200).** Locked: no kill and no near shot (either lead inside `BotNearShot`, 10°, within 1,100 m) yet.

| weapons | locked at 60 s | at 120 s | at the end | angle gained a turn (turns) | first near shot | mean length |
| --- | --- | --- | --- | --- | --- | --- |
| missiles | 0% | 0% | 0% | 6.8° (427) | 6.2 s | 46 s |
| guns only | 0% | 0% | 0% | 9.4° (1,083) | 6.2 s | 114 s |

The bots don't reproduce the lock-up from this start. Each pulls to the limit at once to point at the other, which sits 90° off its nose; both noses come round together and the first near shot is a head-on pass across the circle at 6 s. From there the fight is a string of nose-to-nose re-merges every 8 to 10 s in a circle that shrinks and sinks (speeds near 100 m/s), and nobody gains much angle on a turn. Per the issue, the start was not tuned until it locked.

**The cost of leaving (leaver's patience 25 s, stayer's infinite).** Left: fights it ran out in (of 200); at: mean time of its first run, and the stayer's nose off it then; missiles: fired at it during its runs and the 10 s after, all fights; killed: fights it left in which it died in that window; decided: fights with a winner; leaver: its share of them. No row had a timeout or a fuelled crash.

| setting | weapons | left | at | nose | missiles | killed | decided | leaver |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 today: straight away, level, burner | missiles | 1 | 137 s | 65° | 1 | 1 (100%) | 199 | 52% |
| | guns only | 21 | 164 s | 80° | 0 | 9 (43%) | 197 | 43% |
| 2 slash geometry: 120°, zoom 0.6 | missiles | 1 | 137 s | 65° | 0 | 1 (100%) | 199 | 52% |
| | guns only | 21 | 164 s | 80° | 0 | 10 (48%) | 195 | 44% |
| 3 across: 90° off, level | missiles | 1 | 137 s | 65° | 0 | 0 (0%) | 199 | 52% |
| | guns only | 21 | 164 s | 80° | 0 | 2 (10%) | 197 | 48% |
| 4 away, unloaded dive (-0.35) | missiles | 1 | 137 s | 65° | 1 | 1 (100%) | 199 | 52% |
| | guns only | 21 | 164 s | 80° | 0 | 7 (33%) | 197 | 41% |
| 5 away, dry power to 3 km | missiles | 1 | 137 s | 65° | 1 | 1 (100%) | 199 | 52% |
| | guns only | 21 | 164 s | 80° | 0 | 7 (33%) | 197 | 43% |
| 6 go at patience, any angle (wait 1x) | missiles | 2 | 147 s | 49° | 3 | 1 (50%) | 199 | 51% |
| | guns only | 31 | 160 s | 84° | 0 | 16 (52%) | 196 | 40% |
| 7 go with their nose 90°+ off | missiles | 1 | 137 s | 65° | 1 | 1 (100%) | 199 | 52% |
| | guns only | 28 | 156 s | 100° | 0 | 8 (29%) | 196 | 42% |
| 8 away, back in at 2.5 km | missiles | 1 | 137 s | 65° | 1 | 1 (100%) | 199 | 52% |
| | guns only | 21 | 164 s | 80° | 0 | 9 (43%) | 197 | 43% |
| 9 slash geometry, dry to 3 km | missiles | 1 | 137 s | 65° | 0 | 1 (100%) | 199 | 52% |
| | guns only | 21 | 164 s | 80° | 0 | 9 (43%) | 196 | 43% |

No row passes (at least 100 departures, at most 15% killed on the way out, 45-55% of at least 100 decided fights won, with missiles): the leaver leaves in at most 2 fights of 200 with missiles and 31 with guns only. Every re-merge's near shot restarts its patience, so a fight that gives a near shot every 8 to 10 s never reaches 25 s without one; it leaves only late, slow and low. With missiles the fight is over before then (46 s). With guns only, leaving the way bots do today is a coin toss on the way out (43% of the 21 killed in the window, by the gun: no missiles). Going across the circle (row 3) was the least punished (2 of 21) but on 21 departures that is no evidence. The rest of a row's fights, where the leaver never left, are the same fight as row 1, so the win shares barely move.

**What this says for a physics or weapons call.** A tail chase between equal bots that pull to the limit is not a stalemate in the sim: it becomes head-on re-merges that end in a kill. What GOALS.md calls the lock-up needs both jets holding the sustained turn instead of selling out, and the bots don't (#125: the full pull wins every situation). And the run out is rarely taken, so a seeker's range in a tail chase or flares on the run-out can't be measured from this start: with missiles one fight in 200 had a missile fired at the leaver while it ran. A proposal that wants to make leaving viable would first need a start that bots really lock up in (both holding the managed turn, #125), or a player-side measurement; the harness has the start, the override and the measures for it.

**Alternatives.** Tuning the start until it locks (ruled out by the issue). Counting only the leaver's own chances, not the other jet's near shot, as breaking the stalemate (a bot change to the stalemate's definition, out of this issue's scope; a proposal if wanted). Mirroring the start so half the circles turn left (the bots' only handed rule, aim-to-miss breaking right, didn't come into these fights; left out to keep the start one flown state).

## 2026-12-12: Sim runs are spec files with one report format; the rate v radius knobs stay harness-only

The owner asked for a parameter set that fully defines a sim run, in three parts (aircraft, strategy, restrictions), and one report format (wins, first shot, kill type, match length and the like). `simrun` reads one JSON spec and writes that report, repeating the resolved spec so a report alone says how to fly it again (docs/sim-report.md). The rate v radius campaign's env-var probe (`circles`, `raterad`, the Blue and Red variants) is dropped for it; its bot and flight-model knobs stay as `SimConfig` and `BotStyle` fields, all off by default, so the game is unchanged. Iteration 13 reproduces to the fight from the spec. Adopting departure, a one-burst gun or no head-on snapshots in the game is a separate call: each changes how the game feels.

## 2026-12-12: the rate jet looks like an F-16, the radius jet like a Super Hornet

**Call.** Michael asked for the rate jet to be modelled visually as an F-16 and the radius jet as an F/A-18E/F Super Hornet. `JetModel` builds either from code at true size (still no art assets), chosen by `AircraftDef.Look` (a sim enum, picture only; flight stays the airframe's). Michael chose that the look follows the jet type, not the team: the one jet type today is drawn as the F-16, and the Super Hornet look appears when a radius jet type is added.

**Alternatives.** Look by team for now (shows both in every match, but a jet that looks like a Super Hornet would fly like the rate jet). Adding both jet types now (a flight-model change, left to the rate-vs-radius work).

## 2026-12-12: the rate jet and the radius jet are the game's two jets, as the sim spec flies them

**Call.** Michael asked for the radius jet from the sim as a real, selectable jet with the Super Hornet look, and the rate jet to match its sim spec too. Both are now `AircraftDef`s built from the shared airframe with exactly the changes of the standard spec (tools/BalanceHarness/sims/rate-radius-circles.json, campaign iteration 13), so the game flies what the sim measured; `JetTypeTests` holds the two to the spec. The jet's frame is built from the shared airframe whenever it is asked for, and the g limits are offsets on the shared one (+1.5, -2.5 on 9 g), so dev-menu and host tuning still reaches both. A person picks their jet on the Jet row (offline and online: lobby hello, lobby list and match start carry it; protocol 10, replay format 6); each bot seat draws a jet from the match seed so host and clients agree. Bots now read the turn edge from the best turn rate (`SimConfig.BotMatchupRate` on): the old reading took a higher g limit for a worse turn, which with two jets would have every bot misjudge the matchup. The iteration 13 rules (departure below 1.4x stall, 100-damage gun, no head-on gun shots, circle picks) stay harness-only: each changes how the game feels, Michael's call.

**Base airframe.** `AircraftType.Base` (the unmodified airframe, never in a match) is what the harness's general modes and the tests fly, so their numbers stay comparable with everything measured before; `simrun` is how the two jets are measured.

**Alternatives.** Make the old fighter the rate jet as it is (it doesn't match the sim spec: the default jet is not a rate fighter). Move every harness mode to the two jets now (a bigger change that invalidates docs/strategy.md's numbers; a follow-up if wanted).

## 2026-12-12: the jet is the only pre-match choice; two missiles and a drum of rounds

*Superseded in part by 2026-12-23 below: the pylon code and its harness modes are removed.*

**Call.** Asked whether to replace the loadout system with the two jets for now, Michael chose to hide the pylon picker (GOALS.md 5: cutting options is fine). Then he asked for two missiles on each jet and a set number of gun rounds, with nothing left once they are spent. Every jet in a match, people and bots, now carries `Loadouts.Game` (one missile pair, the other pylons a new `Store.Empty`: no weight or drag) and 300 rounds (10 s of trigger at 30 a second, tunable). Bots' plan roles no longer take pods. The pylon code, the loadout harness mode and `ROLELOADOUTS=1` stay, so loadouts can come back. Pylons and jet share one byte in the lobby packet: with every dev-menu value changed the lobby-with-start packet is 1,171 of 1,200 bytes.

**Measured.** 40 bot matches each through `MatchSetup` (1v1 and 4v4): none reach the time limit, median 99 s and 121 s (108 s and 111 s with four missiles and unlimited rounds). Plan matrix with no role pods (`plans 50` against main): overall win shares move by up to 10 points (Stack 2v2 47 to 57%, Low 4v4 39 to 45%), no new cycles at 4v4.

**Alternatives.** Remove loadouts entirely (cleaner code, costly to bring back). Unlimited rounds with the overheat as the only limit (the gun never runs dry, so a jet is never out of the fight).

## 2026-12-12: The six loadouts measured on today's sim: none but missiles helps a plan (#163)

**Decision (agent, issue #163).** The measurement #163 asked for, run on `main` before the pylon picker was hidden, backs the owner's call above: of the six loadouts only Missiles x2 earned a place, so nothing is lost by hiding the picker, and plan roles stay without pods (`SimConfig.RoleLoadouts` off). The picker, `Loadouts.Offered` and per-loadout `Purpose` lines that #163 planned were not built: the owner's change removed the picker first, and the jet is now the pre-match choice. What stays from #163: the measurement ([strategy.md](strategy.md#round-18-which-loadouts-earn-a-place-2026-12-12-163), round 18), the harness's `ROLELOADOUTS=<plan>[,<plan>]` for a role loadout's paired gain, and the host flying every friend on `Loadouts.Game` whatever pylons their hello names (the bytes stay; a match start or replay that carries other pylons still builds and plays them).

**The rule, fixed before the runs** (stated in the issue, which passed debate):
- Missiles x2 (Standard) stays: it is the baseline.
- A loadout a plan role carries stays if, for at least one plan carrying it, the plan's overall share with it minus without it (`plans 200 2,4`, same seeds) is at least +5 points at 2v2 or 4v4, and not below -2 at the other size.
- A loadout no role carries stays only if it beats Missiles x2 head-to-head by 55% or more at both 2v2 and 4v4.

**The six results:**
1. Missiles x2: stays (baseline).
2. Missiles + Jammers (Low, Stack, Flank, Pincer): gains -4.8 / -1.9 (Low, 2v2 / 4v4), -4.0 / +0.2 (Stack), +0.7 / +2.0 (Flank), +2.0 / +4.4 (Pincer). None reaches +5: cut.
3. Missiles + Flares (Bait's bait): -4.8 / -4.4. Cut.
4. Flares x2: 27% / 24% against Missiles x2 (2v2 / 4v4). Cut.
5. Flares + Jammers: 25% / 33%. Cut.
6. Jammers x2: 32% / 31%. Cut.

**Why.** GOALS.md item 5: each option should clearly serve a strategy and have a clear cost. A loadout no plan is better for is a dial, not a choice. Pincer's jammers came closest (+4.4 at 4v4, about 2 sd on one size); the rule was fixed before the run, and the number is here if `ROLELOADOUTS` or pods come back. The match loadout is now two missiles (`Loadouts.Game`), not Missiles x2; the measurement was of the four-missile jets, so it says the pods don't pay, not how they would pay against two missiles.

**Alternatives.** Building #163's one-button picker on top of the hidden one (nothing to pick). Retuning pods to rescue a loadout (out of scope; #160's territory).

## 2026-12-12: Mid-airs on the drawn jet's hull

**Decision (agent, #156, passed debate).** Two jets collide when the jet players see touches the other, not when a centre passes through an ellipsoid. `sim/flight/JetHull.cs` builds a compound hull for each `JetLook` from `game/flight/JetModel.cs`'s numbers: the F-16 (the rate jet, 76 convex parts) and the Super Hornet (the radius jet, 93). Each part is the convex hull of drawn surface points moved 0.23 m in along the surface normal, plus one skin of **0.25 m** (`JetHull.Skin`) round every part: fuselage slices (every loft present over the slice: body, intakes, nacelles, spine), canopy, nozzles, wingtip rails (thinner than the skin, so their axis), and spanwise strips of every lifting surface (wings, strakes or LEX, stabilators, ventral fins, fins). Hinged surfaces are taken at zero deflection. Both jets keep the default airframe's span, height and length, so each gets its hull as drawn. `World.Collide` keeps the bounding-sphere check on the closest approach of the two centres (the radius is the hull's own bound, 8.3 m for the F-16, not the old 0.5 x 1.5 x 15 m = 11.25 m), then walks the tick in sub-steps short enough that no point of either jet moves more than a skin (positions lerped, rotations slerped), and at each sub-step tests every part against every part with GJK (`sim/flight/Convex.cs`), culled by per-part spheres. Collide when two cores come within the two skins. The hull follows the jet's `AircraftDef.Look`, is scaled per axis by the airframe's `Span/11.5`, `Height/3`, `Length/15` (the default airframe gets it as drawn; the harness variants keep the default size), and as a whole by `SimConfig.CollisionScale`, now 1 (0 = off; F1: "Mid-air hull scale"). Both still die, nobody scores, still a `Kill` with no killer: no protocol or replay change. Bots unchanged (`BotAvoidMiss` 40 m): BalanceHarness `-- 20` (about 1,020 matches) has 1 more mid-air (2 jets, in the turning fights from a neutral pass, Guns v Classic), inside the issue's "a few per thousand"; nothing else moves, no new crash, and the run takes the same time (24-25 s). The `rate-radius-circles` sim spec (rate jet against radius jet) moves by a few fights in 2,000 per row and no share changes.

**Why.** The owner (2026-12-11): one-circle gun passes should not end with jets flying through each other. A centre-in-ellipsoid test cannot match a swept, tapered planform at any scale: at 1.5 it let wingtips, a fin into a wing, a belly over a canopy and a one-circle pass go through each other, while killing passes that cleared the drawn jet by up to half a metre (JetHullTests' pass table). A compound hull checked part against part is right to the skin. The numbers are copied from JetModel because sim/ cannot reference game/; the hull's doc comment names what it copies, and `JetHullTests` holds both looks' hulls to the tests' own copy of JetModel (every planform corner, a 3 x 3 grid on each surface both sides, rings round every loft, canopy, nozzles, rails): all inside, the hull at most 0.3 m past the drawn surface wherever that is clear of the jet, points a metre clear outside. If JetModel's shape changes, both copies change with it.

**Numbers.** Skin 0.25 m, cores 0.23 m inside the drawn faces: the hull reaches 0.02 m past a face, and 0.25 m past a leading or trailing edge, a tip or the nose (the core runs to the edge). So two drawn jets touching always collide, and 1.5 m or more of clear air never does (the pass table, every pass type); between 0 and 0.5 m it depends on which edges meet. The old `CollisionScale` value (1.5 of the ellipsoid) is not comparable with the new one (1 of the hull).

**Alternatives.** A larger ellipsoid scale (no scale fits wings, fin and fuselage at once: too big kills clean passes, too small lets wings through); capsules (one skin cannot be both a 0.25 m wing edge and a 1 m fuselage radius); a mesh test against JetModel itself (sim cannot see game, and the online host would need it headless); a point cloud (hundreds of spheres for the same fit, and slower); one hull for both looks (the Super Hornet is 18.3 m by 13.6 m against the F-16's 15 by 10).

## 2026-12-12: The SAM ring closes the arena on a schedule; it kills with no missile and cannot be beaten

**Decision (agent, #113, on the owner's call of 2026-12-10).** The arena edge becomes the SAM ring: `SimConfig.ArenaRadiusAt(time)`, 35 km until `RingStart` (60 s), a straight line to `RingEndRadius` (4 km) at `RingEnd` (330 s), constant after; a start at or past the time limit is no ring. The three values are shared tunables registered last on the F1 General page (shared values go over the wire by index), and every reader computes the radius from the match time it already has, so there is no new state or snapshot field. Outside the ring the existing 15 s timer runs and the jet "fell to the SAMs". **No SAM missile is flown, and flares, jammers and terrain do nothing against it.**

**Why.** Two teams that both waited at home drew every match (Cap v Cap 50 of 50 at both sizes) and fuel lasts about 30 minutes at cruise against an 8 minute backstop, so nothing made anyone go. A threat that can be beaten (a real missile a flare can decoy) lets a team keep hiding at the edge, which is the stall again; the ring is the clock, not a weapon. The defaults are bounded and pinned by `RingTests`: the ring closes at most 0.75 of cruise (115 m/s, so a jet at cruise outruns it), ends no smaller than half the merge range, stops at least 60 s before the time limit, and is inside 7.5 km (half of Cap's 15 km commit range) by 300 s, so two waiting teams meet with three minutes left. Of the defaults tried (strategy.md round 19), all ended the stall; the slowest close was kept.

**Bots.** The stay-inside rule blends home from 85% to 97% of the ring as it will be 10 s ahead (it closes toward the jet). Two cases in the first `plans 50` run were still caught: a stalemate run-out at 390 m/s across the closed 4 km ring, whose turn back is over 2 km wide, and a jet left at 75 m/s after a fight, slower than the ring. So the rule measures the jet where it would end up turning back now (its outward speed for 3 s plus its turn at 0.7 of its g limit), raises the g it may pull with the blend, and at the edge or outside the bot runs for home on the burner whatever its fuel state. With these no bot is killed by the ring in `plans 50` or the default run. The same stick and fly-by-wire as a player; only where the bot points and its throttle change.

**Alternatives.** A ring that moves its centre, closes in steps or differs by team size (out of scope in #113); launch sites as world objects with real missiles (a follow-up if the play-test wants a visible threat); a later, faster ring (90 to 120 s start, up to 155 m/s): ends the stall as well but leaves a slow jet less time.


## 2026-12-12: The game as shipped: the radius jet wins the 1v1 (#172)

**Measured (agent, #172, passed debate).** `simrun` gained match rows (`"start": "match"`: the game's own 1v1 bot match through `MatchSetup.Create`, on seeds whose jet draw is one rate jet against one radius jet) and per-row rule overrides (`departBelowStall`, `departSeconds`, `gunDamage`, `noHeadOnGunDeg`), so the only pre-match choice the game ships is measured as the game builds it. Spec `tools/BalanceHarness/sims/rate-radius-game.json`, report [sims/rate-radius-game.md](sims/rate-radius-game.md), campaign iteration 15. 2,000 fights a row, the same seeds in every row:

| Row | Rate jet wins | Change from M |
|---|---|---|
| M: the game as shipped | 29% ±2 | |
| M+: all three iteration 13 rules | 41% ±2 | +11.5 ±3.0 |
| M-depart: departure below 1.4x stall, 5 s | 38% ±2 | +8.7 ±2.9 |
| M-gun: gun damage 100 | 47% ±2 | +17.5 ±3.0 |
| M-headon: no head-on gun shots inside 45° | 21% ±2 | -7.5 ±2.7 |
| M-circle: bots pick their circle | 38% ±2 | +9.0 ±2.9 |

Team 0 wins 50% ±2 of row M whichever jet it flew, so the seats are fair. By the bands fixed before the run (balanced 45-55%, tilted 55-65%, decided over 65%), the game as shipped is **decided for the radius jet** (71%, 69-73%). The single rule that moves it most is the one-burst gun, which alone brings the rate jet to 47%, on the line between balanced and tilted. No rule is adopted here: each changes how the game feels and is the owner's call (2026-12-12 above).

**What it does not show.** People flying: a shipped 1v1 is a person against a bot, and the harness can only fly bots, so this says the airframes and the bots' way of flying them favour the radius jet, not that a person in the rate jet must lose. Team fights (#173). The pass start's numbers (iterations 13 and 14): those rows start at a pass with each jet at its own corner speed and no missiles, and are not comparable.

**Harness choices.** A match row reads the plans as `OnlineHost.CreateMatch` draws them for a team with no people (same stream, `seed ^ 0x5bd1e995`), copied into `SimRun.GameStart` because the host always seats a person on team 0. `ownCircle` sets the created bot's style to the game's (`BotStyle.Full`) plus the circle pick. Pass rows are unchanged: their reports come out of this branch byte for byte as from `main`. The two committed pass reports are re-flown here, since `main` had stopped matching them after the mid-air hulls (#156; shares moved by at most a point).

**Alternatives.** Paired intervals for the changes (tighter, since the rows share seeds; the unpaired ones are what the issue asked and already clear of zero). Flying more rows (entry factor, guns only): out of scope, they answer no adoption call.

## 2026-12-13: Target designation on the HUD; the map moves to M

**Owner's ask (playtest notes, 2026-12-13).** Tab cycles a designated target; the designator box shows Mach on the left, altitude on top and distance on the right; a HUD arrow points to the designated enemy; a hotkey holds the view on it; the altitude reads MSL and AGL.

**Calls.** Tab now designates, so the map toggle moves to M (controller: RB designates, Y stays the map, right stick click holds the view). Tab steps through the enemies the team sees, nearest first, and round again. The designation is the HUD's and camera's only: the missile seeker still picks its own target, so nothing changes in `sim/` or on the wire. Slaving the seeker to the designation is the obvious next step, but it changes the fight and needs a new input on the network, so it is left for its own issue. Other enemies keep the range + airspeed tag (owner's ask, 2026-12-12); only the designated one gets the full box, in white so it stands apart from the team colours and the seeker's amber. The arrow sits on a ring round the middle of the screen and shows when the enemy is off screen or more than 30° off the nose, with the angle and range. The held view swings the chase camera round to keep the enemy beyond your own jet, behind you included; it lets go when the designation drops (killed, or no longer seen). AGL is height above the ground or sea under the jet, red under 1,000 ft.

## 2026-12-12: Late inputs fly the jet and move its slots

**Decision (agent, from the owner's play-test of v0.2.0).** When none of a friend's inputs make their slot any more, the host flies the newest one that arrives, and after 15 ticks of only late ones moves the input delay to where they arrive. The client accepts the host's acknowledgement going back, and keeps 2 s of its own inputs to replay from there.

**Why.** The host dropped every input more than a tick too late, so that repeats and stragglers couldn't raise the delay. But the delay only rises from inputs that are taken, so a step of two ticks or more (a hitch on the friend's PC, which its clock never makes up, or a slower route) dropped every input after it for the rest of the match, and the jet held its last stick. The host's logs show it in all four matches of that evening with a friend in them: the friend heard all along, "inputs 0/s, stood in 60/s" to the end.

**Alternatives.** Raising the delay at once to any late input: one burst after a stall would leave the delay high for minutes (it falls a tick every two seconds). Having the client's clock catch up after a hitch: covers hitches but not a slower route, and the host should not depend on it.

## 2026-12-13: Space is the burner, and keyboard controls are rebindable
Michael's play-test notes asked for better defaults with Space as the afterburner. Space was the alpha limiter (PR 158), Shift the burner; they swap: Space = burner, Shift = limiter off, Ctrl stays pull-to-the-limit, so the pull escalates on the left pinky (W/S, then Ctrl, then Shift). Rather than argue every default, the keyboard and mouse actions are rebindable on Settings → Keybinds (`game/Keybinds.cs`, saved to user://keybinds.cfg, two slots each, a key sits on one action only). Kept fixed: Esc, Enter and F1 (a player must never be locked out of the menus), mouse look, the controller layout and the debrief's keys (a separate screen with its own help).

## 2026-12-13: The radar scope becomes a TSD; matches start flying

**Decision (agent, on the owner's notes of 2026-12-13).** The owner asked for the radar panel to be a tactical situation display that replaces the map at the start of a match: friendlies with all their information, enemies the ground radar saw as a single fading ping, enemies our radar sees with all their information, own ship 80% of the way down. Built in `game/HudTsd.cs`; `StartMatch` no longer opens the map.

**Calls made.** "Our radar" is read as the team's shared picture (`KnownContacts`), since the team already shares radar live, with filled against outline marking whether our own sensors hold the contact. The range is automatic (20/10/5/2.5 NM with hysteresis) rather than a fixed scale or a key: a fixed 10 NM missed the other team at the start (16 NM away), a fixed 20 NM crushed the merge into a few pixels, and keybinds are being reworked separately. An enemy we hold that is off the display is left to the HUD's edge arrows; a teammate off it, and a ground-radar ping off it, sit on the edge, since those are the ones that would otherwise vanish.

**Alternatives.** A range key (could follow the keybind settings page); north-up (the map already is).

## 2026-12-13: Fuel flow follows the air like thrust, rated at the spawn height (#114)

**Decision (agent, #114, passed debate).** Fuel flow is the throttle's rated flow times the same density lapse as thrust, `(density / sea level)^0.75`, divided by that lapse at `Airframe.FuelRatedAltitude` (4,000 m, the spawn height; on the dev menu). One helper, `FlightBody.Lapse`, serves both `Thrust` and `FuelFlow`. `DryFuelFlow` and `BurnerFuelFlow` keep their values and now mean kg/s at the rated height. Burner: 10.7 kg/s at 1,000 m, 8.5 at 4,000 m, 6.1 at 8,000 m.

**Why.** The owner wants the most efficient flight to last longest (2026-12-10). Rating the flow at the spawn height keeps burn unchanged where matches start, so fuel is not cheaper overall; it is dearer for a fight that sinks and cheaper for a jet that keeps its height, which is an energy trade. Fuel per newton is now the same at every height above `RamMach`.

**No ram factor in the burn.** Thrust grows with Mach up to `RamMach`; the burn does not. A slow jet on the burner keeps paying full flow for less thrust, the over-pull cost of #116. Burn that followed thrust made, ram included, would make slow flight cheaper and reward hanging at the stall edge.

**No speed-holding cruise.** The roadmap item's second half, a released trigger that holds the best-endurance speed, is not built. Bots never fly the released trigger (`Autopilot.HoldSpeed` sets the throttle every tick), so the harness could not measure it; for a person it would change what the released trigger means and aim below the 220 m/s cruise, toward the slow end #134 fights; and cruise burn is small: 0.54 kg/s over a whole 480 s match is 259 kg of 1,500 (17%). The burner is the clock.

**Measured** (`-- 20`, `plans 50`, `duel 400`, main against the branch, same seeds): match length 1v1 103 → 110 s, 2v2 100 → 96 s, 4v4 113 → 121 s; fuel left 79% → 75%, 85% → 88%, 87% → 85%; at 20 matches a size these are within noise. Duel Full v Classic 71% → 70% from the normal start, 81% → 79% from a neutral pass. Plans: Low at 4v4 46% → 41% and Bait at 2v2 62% → 56%, recorded as round 20 in strategy.md, not retuned.

**Alternatives.** Rating at sea level (cheaper fuel everywhere above it, a weaker clock); a ram factor in the burn (rewards slow flight); a lapse exponent of its own for fuel (two numbers to keep in step for no gain).

## 2026-12-12: The jets' look: detailed paint, real canopies, burner effects; Super Hornet reshaped; Mirage mock-up

**Call.** Michael reviewed four looks rendered in-game (today's, detailed paint and lighting, cel-shaded, detailed plus effects) and picked the last, with two changes: fix the canopy, and make the radius jet's F/A-18 match a reference photo of an F/A-18F. It is now the default. The skin is one shader on the existing procedural meshes: two-tone grey camouflage (the F-16), lighter belly, anti-glare panel, made-up team roundels on the wings (no real national insignia), staggered panel lines and rivet rows that fade with distance, wear and exhaust soot. Canopies are lofted to each jet (raked windscreen, peak a third back, tail into the spine) with glass you see through, a sill, frame bows, seats and pilots; the F/A-18 is drawn two-seat like the photo. Wingtip missiles on the rails. The burner gets a turbulent flame and shock diamonds; hot air shimmers behind the nozzles when the burner is off (on, the screen copy would hide the flame). Lighting: AgX tone mapping and SSAO. The F/A-18 was reshaped to its real proportions (wing root 44% back, near-straight trailing edge, bigger LEX, deeper fuselage, shorter wider canted fins over the back of the wing). Then, seeing both, Michael preferred the Mirage 2000 mock-up to the F/A-18: the rate jet is now drawn as a Mirage 2000 and the radius jet as the F-16 (the flying stays with the role: rate jet 10.5 g and big engine, radius jet 6.5 g and big wing). The Super Hornet look stays in code, unused. `sim/flight/JetHull.cs` got a Mirage hull so mid-airs follow the new shape.

**Why.** "No art assets" stands: free realistic models found had unclear licences, and procedural meshes keep the repo self-contained. `--jetstyle=classic` keeps the plain look for slow machines.

**Alternatives.** Cel-shaded with outlines (clearest at range, rejected for realism). Imported glTF models (licences, and the no-assets rule).


## 2026-12-13: Where the always-pull jet wins the tail: the speed-band profile (#188)

**Decision (agent, #188, passed debate).** The harness's `situations` mode gets an opt-in profile (`SITPROFILE=1`, `tools/BalanceHarness/SitProfile.cs`): Pull v Manage only, on the four starts, each tick binned by speed over the jet's own 1 g stall speed at its height and weight (the `EmDiagram.StallSpeed` formula), with flown turn rate, energy-height rate and the share of `EmDiagram`'s lift-limit rate per bin, the first tail-first (inside 60°, and 45°, of the other's tail within 1,200 m, held 2 s; recorded when the hold completes) and the deciding shot (a gun kill at the kill, a missile kill at the killer's last launch). Off, the run is byte-identical to main (`situations 400`, console and `--json`). Nothing in the game changed. Per the reading rule fixed in #188 before the run, applied unedited:

- **Deciding bin:** 1.75-2.00 x the stall speed (91 m/s at 1 km, 112 m/s at 5 km, 4,592 Pa at its centre, for the jet as it spawns): 359 tail-firsts by Pull in 9,872 s of Pull's time there, 3.64 per 100 s, over the three manage starts (1,198 decided of 1,200 fights, 400 a start). The next, 2.00-2.25, has 267 in 11,764 s (2.27).
- **Gap:** over those 9,872 s Pull flew 17.7°/s and Manage 19.1°/s at the same moments: -1.4°/s. Manage was turning faster.
- **Branch:** the gap is under 2°/s (the bin is below the corner, 3.00 x), so the tail is **not won by slow-end turn rate**. The lever is on the energy side. No airframe-or-bot test and no target, as the rule says.
- **Early tail:** 56% of Pull's 858 tail-firsts (60°) came before first pass + 10 s: over half, so it is about the first turn. Tight pass 93% of 361, wide 49% of 290, slow wide 63% of 288, low wide 56% of 280. Manage got the tail first 142 times (80% of them early), and in 198 fights neither did.

**The lever a sweep can set next:** `Turning drag` (`Airframe.InducedDrag`, F1 jet page): the drag of the lift Pull is spending. In the deciding bin Pull's energy height falls at 18.5 m/s in fights it won and 12.3 m/s in fights it lost; Manage, in its own time at that speed, loses 2.1 m/s when it wins and gains 20.0 when it loses. Pull pays that and still gets the tail at a lower flown rate than Manage at the same moments. So the selling-out pull is not yet costing enough in that first turn. Burner thrust is the other energy lever; drag is named because it hits the jet that pulls and spares the one that manages.

**Also seen.** Manage spends 54 to 65% of its time at 3.00-3.25 x (its corner), while Pull spreads over 1.5-3.0 x. Pull's deciding shots are guns (976 of 1,016) at 328 m from 2.25-2.50 x, with Manage at its corner (742 of 1,016 targets in 3.00-3.25). Flown rate goes over 100% of the lift-limit rate under 1.5 x: that is the level-turn rate, and a jet turning in the vertical gets gravity's help.

**Alternatives.** Binning by m/s (shifts with height, which is what killed #134 and #174); the per-tick diagram (slow; per 250 m band, missile count and tenth of fuel is the same to a few tenths of a degree a second).

## 2026-12-13: The host drives the online debrief; friends watch

**Call (Michael's ask).** Online, the host controls the debrief and everyone else watches it. The host sends its whole viewer state ten times a second (`DebriefSync`), not commands: a lost packet is made good by the next, a friend who joins the debrief late lands where the host is, and there is no ordering to get right. Friends get no controls (Esc only stops watching); a friend's clock runs between packets and is corrected past 0.25 s, so playback doesn't stutter at 10 Hz. Friends fetch the replay as soon as the match ends, so it is in by the time the host opens the debrief. The fix for the failure itself is the client's keep-alive: a client in a match that the game isn't stepping resends its last input every 0.25 s, so the host never takes a friend in the debrief (or idling on the results screen) for gone.

**Viewer changes (Michael's asks, same day).** The graphs panel and its compare-a-second-jet mode went, replaced by each jet's speed, height, g and energy under its name (one switch). Markers always show. The free camera went (two cameras). A jet list picks the jet to follow. Top-down fits everyone, and pan and zoom are offsets from that fit, so the view keeps following the fight while panned. The EM diagram stays (the followed jet's only): Michael's "aircraft plots" were read as the time-history graphs, which is where the values he wants by the jets were shown.

**Alternatives.** Sending input commands (play, seek) and replaying them on each friend: any loss desyncs for good. Letting friends drive their own view with a "follow the host" toggle: not what was asked, and more UI. Fetching the replay on the friend's click (as before): the host would open the debrief before friends had the file.

## 2026-12-14: The view lock survives a moment out of sight; manual look inverted

**Call (Michael's ask: "look lock on designated target", "manual look inverted").** V already held the view on the designated jet (PR 181), but the designation, and the lock with it, dropped the instant the team lost sight of the jet: in the blind spot behind the tail (past 800 m) or off the radar cone past visual range, which is exactly where a bandit goes in a turning fight. Now a designation lasts `CameraTuning.LostHold` (6 s) after the last sighting, and while unseen the lock and the arrow follow its last seen position run on at its last seen velocity (never its true position, so the lock shows nothing the team can't see), marked LOST. Manual look (mouse and right stick) is inverted on both axes by default, with a Settings button per axis.

**Alternatives.** Following the true position while locked (free information); dropping the lock as before (useless in a fight); inverting only up/down (the ask said the look, so both, with each one switchable).

## 2026-12-15: Flares are manual and rapid fire (supersedes automatic flares)

**Decision (owner asked; numbers by the agent).** Flares are a held button again (Bind.Flares, E; LT on a controller), and a held button is a stream: a pair every 0.1 s (was 0.5 s) in a fan of five angles. The fuselage holds 60 (was 24), a countermeasure pod 30 (was 12), and a flare weighs 0.5 kg (was 1), so the stores weigh about the same. The automatic dispenser is off by default (dev menu can still turn it on). Bots hold the button from 1.5 to 0.3 s to impact (the window bots already defended in), about 24 flares a missile, using the true time to impact rather than their reaction delay, since the HUD warning calls it for a human too.

**Why.** The owner wants flares to feel epic and be the pilot's call, like an air-show flare burst. 60 at 20 a second is about 3 s of holding, so a pilot who dumps them early runs dry after two or three missiles: the choice of when to press matters. BalanceHarness at 100 matches per size, main against this: Pk 1v1 34.6% to 37.3%, 2v2 28.5% to 28.0%, 4v4 19.8% to 21.0%; win shares unchanged. Flares work about as well per missile as the automatic dispenser did; a little worse in 1v1, where the shorter window counts more.

## 2026-12-16: The missile game is threat: built by holding a jet from behind, carried by the shot, ground to zero to survive

**Decision (owner, in a design talk; the threat meter of the `experiment/ambiguous-cartoon` branch, reworked).** Threat replaces the 0.6 s lock and the flares' brightness test on main. The owner's rules: firing is always manual; a jet builds threat on an enemy only while it has that enemy in its nose cone and sees its rear half (nothing from head-on through the forward half of the beam), faster the nearer dead astern; "heat" is gone as a concept: each jet has its own base threat from afterburner use, which every enemy sees, and an enemy holding it at a good aspect adds more; the shooter hears the growl rise with threat, then a lock tone that keeps rising with a better shot; each missile carries its own threat; the defender sees a bar per missile with a time-to-impact marker and the seconds under it, and every maneuver (spending energy) and every flare visibly eats chunks off it; flares take more the closer the missile and stack when fired in quick succession; at zero the lock breaks and it misses; threat left at impact kills. The owner approved building it with the agent's picks for the small calls: base threat from the burner only and counting only on top of built threat; no warning before launch (as 2026-12-10); no flare bonus for the beam; a launch resets that pair to 0 and the 1 s cooldown stays; the missile's real flight still counts (out of energy, it misses). Design page: https://claude.ai/artifact/CNqwspUUNgF1Qjh15ShEiM . Numbers: docs/design.md, Threat.

**Why.** The owner wants the missile game readable and learnable like an MMO's threat bar: every input shows what it did. The branch had it all in one place, but also auto-fly, cash-in turns and energy bars, which stay there.

**Measured (BalanceHarness `-- 20`, PR #196's branch against this, bots unchanged but for firing only from the good-shot line).** Missiles fired fall by half or more (4v4 257 to 121, 2v2 85 to 37, 1v1 39 to 2) and Pk roughly doubles (4v4 23% to 39%, 2v2 22% to 46%). In 1v1 bots rarely hold a jet inside 12° from behind long enough to reach the line, so the duel is almost all guns (17 gun kills, 2 missile kills). If the bots feel toothless with missiles, the cone (12°) and the line (35) are the levers, both on the F1 Threat page. Feel waits on play-testing.

**Also.** Online: a jet's lock and base threat and each missile's threat ride in the snapshot (protocol 12), and the lobby sends a dev-menu value's index as a byte (5 bytes a value, not 6), which the 9 threat levers needed: with every shared value changed the lobby packet was 1,195 of 1,200 bytes before them, and is 1,083 now. The screenshot run (`--shot`) adds `3-threat.png`, a missile put on the player's tail with flares held.

**Alternatives.** A single threat shared by every enemy (dropped on the branch: "might be weird"); flares as a decoy line that finishes a missile once its threat is under it (owner chose chunks); a warning while an enemy builds threat on you (heat-seekers give none).

## 2026-12-15: Right stick flies, left stick looks; every input rebindable

**Call (Michael's ask: "the right joystick should be pitch and roll and left should be look. All keybinds should be configurable in a settings menu").** The controller now flies on the right stick and looks with the left (look keeps its invert on both axes), and the Keybinds page covers every input in the game: the old fixed ones (Esc, Enter, F1, the results screen's R/Enter/D, the debrief's keys, the map's Ctrl-click and middle-mouse zoom, the flight test's keys) and the whole controller layout. Each action has two keyboard/mouse slots and one controller slot (triggers count as buttons past halfway). Actions are grouped by the screens they are read on (`Keybinds.Screens`); binding an input takes it off only actions that share a screen, so Space stays burner in flight and play/pause in the debrief, and A stays gun in flight, next jet when dead and click in menus. The analog parts are switches on the same page: which stick flies (the other looks), RT or LT for power and burner, and mouse look on or off; look also gets four keys, unbound by default. Saved in `keybinds.cfg` with the binds; an older file keeps its keys and gets the default controller buttons.

**Details.** Esc cancels a capture and Delete clears a slot, so Esc can only go back on Pause/Back through "Reset everything"; a capture gives up after 6 s so a controller-only player can't get stuck. On the controller, B still cancels a keyboard-slot capture. Menus and the map move the cursor with either stick. L3 now opens the dev menu in a match too (it already did in the flight test). The debrief gets X for play/pause on the controller (it had none).

**Merged with manual flares (#196).** Flares are an ordinary bind too: E and LT by default. The trigger set as the throttle is never read as a button, so with the throttle moved to LT flares need another button.

**Alternatives.** A "swap sticks" toggle only, with the layout fixed (the ask said all binds); one global no-duplicates rule (would force different keys for the debrief and flight, which reuse Space, F, T and the arrows); Godot's InputMap (the game reads physical keys directly and keeps no scenes or project input actions).

## 2026-12-15: Stalls warn early, then the physics flies the jet

**Call (Michael's asks).** First: "the stall horn should start warning very early and if the pilot doesn't back off and ends up stalling it should be a very exaggerated hysteresis / deep stall recovery". Then, after a first version that latched the jet nose-high until the pilot pushed and held: "A stall should lose control not ask the user to push the nose over... the stall will cause pitch and/or roll and most likely result in a downward dive until airspeed is gained and controllability is regained." So the horn starts at 21°, short of the limit, and the stall is the wing's: past 27° the flow separates and stays separated (the hysteresis) until alpha is under 12° with the speed back to 2.4 times the stall speed, no sooner than 2.5 s. While separated, the flight computer is out, the surfaces are weak and moved straight by the stick, the nose breaks down and a wing drops. Getting out takes no technique, only letting go and the height to fall; holding the pull keeps it stalled.

**Why a latch on the flow.** A real wing's stall hysteresis is the flow staying separated until well below the stall angle; one flag for "separated" and a flat-plate lift while it is set gives that with each number a knob on the F1 jet page, deterministic and carried online (8 bytes in the own jet's snapshot, protocol 12). The speed condition is what makes the dive: the jet is not back under control until it has the speed to fly. To fit the new values in the lobby packet the dev values are now indexed by one byte instead of two (5 bytes each; it was full).

**Merged with threat (#198).** Both changes went in as protocol 12 on their own branches; together they are protocol 13.

**Kept.** The limiter: with it on the jet can't reach the stall angle, so a normal fight changes only by the horn. Lost: the limiter-off cobra (past 27° the jet is now out of control, not pointing).

**Alternatives.** The first version's nose-high deep stall that needed a held push (Michael: a stall should lose control, not ask for a push); a softer stall curve with no latch (recovers at once, nothing dramatic); stalling with the limiter on below some speed (changes every slow fight, and the bots fly at the limit).

## Speed donut on every enemy (2026-12-19)

**Owner's ask.** After a brainstorm of energy cues (small marks, no big bars), the owner picked the plain donut showing speed only, with no altitude or kinetic/potential split: empty is stall, full is max speed. First on the designated target in place of Mach and altitude (2026-12-17, branch experiment/speed-donut), then on every enemy indicator, with a visual cue for the designated one (2026-12-19).

**Calls.** Stall and top speed are each jet's own, from its energy-maneuverability diagram at its present height, weight and stores, so a full ring means "flat out for him, here", and the same ring reads the same on either jet type. They change slowly, so each jet's pair is recomputed every 0.5 s, not every frame. Range in NM stays as the only number; airspeed and Mach go, since the ring carries speed. The designation cue is a white, thicker ring inside four corner brackets (the old box with its sides cut away), so it stands apart from the red rings and from the seeker's amber. Friendlies keep their diamond and name. The TSD is unchanged.

## HUD declutter (2026-12-21)

**Owner's ask.** Going through a proposed cut list, the owner agreed to cut the hint text over the jet (start hidden, H still shows it), the MERGE line, Mach, the turn rate and radius, the climb rate, the TSD's HDG, and the TSD's type/height/speed text except on the designated target. He kept the pitch ladder and the heading tape but dropped the tape's boxed number, wanted AGL only below 1,000 ft, the hull bar removed altogether, and the BREAK HARD text removed altogether.

**Calls.** "BREAK HARD" was one of four messages on the same cue line under the missile threat bars (BURNER OFF: IT FEEDS THE MISSILE, NO FLARES: BREAK HARD, BREAK HARD · FLARES HIT HARDER LATE, FLARES · KEEP PULLING); the whole line goes, since the bars already say whether the missile is losing threat. The big flashing MISSILE n O'CLOCK line and the bars' own labels stay. A teammate's flashing MSL on the TSD stays, since without the tags it is the only sign on the TSD that a friend is defending. Hull damage is no longer shown anywhere on the HUD.

**Helper text, second pass (owner's picks, 2026-12-21).** Cut: the clock label and threat number beside each missile threat bar (the seconds to impact stay), GROWL and SHOOT under the seeker box (the tones say it; the owner: "the sound should be enough"), the THREAT n · BURNER +n line under the shot bar (the bar stays), the gun pip's range, the degrees on the designation arrow (its range and LOST stay), VIEW LOCKED · n° OFF THE NOSE, the advice after LOW SPEED, and the HIT and NO TARGETS pop-ups. Kept because they were not on the list he saw: TONE · OUT OF RANGE, NO TONE and NO MISSILES under the seeker box. A missile hit that doesn't kill now flashes the gun's hit circle at the nose instead of HIT, so it still shows.

## 2026-12-21: The installed game updates itself to the latest release

**Decision (owner).** Releases stay manual (`tools\Release.ps1`); the installed game pulls the latest one. An automatic build on every merge was offered and turned down.

**How (agent).** The start-up check (#127) now also reads the installer's size and SHA-256 from GitHub's answer. One click on the menu downloads it from a URL built here from the version, checks both (again just before it runs, holding the file open), and runs it with `/SILENT /UPDATE="<file>"`. The game stays open until the installer writes that file, which it does only once Windows' permission prompt has been answered with yes; then the game quits, the installer waits for its mutex to go, replaces the files and opens the new version as the player, not as administrator. Saying no, a broken download or no network leaves the running game as it was.

- **A click, not silent.** The game sits in Program Files (hosting needs the firewall rule), so Windows asks for permission on every update; a prompt nobody asked for at start would be worse than a button.
- **Only a copy the installer put there** (its uninstaller is beside the game) replaces itself. An export folder gets the link; a dev build never asks.
- **Never over a match.** A download that ends during a match waits for a click on the menu.

**Limits.** The checksum catches a broken download, not a hijacked GitHub account: the installer is not code-signed. Copies up to 0.3.0 have no updater and need one install by hand.

**Alternatives.** Installing per user without the prompt (loses the firewall rule, and moves everyone's install); an updater library such as Velopack (a dependency and a new package format for what the Inno installer already does); a separate launcher.

## Large TSD instead of the map (2026-12-21)

**Owner's ask.** Cut the "starting screen" radar (the full-screen map) completely; its hotkey enlarges the TSD to most of the screen, where bandits can be designated. Remove sending teammates to positions and the high/mid/low logic.

**Calls.**
- The player keeps flying while the TSD is large. The map had an autopilot flying the order; with no orders there is nothing for it to fly.
- The gun button picks the bandit. It is the button under the finger on both mouse and controller, and the gun is off there, so picking never fires. The look stick is the cursor, since the other stick is flying.
- Bot wingmen keep flying formation on the person leading them, as they did by default, and break off to fight as before. It is a fixed `LeaderId` now, not an order.
- "High/mid/low" is the player's altitude choice. The enemy bots' team plans, some of which come in high or low, stay: they are how bots vary their approach, and the strategy matrix is measured on them.
- Protocol 14: orders left the client's packets and the snapshot envelope. Everyone in a game needs the same build.

**Alternatives.** Holding course while the TSD is large (safer, but it hands the jet over in the middle of a fight); snapping the cursor from bandit to bandit on the controller (Tab/RB already does that).

## 2026-12-21: Fuel is cut; the HUD shows your own threat

**Decision (owner).** "Let's just cut it. If using burner already increases your threat, then we can take fuel out. We can visually see afterburner kicking in. So we don't really need any help or text about being in burner. We probably just need some way to visually see what our threat is." Supersedes "fuel is the clock" (2026-12-10) and the fuel-burn entry (2026-12-13, #114).

**What went.** Burn, bingo, flameout, the bots' fuel rules, the fuel fields in the airframe, snapshot, debrief and harness, the `Dry` harness jet and the sim spec's `fuelFlow` key, and on the HUD the power and fuel bar, BINGO FUEL, NO FUEL and FLAMEOUT.

**Calls (agent).**
- *Weight.* The 1,500 kg a jet started with is folded into its mass (`Airframe.EmptyMass` 7,600 → 9,100 kg), so both jets, their EM diagrams and the balance measured on them stay what they were at the start of a match. Jets no longer get lighter late in a fight. The dev menu's value has a new name, so a saved override of the old one is not applied to the new meaning.
- *What "my threat" is.* The most threat a missile fired at you this moment would carry (`Aircraft.ThreatOnMe`): your base threat, plus what an armed enemy with its seeker on you has built. It counts only enemies your team can see. Heat-seekers give no warning, and the threat design turned down a warning of an unseen enemy building threat, so sneaking up still works. A client works it out from what the snapshot already carries.
- *How it looks.* A thin arc under the jet's tail, no number and no label, nothing at 0; amber, then red past the good-shot line, on the same scale as the shot bar. It fills from the left because a first version that grew from the middle hid behind the burner's flame.
- *Protocol 15.* A jet's state changed shape; 14 is the large TSD's.

**What it costs.** Flying efficiently no longer buys flight time; its reward now is speed, height and a low threat. The ring alone ends hiding, and it does between bots (strategy.md round 21: timeouts under 1%). A lone pair that can't finish each other now runs to the 8-minute backstop, where a dry tank used to end it: 1v1 bot draws 2% → 4%.

**Alternatives.** Base threat alone (says nothing the flame doesn't); every enemy's built threat, seen or not (gives away a jet sneaking up); a bar or a number (the owner cut those the same day).

## 2026-12-21: Esc opens one menu on every screen, and the debrief opens clean

**Decision (owner).** "Esc should pull up a master menu from every screen (so we can restart or quit game)." "Debrief should start with all screens deactivated by default."

**Calls (agent).**
- **Every screen means every screen**, Settings and Keybinds included, so Esc no longer goes back. Back is Backspace, B or the button on screen; the menu also has the way out. Esc still only cancels while a key is being bound, and on the dev sliders it closes them and shows the menu.
- **Controller: Start everywhere.** It was Fly on the front page and Fly again on the results; both move to X, so Start never launches a match on one screen and opens the menu on another. A saved `keybinds.cfg` from before is moved over the same way on load.
- **Online the match goes on** under the menu, as it did under the pause screen. Only the host can restart, and it restarts for everyone; a friend's menu says so.
- **Quit game asks nothing further.** It is last in the list and the first line (back) is lit when the menu opens.
- **The debrief's switches** (values by the jets, event log, EM diagram) start off, for a friend watching too, since the host's switches are mirrored. The jet list and the timeline stay: they are the controls, not overlays.
- The flight test's "quit when paused" key is gone; its menu has Main menu.

## 2026-12-21: The game shows its version and starts updates by itself

**Decision (owner).** "At a glance, you can tell what you've been updated to, so we know if you're on the same version as your friends." And yes to the update starting by itself when the game opens. This replaces "a click, not silent" in the self-update entry above; everything else there stands.

**Version (agent).** Under the title of the main menu, the join screen and the lobby (it had moved to Settings with #154): "Version 0.4.0", or for a build from source "Dev build", its commit's date and hash, so the two can't be mistaken. The lobby says it is the same for everyone there, which holds because the host refuses any other build (#128); a refused friend and the host already read both versions and who is behind.

**Update at start (agent).**

- **Only from the front menu.** If the player is anywhere else when the answer or the download arrives (a match, a lobby, the join screen, the Esc menu), nothing starts and the menu keeps a button. A lobby never installs, clicked or not.
- **Nothing can begin under the installer.** While Windows asks, the game shows only that and takes no input, because the installer closes the game after a Yes.
- **Once per release.** The version is written to `user://update-tried.txt` before its installer starts; that release is not started by itself again. So a No is respected, and a release that fails to install, or installs but still reports the old version, can't loop. If the file can't be written, the update waits for a click. A failed download doesn't count.

**The permission prompt stays.** Installing per user would avoid it, but loses the firewall rule hosting needs and moves everyone's install: the owner's call, not taken here.

## Large TSD while spectating (2026-12-21)

**Owner's ask.** With the map gone a shot-down player had no overhead view; he wants to open the TSD while spectating.

**Calls.** Same key, centred on the jet being watched, heading up like in flight. It always shows the player's own team's picture: a dead player online can talk to his team, so the display must not add to what they know. So while an enemy is watched it is centred on a team-mate still flying (named at the top): centred on the enemy, the range rings and team-mates would plot him even when nobody holds him. (The spectator camera can already follow an enemy, with the tags of what he sees; that is as it was.) Nothing can be designated, so the mouse keeps turning the view. Getting shot down closes the display, as before, so the kill is seen.

**Alternatives.** A north-up view of the whole arena (loses the link to the jet on screen); the watched enemy's own picture (gives away what his team knows).

## 2026-12-22: The final kill plays again in slow motion

**Decision (owner).** "After the last kill, can it just show like a slow motion replay of the last couple seconds leading up to the kill?"

**Calls (agent).**
- *Its own tape, not the match recording.* The recording holds inputs, so seeing the end means flying the whole match again, and a friend would first have to download it from the host. The last 7 s of snapshots are already there on every copy, so it starts at once, needs no new packets and no protocol change, and a skip is private.
- *Which endings.* A jet shot down, a mid-air (both jets in the picture) and a crash. Not a timeout (no kill) and not the SAM ring, where a jet just bursts with nothing coming at it.
- *The camera* looks past the victim at the shooter, since that shows both at any range; the usual alternative, behind the shooter, loses the victim in a missile kill from kilometres away.
- *The victim is shown where the shooter saw it.* A friend's rounds are hit-tested against the jets as he saw them (lag compensation), so by the host's clock they would pass behind the jet that blows up.
- *Skip is Enter or X*, not the trigger or Space: those are often held when the match ends.
- *A friend's replay is not cut short* when the host opens the debrief early; it opens when theirs is done.

**Owner's note, 2026-12-23.** "Why is the jet in the final kill replay so big? It's not the normal size. All the jets in that replay seem too big." Jets more than 110 m from the camera had been drawn as large as at 110 m (up to 25 times life size for a shooter 2.7 km off), and the camera stood close to the victim. Now nothing is enlarged, the camera stands 70 m off instead of 46 m, and the shooter's name marks where he is. Not a narrower view: the victim and the shooter must both fit in it. The debrief still enlarges far jets, on purpose: it is a map to read, not a film.

**Alternatives.** Building it from the debrief (a wait, and online a download); slowing the live match down as the kill happens (nobody knows it is the last kill until it has happened, and it would slow everyone).

## Stall horn only with the limiter off; a quick stall (2026-12-22)

**Owner's asks.** After flying main with a controller: the horn sounds on a plain full pull, and "I should only get that when I'm doing G override". And the stall "is a little janky": it should "immediately drop the wing, put you into a nose down and then you should be able to recover pretty quickly after that". Both replace parts of "Stalls warn early" (2026-12-15).

**Cause of the horn.** Not a flight problem: the limiter holds 24.2° at most, for both jets at every speed, and never reaches the 27° stall. The horn started at 21°. The keyboard's plain pull stops at the buffet (12°), so only the stick heard it all the time.

**Calls (agent).**
- **The horn is gated on the switch, not moved past 24°.** Moved, it would warn 3° before the stall instead of 6°, less than the override needs.
- **A jet that runs out of speed with the limiter on (under about 40 m/s) stalls silently.** That is the ask as worded; STALL and LOW SPEED on the HUD still say so.
- **The nose falls toward the ground, not toward the jet's belly.** A push in the jet's own axes points a banked jet at the sky or the horizon; this gives the same picture from any bank. Sideslip no longer rolls a stalled jet, which carried the wing drop on to inverted.
- **Control comes back on small alpha and sideslip, not on speed.** Waiting for 2.4 times the stall speed was most of the old stall: seconds of flying nearly level with a dead stick. On alpha alone the hand-back skidded and jolted to -1.5 g.
- **Holding the pull no longer holds the stall.** Holding the limiter off too stalls it again about once every two seconds.

**Bots.** Harness `-- 20` before and after: no differences (bots never over-pull). **Protocol 16**, as both ends must fly the same airframe numbers.

**Alternatives.** Shortening the old stall's timer only (the nose still rose first and ended level); a scripted roll and pitch (not physics, and online and replays would need to carry it).

## 2026-12-22: Guns hit half as hard, and damage shows as smoke

**Decision (owner).** A kill should take about twice as many gun hits as before, with everything else about the guns the same, from every side (he considered softer hits from the front and dropped it). Every hit makes the jet smoke a little more.

**Calls (agent).** `GunDef.Damage` 25 → 12.5: eight hits. Damage rather than more health, so a missile near miss hurts as much as it did. The F1 Gun page's "Damage per hit" now steps by 0.5. The smoke is drawn from health rather than counted hits, so a missile's near miss smokes too, and since every snapshot already carries every jet's health this changes nothing in the network protocol (a build only plays with its own build anyway). Older replays refuse to play, as after any change of a default.

**Measured** ([strategy.md](strategy.md), round 22). In the game's own 1v1 the jets' balance is unchanged, head-on gun kills halve as a share (29% → 14%), the median match goes 153 → 199 s and draws 4% → 7%.

**Alternatives.** Softer from the front only (owner dropped it); a damage bar or text (he had the hull bar removed the day before).

## Camera zoom (2026-12-22)

**Owner's ask.** Some way to zoom out a little, and to change how zoomed in the view is.

**Calls (agent).**
- **Distance, not field of view.** Both were rendered at the same frozen moments. Moving the camera back shrinks only the player's own jet: an enemy at 1,000 m looks the same size from 24 m or 90 m behind. A field of view 25° wider shrinks everyone by over a third, and far enemies are small already.
- **36 m by default (was 24), 16 to 90 m.** At 36 m the jet looks about 60% of the width it did; at 90 m about a fifth, still readable as a jet and its bank.
- **The wheel in flight**, a tenth per notch, and the D-pad up and down that already zoom the large TSD (which keeps them while it is open). It is one setting with the Settings slider. The dev menu's camera distance slider is gone: two saved copies of one number would fight. The flight test takes the wheel only, as its D-pad has other jobs.
- **Marks at the target's range.** The camera sits above the jet (a fifth of the distance), so marks drawn 3,000 m out sat above a target 500 m away: about 0.4° from 24 m back, 1.4° from 90 m. With an enemy in gun range the nose, flight path and pip are drawn at its range.
- **The whole Settings page is remembered.** Sensitivity and the inverts were lost at each launch; they are saved with the distance.

## 2026-12-22: Bots fly the circle their jet is good at

**Owner's ask.** "Exaggerate what each jet is good at": the radius jet burns its energy for a tight circle and a shot, the rate jet keeps its energy and wins the long two-circle fight. His ideas in it: the radius jet takes the limiter off in the first one-circle turn, and jets arrive at the speed of their best 180.

**Calls (agent).**
- **Bot flying only.** No jet number and no rule changes. Two jets of one type fight as before (`Matchup` reads them even), so the harness modes that fly the base jet don't move.
- **Arrival speeds are the best 180's.** On the jets' own lift, drag and thrust at 4,000 m, the quickest level 180 starts at 1.3 x best turn speed for the rate jet (7.1 s) and, with the limiter off, 1.8 x for the radius jet (6.4 s; 7.8 s from 1.4 x with it on). The search had landed on the same speeds.
- **`BotStyle.OwnCircle`** turns it off, for the harness to fight the bots from before.

**Measured** ([sims/balance-benchmark.md](sims/balance-benchmark.md), 9,000 fights, before → after): rate jet 29% → 50% overall (goal 50%) and 32% → 67% ±2 of two-circle (goal 70%), radius jet 74% → 68% ±2 of one-circle (goal 70%). With nothing set, the rate jet wins 28% → 48% and first passes go two-circle 18% → 49% of the time.

**What it costs.** With nothing set, head-on kills go from 15% to 63% of gun kills. The bots are not stronger: with each side's jets drawn at random, against the bots from before they win 47% (1v1), 46% (2v2) and 47% (4v4) of decided matches, 800 a size (±4). They balance the jets; they don't beat the old bots. Ground crashes stay at 0 to 2 in 800.

**Tried and dropped** (sim only, 400 to 2,000 fights each): fewer gun hits to kill, a higher g limit, a bigger wing for the radius jet, and more induced drag (which does nothing at a full pull) did not widen the gap between the two kinds of fight. Less drag in a hard turn for the rate jet was the strongest number (84% of two-circle) but cost the radius jet its one-circle fights (41%).

## 2026-12-22: Balance goals now 50/50 and 70/30

**Decision (owner).** Over all fights the two jets still win 50/50, but each jet's own kind of fight is now 70/30: the rate jet wins 70% of two-circle fights, the radius jet 70% of one-circle fights (this replaces 80/20, set earlier the same day).

**Why.** In the sim, bots that fly to their jet's strength reached 65% and 62% at best, and changes that raised one side mostly lowered the other. The aim is now values that widen the gap between the two kinds of fight, not ones that make a jet better everywhere.

**Measured** on the game as it is ([sims/balance-benchmark.md](sims/balance-benchmark.md)): rate jet 29% overall (goal 50%), 32% ±2 of two-circle (goal 70%), radius jet 74% ±2 of one-circle (goal 70%, met). The benchmark itself is unchanged.

## 2026-12-22: Balance goals 50/50 and 80/80, a benchmark for them, and a picture on every sim report

**Decision (owner).** Over all fights the two jets win 50/50; the rate jet wins 80% of two-circle fights and the radius jet 80% of one-circle fights (this replaces 70/30). To test it, 3,000 1v1s set to each kind of fight, and the balance picture with every sim run.

**Calls (agent).**
- **Only the first turn is set.** The bots, jets, weapons, spawn and ring are the game's. The steering is one harness-only field (`BotBrain.SetTurn`, 0 in the game) that the harness sets at the first pass and clears after 90° of turn.
- **By the way round, not by toward or away.** From opposite headings, both jets turning toward each other's side go the same way round, and so do both turning away; one-circle needs one of each. The old `circle` rule asked both to turn away for one-circle, and got it 56% of the time.
- **90° of turn.** On 600 fights a row, 60° and 130° were obeyed about as often (81 to 86%). The two-circle share did not move (30%), the radius jet's one-circle share ran from 79% down to 70% (74% at 90°), so that number leans on the choice by a few points.
- **Scored on the fights that went as set** (84%), with the share of all of them beside it.
- **SVG written by hand, PNG by an installed browser.** A drawing package would be a new dependency with its own fonts and native files. The SVG is the kept picture; the PNG is for a chat.

**Measured** ([sims/balance-benchmark.md](sims/balance-benchmark.md), guns at 12.5 a hit): rate jet 29% overall (goal 50%), 32% ±2 of two-circle (goal 80%), radius jet 74% ±2 of one-circle (goal 80%). With nothing set, 18% of decided fights start two-circle and 75% one-circle.

## The debrief's follow view is the player's HUD (2026-12-22)

**Owner's ask.** No clouds in the debrief's top-down view, and "on the follow view, can it just be what that player would have seen in their HUD?"

**Calls.**
- **It replaces the old follow view.** No names, paths or kill marks over it, and no orbit or zoom while the jet flies: the player's own look is played back. Values, log and EM diagram still switch on over it.
- **The whole screen, shrunk,** not the HUD laid over a full-size picture: the jet list and the timeline would cover the player's feed, stores and TSD.
- **Only what is known.** Where a player looked, their camera distance and what they had designated are now recorded; the rest is worked out from the match. A bot gets straight ahead and nothing designated, and the bar says so, rather than a guess at a target. What a player watched after being shot down isn't recorded, so a downed jet keeps the old outside camera.
- **Friends send their look to the host** (protocol 17, replay format 7). Costs 1.3 KB/s up per friend, and everyone needs the same build, as always. Replays from before don't open.

**Alternatives.** Recording each player's screen or HUD values (large, and a second truth beside the match); following the host's look for everyone (wrong for every jet but one).

## 2026-12-22: Free for all

**Owner's ask.** "We also need every man for themselves version put into the game. So it's just a free for all."

**Calls (agent).**
- **Last one flying wins, no respawns.** *Superseded by 2026-12-30, "Free for all: respawns, first to 5 kills".* The game is elimination everywhere else, and missiles, damage and the SAM ring are balanced for one life. Out of time, the survivor with the most kills wins, so hiding to the end doesn't pay against someone who fought.
- **Each jet is a team of one,** rather than a friendly-fire switch on two teams: every rule that asks "is it on my team" already gives the right answer, and team matches fly exactly as before (`BalanceHarness -- 20` is byte for byte the same).
- **3 to 8 jets.** Two is a 1v1; eight is the most the netcode seats.
- **A circle start, places drawn from the seed,** so nobody starts behind anybody and friends who join one after the other aren't always neighbours.
- **A colour each, not all enemies red.** With no teams, red says nothing; who is who is what a player wants to know.
- **A spectator's large TSD centres on whoever is watched.** The team-match limit protects what the other team doesn't know; here a downed player has no team to tell.
- **Protocol 18, replay format 8:** the size travels in the lobby, the LAN reply and the match start, and a missile's team takes three bits. Everyone needs the same build, as always; older replays don't open.

**Alternatives.** Respawns with a kill target (a different game: needs spawn safety and rearming rules); a separate mode menu (one more page before flying).

## 2026-12-22: Limiter off pulls past the g limit; hard turns shake missiles off faster

**Owner's ask.** High-g turns should eat threat a little faster, and "we should be able to take off that G limiter and really pull hard... trade energy for turns. And kind of bleed energy to eat away at that threat." Fast, the switch did nothing. This reverses the 2026-12-12 call that kept the g limit on.

**Calls (agent).**
- **1.5 times each jet's own limit** (`FlyByWire.OverG`), not a fixed g, so the rate jet stays the harder puller. It is on the F1 Feel page.
- **Only to the 24° alpha limit while fast.** With the alpha limit open too, the extra g would stall the wing at once from up to 1.2 times the corner speed. Held until the speed is gone it still stalls, with the horn first: that is the price of holding on too long.
- **No made-up energy cost.** The 2026-12-12 worry was a free better turn. Since #116 the wing's drag climbs steeply with the pull, and the measured cost is real: 1.5 s from 260 m/s costs the rate jet 820 m of energy height against 49 m on the limiter.
- **Turn drain 0.3 to 0.4, energy drain 0.25 to 0.35.** A full pull on the limiter takes about a third more threat; a gentle turn, about a point more in 3 s. Raising the energy drain alone left the radius jet, which bleeds little on its limiter, almost unchanged.
- **Protocol 19:** both ends must fly the same jet.

**Measured** (balance benchmark, 9,000 fights before and after; bots don't use the switch, so this is the drain alone): rate jet wins 30.5% of decided fights before and 30.7% after, 32% and 32% of two-circle; radius jet 74% and 74% of one-circle. Missile kills 2,025 to 1,956 (-3%).

**Alternatives.** Bots using it when defending a missile (they defend at corner speed, where it stalls them, so they would need to come in faster: a follow-up once the owner has flown it). A threat bonus above some g (a new rule for what energy already does).

## 2026-12-22: Over-g slowly blacks out the screen

**Owner's ask.** "Over G should start blacking out the screen slowly too."

**Calls (agent).**
- **Measured against the jet's own limit,** not a fixed g: the radius jet's over-g (9.75) is under the rate jet's ordinary limit (10.5), and the ask is about going over.
- **From the edges in, 3 s to black, 1.5 s to clear** (10 s since 2026-12-25, below). The rate jet runs out of speed after about 2.5 s from 500 kt, most of the way dark; the radius jet can hold it long enough to go black.
- **The HUD stays on top.** A defending player still sees the missile's bar and the speed, so the price is losing sight of the fight, not of the instruments.
- **Sight only.** No loss of control, so nothing new in the sim or online.

**Alternatives.** Passing out at full black (takes the jet away from the player: not asked); state in the sim (would have to travel in snapshots for something only one player sees).

## 2026-12-22: The missile's time marker runs right to left

**Owner's ask.** "The missile inbound timer needs to run right to left so it's moving the same way as the decaying threat."

**Calls (agent).**
- **It starts at the threat the missile first showed, not at the bar's right end.** The bar is 130 points long and most shots carry far less, so a plain mirror would put the marker well past the red at launch and read as beaten before the player had done anything. Started together, the two race to the left end: red short of the marker is on pace to be gone before impact, red past it is not.
- **The burner's flashing edge is fainter** (at most 55% solid, was 100%): at full strength it looked like more threat, past the marker, just where the two are compared.
- **Drawn only.** Snapshots don't carry the starting threat, so the HUD notes it when the bar first shows. The debrief looks it up in its frames, so jumping into the middle of a shot shows the same marker.

**Alternatives.** A plain mirror (above); sending the launch threat online (a protocol bump for one mark on the HUD).

## 2026-12-22: A tight formation is one dot on enemy radar

**Owner's ask.** Teammates in tight formation "should appear as a single enemy on the enemy radar", at the price of a mid-air risk; not "insanely tight", something "players should be able to kind of just manually hold", with an indicator. The first ground sweep about 10 s in, so people can form up or go high or low, and a clear altitude to drop off it.

**Calls (agent).**
- **200 m (about 650 ft), chained.** Each jet only has to stay near one other.
- **Eyes break it.** Inside 3 km an enemy sees every jet, and so does their team. At radar range it stays one, however long they look.
- **Radar only.** Seekers, missiles and warnings work on each jet as before. The lock box is drawn on the shared contact, or it would give the others away.
- **The contact is one of the jets,** not their middle, so it has a real speed and heading and can be designated.
- **Sweep floor 1,000 m to 5,000 ft, start height 4,000 m to 8,000 ft.** From the old start nobody could get under the old floor in 10 s. It is one number for "low": the airborne radar's short reach against low jets uses it too.
- **Bot wingmen close up** from 360 m to 145 m, so it works offline. In 60 one-minute flights behind a leader turning at random, none of 180 wingmen was lost, as before.
- **The countdown comes from the clock,** so it isn't sent online. Protocol 20: both ends must work out the same picture.

**Measured** (plans, 50 matches a pairing, before and after): at 2v2 the best plan wins 65% before and 66% after, and Low 30% both times. At 4v4 the best goes from 66% (Bait) to 70% (Cap), and Low falls from 28% to 22%, so going low still doesn't pay for bots. Bot teams with no person leading don't fly formation on purpose, so this measures the new heights and sweep, not the trick.

**Alternatives.** A tag with the number of jets (gives the trick away); a distance that grows with range, as real radar's does (harder to learn than one number).

## 2026-12-22: More mountains, and seven random start spots

**Owner's ask.** "We want a little more terrain... let the map be the map. But have starting position more randomized": pick six or seven starting positions, "and then we just randomly pick one."

**Calls (agent).**
- **One fixed map, more of it high.** Ground over 1,000 m goes from 12% to 23% of the map and peaks from 2,570 to 3,050 m, with valleys a few kilometres wide and some mountain islands. Starting at 8,000 ft, jets go over or round the highest peaks.
- **Seven spots, either end: 14 starts.** The spot comes from the match's seed, so nothing new is sent, but both ends need the same ground: protocol 21. Each spot was chosen for low ground (under 800 m) over both teams' first 5 km and high ground between them; TerrainTests holds that.
- **The map moves, not the arena.** The ring, the bots and the network all measure from the origin, so `Terrain.At` shifts where the heights are read from and the teams' line is turned round the origin.
- **Teammates 300 m apart, was 800,** so a tight formation can form before the first ground sweep. They now stand left to right as their team faces: red's order was mirrored, so its bots crossed to their places in the plan, and at 300 m they hit each other.
- **A match starts higher when a jet would begin over mountains,** everyone by the same amount. In a free-for-all the circle can cross them; teams only need it at a shorter start distance than the normal 30 km (F1), which the spots were not picked for.
- **The drawn ground was 25 m off the ground jets hit** (half a cell, from how a texture is sampled). Fixed: on steep slopes it was the difference between a pass and a crash.
- **The map and start distance stay as they are.** The owner wondered if the 10 s wait for the first sweep needs more room. Bot teams come within 8 km at 47 to 51 s on average and 36 s at the earliest twentieth, so 26 s or more are left after it.

**Measured.** Teammates colliding in 4v4 bot matches: 22 of 1,200 before, 2 of 800 after. The mountains made bots crash more (next entry) and favour the rate jet: it wins 53% of mixed 1v1 bot matches on main and 64% here (about 1,150 matches each), 50% with the ground flattened and 55% with it at half height. High ground takes away the height the weaker engine trades for speed. The owner chose to keep the mountains at full height and rebalance the jets afterwards (2026-12-22).

**Alternatives.** A new random map each match (the owner is happy with one, and a known map can be learned); a wider start (above).

## 2026-12-22: Bots go by their height above the ground

**Owner's ask.** "Bots need to pay attention to their AGL not MSL." The new mountains had radius-jet bots sinking into high ground.

**Calls (agent).**
- **Height is counted from the highest ground under the jet and along its path for the next 6 s** (`Autopilot.Room`), wherever a bot asks whether it is low: diving for speed, easing its pull, extending, unloading.
- **Plan and cruise heights are over the highest ground in the next 6 km** (`Autopilot.HoldHeight`), looked at every 100 m, not every 1,500 m, which could miss a ridge. Two stay absolute: flying level with a target, and a wingman on its leader. The sweep floor stays above sea level: it is a game rule.
- **No climb steeper than the speed can pay for.** Told to climb away from a slope, a slow jet stood on its tail at the alpha limit, bled from 80 to 35 m/s and sank into it. Below 0.6 of its best turn speed the climb is now held, and slower still it noses down while there is height to trade.
- **Slow jets turn toward lower ground sooner** (under 90 m/s, where a zoom gains little) **and use the burner** when slow within 500 m of the ground.

**Measured** (the game's bot matches on the new map with main merged in, the same fresh seeds before and after; jets that hit the ground): 1v1 30 to 15 of 2,000, 2v2 9 to 2 of 1,200, 4v4 14 to 1 of 1,600, free-for-all of eight 62 to 31 of 2,400. In all 1.6% to 0.7%. SAM ring kills went from 31 to 5.

**Alternatives.** Holding any slow jet to a shallow climb up to 0.7 of its best turn speed (it flew into slopes it could have climbed: four times the crashes); counting engine thrust into which hills it can climb (more crashes too).

## 2026-12-22: Balance back on the new mountains, with bot flying only

**Owner's ask.** Keep the mountains at full height and rebalance the jets afterwards, to 50/50 overall and 70/30 in each jet's own kind of fight.

**What was wrong.** The benchmark on the new map had the rate jet winning 69% overall. Most of it was one bot rule, not the jets: a jet below 0.6 of its best turn speed turned away from any ground within 3 km it couldn't zoom over, even in the middle of a turning fight. The radius jet fights slow, so near mountains it kept leaving its own circle with the rate jet behind it. It won about 65% of one-circle fights decided in the first minute after the pass and about 25% of those decided once the fight was down at the ground.

**Calls (agent).**
- **Slow bots look 1 km ahead for high ground, not 3** (`SlowEscapeRange`), about the width of a slow turn.
- **The climb of a slow jet is held to what its speed can pay for below 0.4 of its best turn speed, not 0.6** (`SlowClimbShare`; the burner near the ground starts there too). With the shorter look, this one keeps crashes down.
- **No burner while an armed enemy is behind with its nose within 20 degrees** (`BotBurnerOff`). The burner's base threat is 30 of the 35 a lock needs. Every tactics bot does it.
- **The rate jet leaves a slow tangle sooner:** inside 600 m and after 0.5 s, was 450 m and 1 s.
- **No jet number and no rule changes.**

**Measured** ([sims/balance-benchmark.md](sims/balance-benchmark.md), 9,000 fights, before → after): rate jet 69% → 51% overall, 76% → 64% ±2 of two-circle, radius jet 38% → 62% ±2 of one-circle. With nothing set the rate jet wins 67% → 48%. On 9,000 other seeds: 52%, 65%, 62%.

**What it costs.** One-circle draws go from 3% to 12% (they were 9% on the old map). Jets that hit the ground in the benchmark go from 57 to 82 in 9,000 fights; in 1,500 matches of 1v1, 2v2 and 4v4 with plans, 0 to 3 of 5,600 jets. The 70% goals are not met: both kinds are 6 to 8 points short.

**Tried and dropped** (sim only, 600 to 1,200 fights each): no slow-jet rules at all (57% overall, but several times the crashes); flying the plans 1,500 to 2,500 m higher or climbing into the first pass (a few points, and it takes the low plans off the deck); flares earlier (far fewer missile kills, hardly any change in who wins); breaking toward a jet that is lining up a shot; a gentler pull when low. Engine numbers move both kinds of fight together: the radius jet at 0.95 thrust gave 55 / 65 / 54.

**Test changed.** `RingTests` flew one Cap against Cap match and asked that it be decided. About 1 in 7 of those 1v1s runs out of time (40 of 300 before, 45 after), and its seed now does. It flies 12 seeds and asks that at least half are decided.

## Range is read off the TSD (2026-12-22)

**Owner's ask.** "Remove range from the HUD (just donut, no range) and instead label the TSD ranges better. We'll rely on the TSD to infer range." This replaces the 2026-12-17/19 choice to keep NM range beside the donut.

**Calls.** Range goes from the donuts, the edge marks and the designation arrow (LOST stays); the distance to the SAM ring stays, since it is not an enemy's. The TSD's rings sat at quarters of the scale (1.25 and 2.5 NM on the close ones) with one dim label, and the only other cue was the scale in the corner. They now sit at round distances, all labelled. The marks' area ends above the sweep line, which used to cover what was right behind.

**Enemies off the display.** The small TSD looks only a quarter of its scale behind, so in a turning fight an enemy a mile behind was not on it at all, and the HUD's edge mark was his only range. He now sits on the edge as a hollow mark with his range written. Scaling out to hold him instead was not done: the scale would flip on every turn of the circle.

**Ring numbers back to the old style (owner, same day, after seeing the merged pictures).** "The TSD range markers don't need to change (style) just need to get added to each ring." So each ring has the plain green number just above it, straight ahead, with no box, offset, NM or white flash, and the scale is back in the corner. The round distances and the marks off the edge stay.

**Against missile range.** A missile has no one range. From `MissileFlight.InRange`, both jets level at the same speed (350 to 640 kt), the target flying straight: from dead astern 3.2 to 4.6 NM at 5,000 ft, 4.2 to 5.3 at 13,000 and 5.7 to 6.6 at 26,000, more off the tail. Threat builds only inside 5.4 NM (10 km). So the rings give a rule of thumb (from behind, inside about 4 NM), and TONE · OUT OF RANGE under the seeker box stays the exact answer. No missile-range ring was added.

## 2026-12-22: A slow-down button

**Owner's ask.** "We need a cut power / idle / speed break button to slow down."

**Calls (agent).**
- **One held button does both:** idle, and a speed brake. Idle alone takes 15 to 26 kt off in 5 s at 1,000 m; with the brake it is about 140. Letting go returns to the throttle.
- **7 m² of drag, the same for both jets.** The old brake (removed 2026-12-06) was a drag coefficient of 0.09, which grew with the wing: it would stop the radius jet much sooner than the rate jet (300 kt after 4.8 s against 7.2). It also needed two inputs, idle and brake; this needs one.
- **C, and D-pad left.** C is under the thumb that holds the burner, so both can't be wanted at once and WASD stays free. D-pad left is for the thumb on the look stick; X would take the other thumb off the flying stick. It wins over the burner.
- **It shakes no missile off.** Energy bled takes threat off a missile, so holding the brake in a straight line would have been a free defence, stronger than a hard turn at high speed. The brake's own share is taken out; turning, climbing and pulling count as before.
- **Bots don't use it,** so the balance stands.
- **Throttle below -1 is the brake** (-2 is all of it), so the input packet, the recording and the prediction carry it as they are. The host used to clamp at -1, so the protocol goes to 22.

**Alternatives.** Idle only (barely noticeable); a toggle (easy to forget); a trigger for a partial brake (both are taken).

## 2026-12-22: The burner climbs and speeds up harder, and its threat has no early limit

**Owner's ask.** "Holding burner should be effective at gaining speed and altitude but you should continue to build heat / threat. There seems to be a limit right now." He had been in full burner and "could barely climb and gain speed". Straight into main; the numbers are to be tuned as we go.

**Calls (agent).**
- **More thrust only while the wing flies clean.** The burner was made weak when slow on purpose (#116), so that over-pulling costs speed. The new boost is for climbing and speeding up, and fades out before the buffet starts, so a hard turn pays as before. It is nothing standing still, so a jet can't hang on its burner, and nothing from Mach 0.75, so top speed stays.
- **Threat builds 5 a second while the burner is held, up to 150,** the most a missile can carry. It used to fill to 30 in 1.5 s and stop. Short bursts are now cheaper than before (2 s: 10, was 30), long burns far dearer (20 s: 100, was 30). It cools at 5 a second, as before.
- **The burner's feed to a missile in flight follows it:** 30 a second at 150, in proportion below (6 at 30, was 12).
- **The threat bars and the arc under the tail now run to 150** (were 130), so a full bar is still the most there is.
- **The seeker's heat is unchanged.** It only decides what a missile can see; threat is the number that says how dangerous a burn is.

**Measured** ([sims/balance-benchmark.md](sims/balance-benchmark.md), 9,000 fights, same seeds, before → after): rate jet 51% → 54% overall, 64% → 66% ±2 of two-circle, radius jet 62% → 59% ±2 of one-circle; nothing set 48% → 48%. Missile kills with nothing set 1,023 → 1,330 of 3,000 fights, draws 8% → 4%. Turning (4,000 m, default jet): full stick still bleeds 41 kt/s through the corner and settles at 12.3°/s; the best sustained turn is 18.3°/s at 205 m/s (17.9 at 180). No bot or jet number was retuned for it.

**Known gap: bots don't mind long burns.** They hold the burner 63% of the time (120 1v1s), as before, and now sit past 75 threat for 57% of it; the average shot at one leaves with 134 threat (46 before), nearly always a kill. They only come off the burner with an enemy already lining up behind them, too late to cool. Burning in bursts was the obvious next step; it was tried and loses (next entry).

**Alternatives.** More burner thrust at every speed (raises top speed, and makes hard turns free again); taking away the slow-speed loss (`StaticBurnerShare` 1: only 6 to 11% more climb at 300 kt, and it lets a jet hang on its burner).

## 2026-12-22: Bots keep holding the burner in a turning fight

**Decision (agent).** No burst rule for bots. The burner entry above named it as the next step; measured, it makes them worse.

**Why they burn.** In 300 bot 1v1s they are on the burner 7% of the time before the first contact, and 94% of it inside 1.1 km, where they spend half the match at about 0.7 times their best turning speed. They pull themselves slow and need the engine to keep turning. Threat reaches about 130 there, but a missile also needs the shooter behind them, so the speed is worth more than the risk.

**Tried** (against bots without the rule, same matches, sides swapped; 400 to 600 1v1s each, ±5; the bot comes off the burner at a threat limit and cools to a share of it):

| Rule | Wins | Time at 35 threat or more |
|---|---|---|
| No rule, both sides | 50% | 56% |
| Limit 20 to 80, whatever the speed | 33 to 43% | 4 to 53% |
| The same, but the burner is allowed below 0.5 to 0.6 of the best turning speed | 35 to 43% | 43 to 54% |
| The same, below 0.8 of it | 48% | 51% |
| Limit 30, burner allowed below 0.9 of it | 49% (1,500), 50% at 2v2, 52% at 4v4 | 52%; 37 → 29% at 2v2, 36 → 27% at 4v4 |

Cooling only with an armed enemy behind gave 37% without a speed exception and 48 to 53% with one, again with no less threat. The harmless rules hardly change anything, so none was kept.

**What it means for the game.** Between bots the burner in a slow turning fight is still close to free. Making it a gamble there takes a change to the numbers (faster build, a bigger feed, less thrust when slow) or bots that keep their speed; that waits for the owner's playtest of the new burner.

## 2026-12-22: Bot difficulty: Easy, Medium, Hard

**Owner's ask.** "Add a bot difficulty setting. Just easy medium hard."

**Calls (agent).**
- **One choice for every bot in the match,** wingmen included, where the match size is picked. The host's pick is everyone's. It is kept between launches (`settings.cfg`) and starts at Medium.
- **Only flying and shooting differ** (`BotLevels` in sim/Definitions.cs). Jets, weapons, damage and rules are the same at every level.
- **Medium is the bot from before,** unchanged, and is what every harness mode flies, so the jet balance numbers stand.
- **Hard** opens fire at up to three times the lead error, aims 0.54 s ahead rather than 0.9, and in a head-on pass shoots it out when its own gun is within 15 degrees instead of breaking off. It is always the steadiest and most watchful pilot.
- **Easy** pulls at most 4.5 g (all it has near the ground or to miss a jet), wanders three times as much in its aim, fires only once the gun has borne for 0.3 s, takes four times as long over a missile shot, notices missiles late twice as often, forgets its flares 4 times in 10 and never takes the g limiter off.

**Measured** (`BalanceHarness -- levels`, the game's own matches, each seed from both sides; 600 a pairing at 1v1, 200 at 2v2 and 4v4; share of decided matches):

| | 1v1 | 2v2 | 4v4 |
|---|---|---|---|
| Hard beats Medium | 83% ±3 | 84% ±5 | 87% ±5 |
| Medium beats Easy | 84% ±3 | 77% ±6 | 78% ±6 |
| Hard beats Easy | 95% ±2 | 91% ±4 | 88% ±5 |

With the new burner in. Easy bots hit the ground in 8 of 600 1v1s against Medium (Medium: 4). How the levels feel against a person is for a play-test.

**Tried** (1v1, 400 matches each against Medium, before the new burner): quicker missile shots, quicker reactions, perfect aim steadiness and never missing a missile each changed nothing (49 to 52%), and the best pilot of the old random draw won 44%. The gun decides these fights: a wider firing cone alone gave 62%, not jinking 63%, aiming less far ahead 60%, all three 86%. Without the wider cone and the jink rule the bots had no better pilot in them. A bot that never jinks scored the same as the 15 degree rule, which keeps the jink for when its own gun is no use.

**Alternatives.** Making Hard the default bot (it would undo the balance work: the jets were tuned with Medium). A level per team or per bot (the ask was one simple choice).

## 2026-12-22: Guns half as strong again: sixteen hits

**Decision (owner, from play testing).** "Guns are still too strong, let's double the required hits again."

**Calls (agent).** `GunDef.Damage` 12.5 → 6.25: sixteen hits, from any side. Ammo (300 rounds), missiles and bots are untouched. The F1 Gun page's "Damage per hit" steps by 0.25. The damage smoke needed no change: it is drawn from health, so two hits now look as one did, the first hit is a slightly fainter wisp, and it builds in sixteen steps instead of eight. The harness no longer holds its own copy of the number: a sim spec that leaves out `gunDamage` flies the game's, and the balance benchmark leaves it out.

**Measured, bots.** Balance benchmark ([sims/balance-benchmark.md](sims/balance-benchmark.md), 9,000 fights, eight hits → sixteen):

| | Eight | Sixteen | Goal |
|---|--:|--:|--:|
| Rate jet, all fights | 54% | 57% | 50% |
| Rate jet, two-circle | 66% | 66% | 70% |
| Radius jet, one-circle | 59% | 53% | 70% |
| Rate jet, nothing set | 48% | 51% | 50% |
| Head-on share of gun kills, nothing set | 60% | 44% | |
| Gun kills : missile kills, nothing set | 1,528 : 1,330 | 616 : 2,042 | |
| Draws, nothing set | 4% | 11% | |

The game's own bot matches, any two jets (800, 400 and 200 matches, same seeds):

| | Draws | Median length | Gun : missile kills |
|---|--:|--:|--:|
| 1v1 | 8% → 18% | 193 → 256 s | 421 : 301 → 173 : 464 |
| 2v2 | 4% → 6% | 126 → 136 s | 285 : 593 → 139 : 729 |
| 4v4 | 2.5% → 3.5% | 139 → 151 s | 380 : 628 → 217 : 778 |

**Nobody runs dry.** A bot fires 15 to 19 of its 300 rounds a match with eight hits and 17 to 22 with sixteen. The draws are matches that reach the 8-minute limit because bots get few hits, not because they are out of rounds, so more ammo would not help.

**Guns-only fights drag.** Two bots with only guns, started in a turning fight, ended with no kill in 11 of 120 fights at eight hits and 51 of 120 at sixteen (median 151 → 364 s). That is what a match becomes once the missiles are spent. The test that guards bots against circling forever (`GunsOnlyTurningFightsEndInAKill`) failed on it (3 of 12 past 400 s, one allowed); it now flies eight-hit guns, so it still checks the bots' turning at the same bar but no longer the game's own gun.

**Bot levels still differ, a little less at the top** (`levels 200`; eight hits from the entry above → sixteen, share of decided matches):

| | 1v1 | 2v2 | 4v4 |
|---|---|---|---|
| Hard beats Medium | 83% → 75% ±6 | 84% → 71% ±6 | 87% → 73% ±6 |
| Medium beats Easy | 84% → 84% ±5 | 77% → 73% ±6 | 78% → 74% ±6 |
| Hard beats Easy | 95% → 92% ±4 | 91% → 82% ±6 | 88% → 81% ±6 |

**Alternatives.** Raising the test's limit (hides later bot regressions); more ammo or better bot gunnery to win the kills back (the owner asked for weaker guns; his to choose after flying it).

## 2026-12-22: Send feedback from the game

**Owner's ask.** "Can we add in-game feedback somehow that would post to GitHub or somehow get back to us?" He chose a small relay over opening GitHub in the browser, so friends need no account and stay in the game.

**Calls (agent).**
- **A Cloudflare Worker holds the GitHub key** ([tools/feedback-relay](../tools/feedback-relay/README.md)). A key in the game could be read out of the download. The Worker is one file with no packages, on the free plan.
- **It is on the Esc menu,** so on every screen, and offline the match waits while you type. It isn't shown when there is no relay address (`Feedback.RelayUrl`); the owner's relay went live the same day.
- **While the box is open the keyboard only types** (`Keybinds.Typing`, checked where every bind is read), except Esc, which goes back to the menu. A controller gets five ready-made notes, as it can't type.
- **What goes with a note is shown before it is sent:** build, screen, match size, bots and their level, jet, time and frame rate. No name, address or file path.
- **A note is never lost:** a failure says so and keeps it, also after quitting. Sending the same note again makes no second issue.
- **Feedback is an outsider's text.** GitHub shows it as the owner's, as his key posts it, and agents act on what the owner writes. So each issue says who wrote it, has its own label and title, and CLAUDE.md has the rule. **The owner chose this public repository** over a separate private one, so everything is in one place; the box tells the player that anyone can read the note.
- **The hourly and daily limits are counted from the issues,** so they need no storage and hold for everyone together. Someone could use up a day's 60 and block the rest; that is better than thousands of issues.

**Alternatives.** Opening a filled-in GitHub page (needs an account, leaves the game); a Discord webhook in the game (the same leaked-key problem).

## 2026-12-23: Art assets are allowed

**Owner's call.** Michael revoked the "no art assets" rule: "I don't see any reason not to have assets." It came from the free realistic jet models found on 2026-12-12 having unclear licences, and from code-built meshes keeping the repo self-contained. This replaces "No art assets stands" in the 2026-12-12 entry on the jets' look.

**What stays.** The repo is public and the game is shared through GitHub releases, so a file goes in only if we may pass it on. Each asset's source and license are written down here when it is added. "No new scenes unless unavoidable" stands.

## 2026-12-23: The two jets are drawn from model files

**Owner's call.** The rate jet is the F-16 again and the radius jet the F/A-18 Super Hornet (they had been a Mirage 2000 and an F-16 since 2026-12-12), from two STL files he supplied. How the jets fly is unchanged.

**Source and license.** The files are `F16STLV2.stl` (rate jet) and `F-18 - no gear.stl` (radius jet; its shape is the two-seat F/A-18F). Michael said on 2026-12-23: "These models are unlimited use. Both can be used in game." Where he got them is not recorded yet. The STLs themselves are not in the repo, only what is made from them.

**Calls (agent).**
- **Our own small file, not glTF.** `tools/JetModels/build.py` turns the STLs into `game/models/f16.jet` (42,000 triangles, 0.5 MB) and `f18f.jet` (24,000, 0.4 MB): scaled to the real length, nose forward, split into airframe, glass, flaperons, tails and rudders, each face given a paint class. An STL has no parts or colours, so a script had to do this anyway. The game reads the bytes with `FileAccess`, so nothing has to be imported in the editor first; `export_presets.cfg` names `*.jet` so exports carry them.
- **Mid-airs follow the new shapes.** The same script writes the hulls (`sim/flight/JetHullModels.cs`), and JetModelHullTests fails if a model and its hull part ways. That changes when two jets touch, so the protocol is 25.
- **The code-built jets stay until Michael has flown these.** Going back is one line per jet: `Look` in `AircraftDefs`.

**Alternatives.** Reworking the code-built Super Hornet to his reference picture was done first and dropped when he offered the files, which match the picture more closely. An F-18 from MakerWorld was looked at and not used: its license limits sharing.

## 2026-12-23: 25 gun hits to kill

**Decision (owner).** "Make it require 25 hits please", the day after sixteen.

**Calls (agent).** `GunDef.Damage` 6.25 → 4. The smoke is drawn from health and scales by itself. Before and after numbers are with the next entry on the gun.

**Fixed on the way.** The debrief flew a gun round on through a ridge and showed it again on the far side: `RoundTrack` checked for the ground only at the moment shown, not on the ticks between. It now stops at the first tick in the ground, as flares did. A seeded test match hit the case once the damage changed.

## 2026-12-23: Unlimited gun rounds, and an overheat after 60

**Decision (owner).** Unlimited gun rounds, with fewer rounds needed to overheat.

**Calls (agent).** `GunDef.SecondsToOverheat` 4 → 2 s: 60 rounds instead of 120 (the owner gave no number). `GunDef.Rounds` 300 → 0, which now means no drum. Cooling is unchanged: a gun that overheats is out for 2.8 s, until it is back at 30% heat. The HUD shows GUN and its heat bar without a count. The F1 Gun page keeps both numbers, "Seconds to overheat" now in steps of 0.25 (7.5 rounds), and "Rounds in a match" sets a drum again when it is not 0.

**Measured, bots: 16 hits, 300 rounds and 4 s before; 25 hits, unlimited and 2 s after** (both 2026-12-23 changes together). Balance benchmark ([sims/balance-benchmark.md](sims/balance-benchmark.md), 9,000 fights each):

| | Before | After | Goal |
|---|--:|--:|--:|
| Rate jet, all fights | 57% | 58% | 50% |
| Rate jet, two-circle | 66% | 66% | 70% |
| Radius jet, one-circle | 53% | 50% | 70% |
| Rate jet, nothing set | 51% | 54% | 50% |
| Draws, nothing set | 11% | 15% | |
| Gun : missile kills, nothing set | 616 : 2,040 | 227 : 2,325 | |
| Head-on share of gun kills, nothing set | 44% | 32% | |

The game's own bot matches, any two jets (800, 400 and 200 matches, same seeds):

| | Draws | Median length | Gun : missile kills |
|---|--:|--:|--:|
| 1v1 | 19% → 26% | 252 → 275 s | 170 : 457 → 53 : 512 |
| 2v2 | 7% → 9.5% | 136 → 143 s | 136 : 727 → 77 : 775 |
| 4v4 | 4% → 6.5% | 152 → 168 s | 211 : 773 → 156 : 816 |

**All of that is the 25 hits.** Flown with 25 hits and the old drum and heat, the draws come out the same to within a match. Bots fire about 20 rounds a match in short bursts and almost never overheat (0.01 times a 1v1 match, 0.22 a 4v4), so bots cannot show what the 60-round limit does to a person who holds the trigger.

**Guns-only fights rarely end.** Of 120 guns-only turning fights, 91 end with no kill (51 at 16 hits, 11 at eight). Once the missiles are gone, two bots mostly fly to the time limit.

**Bot levels** (`levels 200`, share of decided matches, 16 hits → 25): Hard beats Medium 75% → 61% ±7 at 1v1, 71% → 63% at 2v2, 73% → 64% at 4v4. Medium beats Easy 84% → 83%, 73% → 70%, 74% → 70%. Hard's edge was its gunnery, so it fades with the gun.

## 2026-12-23: The start screen explains the game, and a donut's size is its distance

**Owner's ask.** A start screen that tells a new player at a glance how the game works, with simple infographics, among them how to read the speed donut; and a donut that is very small beyond some distance, then grows just enough to compare two at a glance. He wants to play with the sizes. Tried on the branch `clear-rules`; merged the same day at his word.

**Calls (agent).**
- **The pictures are on the front page itself,** not behind a How to play button: a friend's first screen is that one. The match choices and buttons moved to a column on the left; the EM diagram stays under them.
- **Six pictures** (four since 2026-12-24, see that entry)**:** winning and the SAM ring, the donut, one circle or two, missiles, the gun, shaking a missile off. They use the HUD's own marks, take their numbers and key names from the game, and draw jets as plain darts, so new jet models don't touch them. Left out: ground radar sweeps, formation, the limiter and the stall (Settings has a few lines on hiding).
- **The jet buttons show each jet from above** (owner's ask, same day): outlines traced from the F-16 and F/A-18F model files (`tools/JetModels/outline.py`), both to one scale. The circle picture is headed "Fight your fight" (his words) and plays one-circle and two-circle flow, drawn after two pictures he sent.
- **Donut size follows a power of distance,** so the same ratio of distances is the same ratio of sizes at any range (half as far, 1.6 times as big). True perspective would be twice as big, too much over 0.3 to 5 NM; a straight line would hide the difference between two far jets.
- **The designated donut is no longer bigger or heavier** than the others, or its size would lie about its distance. White and the brackets mark it.
- **Settings' How to play text was out of date** (one jet, loadouts, flares outshining the jet) and was rewritten to today's rules.

**Alternatives.** Numbers beside the donuts (the owner took range off the HUD on 2026-12-22); a separate tutorial (longer, and skipped).

## 2026-12-23: Missiles lock the designated enemy only, from any aspect

**Owner's ask.** A missile was working on a different enemy from the designated one, under a yellow box that said OUT OF RANGE at a quarter of a mile. "Get rid of the yellow box. Missiles should only lock the target you are currently designating. Lock should happen from any aspect, but lock/threat builds faster based on aspect (rear aspect builds fast, close builds faster than far). Drop all the tone and out of range text. Drop all the lock related text." He also wants locks to work at 2 to 3 miles. This replaces "threat builds only from behind the beam" (2026-12-16) and "the designation is the HUD's and camera's only" (2026-12-13).

**Calls (agent).**
- **Nobody designated, nothing locks.** Bots designate the enemy they fight, so the rule is the same for all. Designating one jet of a tight formation means any jet in it, since radar shows one contact.
- **The meter stays, under the designated enemy's ring.** NO MISSILES still shows on a refused shot: it is about the rail, not the lock. The sounds stay. The front page's missile picture and the How to play text teach these rules.
- **30 a second right behind, 35% of that at the range limit** (5.4 NM): from dead astern at 2.5 NM that is 21 a second, a good shot in under 2 s. It was 20 at any distance.
- **The angle follows a curve, not a straight line:** 45% at 45° off the tail, 17% on the beam, 5% head-on.
- **The target's burner counts by the same share.** It used to count in full once anything was built, which was only from behind. In full from ahead, a jet on the burner is locked the moment it is in the cone.
- **The designation is an input** (`ControlInput.Designated`): recorded every tick (replay version 10), and online it is the one the view already carried, so packets are no bigger (protocol 26).

**Measured, 200 bot 1v1s: where missiles are fired from** (front: within 60° of the target's nose).

| | Shots | From the front | Hits from the front |
|---|--:|--:|--:|
| Before | 188 | 0 | 0 of 120 |
| Any aspect, straight line, burner in full, 10% head-on | 621 | 531 | 96 of 124 |
| The same with the burner by the angle | 474 | 316 | 92 of 164 |

**Balance benchmark, 1,000 fights a row, the same seeds.** The first three columns are with sixteen-hit guns, as the numbers were picked; the last two are main with 25-hit guns and the new hulls, without and with this change.

| | Before | Straight line, 5% head-on | Curve (shipped) | 25 hits, before | 25 hits, shipped |
|---|--:|--:|--:|--:|--:|
| Rate jet wins, all fights | 57% | 77% | 55% | 59% | 56% |
| Rate jet wins two-circle fights | 68% | 81% | 68% | 69% | 68% |
| Radius jet wins one-circle fights | 53% | 27% | 57% | 50% | 55% |
| Draws, nothing set | 11% | 2% | 12% | 14% | 16% |

With the curve, in 310 rate against radius matches, bots fired no missile from the front. A person can still fire at any lock above nothing.

**Alternatives.** A slower build close in, so the gun owns the close fight (suggested first; the owner wants the opposite). Locking the best target when nobody is designated (the seeker choosing for itself is what he objected to). A straight line at half the rate: still 67% for the rate jet. 15% head-on on the curve: 66%, and more than half the missiles go before the first pass.

**Test changed.** `NoJetMushesIntoAHillside` counted a mid-air as a jet in the ground; one of its matches now ends in one.

## 2026-12-23: 30% more gun spread

**Decision (owner).** "Let's try 30% more spread", after asking whether the hit chance at range can be adjusted.

**Calls (agent).** `GunDef.SpreadRadians` 0.003 → 0.0039, and a slider for it on the F1 Gun page (3.9 there; 3 is the old spread). Rounds that hit, from dead astern at the same speed with perfect aim (20,000 each):

| | 0.15 NM | 0.3 NM | 0.5 NM | 0.8 NM |
|---|--:|--:|--:|--:|
| 0.003 | 100% | 89% | 51% | 29% |
| 0.0039 | 100% | 68% | 38% | 19% |

`LeadingAMovingTargetHitsIt` holds the trigger for 2.5 s instead of 1.5, as more rounds miss; it still wants exactly 25 hits.

**Measured, bots: nothing moved.** Balance benchmark, 9,000 fights at each spread, the missile lock (#238) in both: rate jet 56% overall, 66% of two-circle, radius jet 54% of one-circle, before and after. Nothing set: draws 17% both, gun kills 238 → 234 of 3,000 fights. Bots get their few gun kills close in, where the spread hardly matters.

## 2026-12-23: The radius jet's burner gets its speed back

**Owner's ask.** In the radius jet "it's near impossible to get speed and altitude back once you're low and slow"; fix it without upsetting rate against radius. And: "if you lose speed in a hard turn and then have to use burner to gain it back, the sacrifice is now your threat [...] you should still be able to use burner to get it back."

**Calls (agent).**
- **The radius jet gets its own burner boost, 1 on top of the shared 0.75** (`AircraftDef.ExtraBoost`), with a slider under the shared one on the F1 Flight jet page. The rate jet is unchanged.
- **The same fades as the shared boost:** full to 6° of alpha, none from 12°, none standing still or from Mach 0.75. So it works in gentle and medium turns, a hard pull costs what it did, and top speed is the same.
- **"Jammer pod mass" left the dev menu** to make room: with every shared value changed the lobby packet was already full, and no jet carries a pod now.
- Protocol 27.

**Measured in the flight model,** 230 to 490 kt level at 3,300 ft, burner lit from cruise power: 13.6 → 10.4 s, so 52 threat instead of 68. The rate jet takes 6.6 s.

**Balance benchmark, 9,000 fights each, the same seeds.**

| | Before | After |
|---|--:|--:|
| Rate jet wins, all fights | 56% | 52% |
| Rate jet wins two-circle fights | 66% | 63% |
| Radius jet wins one-circle fights | 54% | 58% |
| Rate jet wins, nothing set | 54% | 48% |
| Draws, nothing set | 17% | 17% |

It moves the overall share to about even and leaves the gap between the kinds of fight as it was, as engine changes did before.

**Alternatives.** A boost only while flying nearly straight (built and measured first; the owner preferred the threat as the only price). More plain thrust, which would raise top speed and pay for hard turns too.

**Test changed.** `DebriefPlayerTests` needs a match with a jet shot down and a jet left; in its seeded match all four now go down, so it has the next seed.

## 2026-12-23: Off-screen enemies are a chevron, not a diamond

**Decision (owner).** The diamond for an enemy off the screen is confusing: nothing says how to read it. It becomes "a simple chevron pointing in place of where the diamond is today", with no size change for distance, and only "when an enemy is within some range, so it's not a bunch of clutter for enemies that are too far away, say 2 or 5 miles". Diamonds on screen (teammates, missiles) make sense and stay.

**Call (agent).** 2 NM of the two he named, with a slider on the F1 Speed donut page. The designated enemy's white arrow keeps no limit: he was picked on purpose.

**Alternatives.** Solid arrowheads sized by distance like the speed donuts, and a dot for teammates (the agent's proposal; the owner wants it simpler).

## 2026-12-23: A missile beaten by a flare goes for that flare

Owner's ask: a missile whose lock a flare breaks turns hard for that flare and bursts there or flies past; one shaken off by turning flies straight on, as before. Until now both flew straight on, so nothing showed that the flare did it.

- **Which flare:** of the pair whose chunk took the threat to zero, the one thrown farther off the missile's line.
- **It turns late and hard:** it holds its line until 0.35 s short of the flare (`FlareSnap`), then turns eight times harder than its fins allow (`FlareWhip`). A flare hangs close to the missile's own path, so steering for it all the way bends too gently to see. Both are in `MissileDef`, not on F1: the lobby packet has no room for more shared values. Measured on 253 flare saves (100 bot 1v1s, threat cut to 4 in the last 1.45 s so flares finish the missile):

| Turn, starts at | Peak turn, median | Bursts at the flare |
|---|--:|--:|
| x4, at once | 22°/s | 98% |
| x4, 0.35 s | 66°/s | 78% |
| **x8, 0.35 s** | **89°/s** | **92%** |
| x8, 0.25 s | 116°/s | 79% |
| x12, 0.25 s | 141°/s | 85% |

- **The burst hurts nobody.** It has its own event, `MissileBurst`: `MissileHit` would light the shooter's hit circle and count as a hit in the harness.
- **A beaten missile can't hurt the jet that beat it,** by flare or by turning. It dives at a flare just behind that jet, and before this a near miss could still wound, so a save could be lost after it was won. Other enemy jets it passes are still in danger, as before. A missile that only lost sight of its target was not beaten, and still wounds by distance.
- On the TSD a missile going for a flare is drawn faint, like any other that is no longer after its target.
- Protocol 28 and replay version 11: friends need the same build.
- Bots, 9,000 1v1s before and after (balance benchmark): the split between the jets moves by 1 point at most, and fights that run out the clock go from 15% to 17%, because shaken-off missiles no longer finish or wound the jet that shook them. The plans matrix was not rerun.

## The TSD stays a map seen from above (2026-12-23)

**Owner's ask.** "We need to revert the TSD changes." The TSD was drawn in the plane of the jet's nose and wings for about an hour on main (PR 248), after bandits ahead of him in a 75° dive showed beside and behind him on it. It is the heading-up map again, and the key that swapped the two is gone. The other view's code and reasons are in PR 248 (commit b639085).

## 2026-12-23: Music on the menus and over the final kill, none in a match

**Decision (owner).** After trying four tracks of a sound pack on the branch `music-test` (menus, match start, fight, final kill, all of it "pretty quiet"): `music_fight` on the menus, `music_victory` over the final kill's replay, and no music during a match.

**Calls (agent, `game/Music.cs`).**
- The fanfare plays whoever got the last kill, and finishes over the results screen. The debrief and the flight test have no music.
- **Level.** The files are about -16 LUFS; at the default volume (half) they play 18 dB lower. The volume, with 0 as off, is on Settings.

**Source and license.** Both CC0 (public domain): free to change and pass on, no credit required. From the pack's own `LICENSES.md`:
- `music_victory`: "Victory Fanfare Short" by cynicmusic, https://opengameart.org/content/victory-fanfare-short
- `music_fight`: the pack's notes say everything in it is CC0 and that this is the same tune as its cruise track with drums, which is "Singularity" by Vitalezzz, https://opengameart.org/content/singularity-0. It has no line of its own in the pack's list.

The pack says each page was read and says CC0 (2026-12-22). The agent could not confirm that at the site: its copy of the Singularity page showed no license text, and the other page could not be fetched.

## The TSD matches 0.6.0 again (2026-12-23)

**Owner's ask.** Shown the two differences left between main's TSD and 0.6.0's: "revert main to match 0.6.0", and keep the white box. `game/HudTsd.cs` is 0.6.0's file again.

- The thin white box round the enemy being locked is back. The lock works only on the designated enemy now, so it sits inside the designation's brackets, and shows only while there is a lock on it and a missile left.
- A missile going for a flare stays bright on the TSD until it stops chasing anything. This replaces the faint mark in the entry on beaten missiles above.

## Wing vapour as a real cloud (2026-12-23)

**Owner's ask.** "The high G whole wing vapor needs to look much better than it does today", with a few agents on it.

**Decision (agent).** The old vapour was one flat sheet per wing with a noise pattern on it, and read as spots painted on the wing. Three agents each built a replacement, filmed in the same turn on both jets:

- Layered sheets (12 per wing): dramatic, but a combed look, streaks across the Super Hornet's fins, and about 28,500 triangles a jet.
- Streaming puffs (420 a jet): hid most of the F-16's wing and started at the front as a solid edge.
- A volume the shader marches through (`game/flight/WingVapour.cs`): **chosen**. It has the most natural shape and light, and the wing, body and fins cut it cleanly because it stops at whatever is already drawn.

**Cost.** One draw call and 24 triangles a jet, nothing when there is no cloud, fewer steps far away, not drawn past 3 km. Per covered pixel it is the heaviest effect on the jet (5 to 20 steps). Not timed on a real graphics card yet; the software renderer showed no difference for one jet filling a third of a 640x360 picture (37.4 s before, 36.0 s after for the same clip).

**When it shows is unchanged**: the same g, angle of attack and altitude rules in `JetModel.Show`, and the build-up to the stall in `JetModel.BuffetLook`.

**Owner's correction (2026-12-24).** "The vapor trial [trail] should be mainly focused on the lex", with a video of a Super Hornet in a hard turn (https://youtube.com/shorts/3IC1dvcb5iQ). The first version covered the whole wing. Now the cloud is a cone from the extension's tip that widens and rises back to the tail, up to 2.8 m tall on the Super Hornet, soft-edged, and the outer wing is nearly clear. The F-16 gets the same from its smaller strakes, scaled to its span.

## 2026-12-23: The old loadouts are removed

**Owner's ask.** "There is a bunch of dead code from when we had loadouts ... a PR that deletes as much of the dead code as possible". Since 2026-12-12 the jet has been the only pre-match choice and every jet carried the same thing; #163 had measured that no other loadout helped any plan.

**Decision (agent).**
- Gone: pylons, the six loadouts, flare pods, jammer pods (their weight, drag, radar and heat effects), the pods plan roles asked for, the harness's `loadouts` mode and `ROLELOADOUTS`, and the pylon bytes in the hello, the lobby, the match start and each jet's state.
- What a jet carries is `AircraftDef.Missiles` and `Flares`: 2 and 60 for the rate and radius jets. The base jet, which only the harness and tests fly, carries 4 missiles, as when its numbers were measured.
- Gone too, retired or never used: the automatic flare dispenser (a dev-menu switch, off since flares became a button), the lock cone before launch (threat replaced it), the seeker comparing a flare's brightness with the jet's, the debrief's graphs (off the screen since 2026-12-13), the flares-and-chaff sound, and helpers nothing called.
- The F1 menu loses its Loadout page. Flares carried is on Flares and Health on General; a saved change to either goes back to the default.
- Protocol 29 and replay version 12: everyone needs the same build, and older recordings are refused.
- Kept: the limited gun drum, the radar warning with silent roles, the looks built in code and the harness's bot probes. Each is a switch or a tool that works, not a leftover.

**Measured.** 48 bot matches (1v1, 2v2, 4v4 and a free-for-all of six, all three bot levels, with and without a person's seat), 795,656 ticks: the state hash is the same on every tick before and after (`LastSeen` and the jammer count, which are gone, left out of both).

**Trap.** `World.Spawn` sets the stores' weight after `FlightBody.Reset`, which trims the nose for the jet's weight. Setting it first starts every jet at a slightly different angle, and every match comes out different.

## A gradual way into the stall, and a buffet you can feel (2026-12-23)

**Owner's ask.** "As we approach critical angle of attack it'd be cool to have a more immersive buffering and a little more a warning before a deep stall. I think the stall recovery is pretty good, but entering a stall seems pretty sudden."

**Found.** At the limiter's full pull (24° of alpha), pressing limiter off stalled either jet in 0.2 to 0.25 s: the stall angle is only 3° on and the nose got there at full speed. No horn or shake can warn in that time.

**Tried (agent), three versions on the branch `stall-tests`:**
1. The stall as it was.
2. New buffet only (`StallFeel`): the drawn jet and the camera shake, dull thumps, controller rumble and flickering vapour, growing from 12° of alpha to the limit and much more past it. On the limiter the camera only shifts, never turns, so far targets and the gunsight stay still.
3. The same, and a gradual stall (`StallTuning`): past 24° the nose creeps on at about 7.5°/s, the wings rock, and the flow lets go at 35° instead of 27°, the loss of lift and the wing drop setting in over 0.2 s. The lift curve is unchanged, so lift already sags on the way there. After 3 s the flow may come back whatever the speed, because a jet stalled slower and nose high could hang on its burner.

**Measured.** Limiter off to stall: 1.5 s instead of 0.2 to 0.25. In 1.2 s past the limit the path turns less than on the limiter (rate jet 22° against 24°, radius jet 26° against 29°), so it is no free turn. A pull on the limiter flies exactly the same.

**Merged as version 3** at the owner's word (2026-12-24: "merge the stall behavior and cut the release"). The key that switched versions is gone; on the F1 "Stall entry" page, "Gradual stall" at 0 brings back the old stall and "New buffet and vapour" at 0 the old look and feel. Balance benchmark, 9,000 fights before and after: identical, since bots never pull past the limit. The numbers are shared with the other players online, so protocol 30 and replay version 13.

## 2026-12-24: The debrief's follow view has the followed player's sounds

**Owner's ask.** "Replays needs to have the sounds from that jet's perspective when using follow."

**Decision (agent).**
- The match's own sound code plays them, from the debrief's world: one set of rules, so the two can't drift apart. Top-down stays silent, and the final kill's replay is as it was.
- Silent at 4x and 8x: every pop and bang would land on top of the last. From 0.25x to 2x sounds keep their own pitch; only when they start follows the playhead.
- At the end of the recording the steady sounds stop and the last explosion rings out.
- Everything needed was already worked out from the recording, so old files, the replay version and the protocol are untouched.

**Measured.** An 80 s 4v4 with a bot in the player's seat, its sound saved live and again from its debrief at 1x: loudness in quarter seconds correlates at 0.98, and 9 in 10 are within 1.5 dB.

## 2026-12-24: The host's lobby shows the public address

**Owner's ask.** Find the public address friends type, and show it in the game.

**Decision (agent).** On hosting, the game asks which address it has on the internet, and the lobby shows it with Copy and Hide.

- **Why not the router's answer.** The owner's PC is behind two routers, so its own address and its router's are both home-network ones. The router's is used only when it opened the port and holds a public address itself.
- **Who is asked.** First built on Amazon's checkip web page; replaced the same day by STUN on the game's own socket, because connecting without port forwarding (below) needs the port too and one lookup is enough. Cloudflare and Google see the host's address, as any site does; nothing about the player or the game is sent.
- **Shown by default, with a Hide that is remembered.** The owner asked to see it, and it is only on the player's own screen; whoever streams hides it once. The router's line no longer repeats the address, so Hide covers all of it, the direct-connect panel included.
- **The wording never says the address works.** A right address with a closed port still keeps friends out, and the port's line stays separate.

## 2026-12-24: Connect without port forwarding, as a test

**Owner's ask.** A test option on the online screen: two players talking on Discord swap the addresses their games show and connect by hole punching.

**Decision (agent).** Built as asked, beside port forwarding, which is unchanged ([network.md](network.md), "Without port forwarding").

- **One plays host as before.** Only the host's router needs opening for the friend; the friend's hellos open their own. So the host sends a one-byte packet and nothing else in the protocol changes (no protocol bump: only the same build plays together anyway).
- **Two STUN servers, from two companies.** One can't tell whether the router uses a port per destination, which is the case where typed addresses can't work.
- **A minute.** Long enough for two people to press at different moments, short enough that a mistyped address gets about 240 tiny packets and no more.
- **The joining game also asks for port 47800,** so its address usually stays the same next time.
- **Not done:** guessing ports for routers that pick a new one each time, and a relay. Both wait for what a try between two homes shows.

## A match's shared values are taken in by the host too (2026-12-23)

**Owner's report.** "Debrief isn't working online"; "it says the fingerprint didn't match" (0.7.0, hosting for one friend).

**Found.** The gun spread slider (#242) shows radians times 1,000. Read and set back, the spread changes by a float's last bit (3.8999999, then 3.9). A friend's game sets every shared value from the host's start; the host, just launched, had never set its own. The two tuning fingerprints differed, so every friend's debrief refused the host's replay. The host's own opened.

**Decision (agent).** Whoever starts a match, host or offline, takes in the same text it hands out (`Tuning.ShareForMatch`), so both ends run the same code on the same text. Comparing fingerprints loosely was rejected: a last bit is enough to make a playback part from the match.

**Rule (owner, 2026-12-24).** "All online matches should always only use the hosts settings." A player's jet, controls, sound and view stay their own. To hold it everywhere:
- The debrief opens on the recording's own values once they are put in, even if the fingerprint is still off; the state checkpoints say whether the playback is the match (`Replay.TuningInPlace`).
- F1 is closed to everyone while an online match is on, host included: a friend could change the values under their own copy (and save the host's as theirs), and a host's change never reached the friends and ended the recording. It works in the lobby, for the next match.
- The online smoke test's friend has different settings of their own.

**Why the smoke test missed it.** Its host was given `--tuning`, which set every value as a friend's game does. `--tuning` now goes in as `tuning.txt` does at launch.

## 2026-12-24: The lock rework: one lock, and missiles that keep it

**Decision (owner, 2026-12-24).** "Threat" is called lock everywhere. Lock builds at a rate times the target's aspect, the angle off your nose and the target's heat; distance no longer counts. The cone is 20° instead of 12°, very slow at its edge. Heat is a multiplier, not a number added on top. Firing keeps the lock. A missile with lock left tracks its target as well as it can fly: before this a head-on shot from past about 0.5 NM went blind in half a second, because the old heat seeker's range still applied in flight. Four missiles, 120 flares, a burst grows ×1.7 per pair. The HUD's lock bars are plain red with no mark, a flashing "MASTER WARNING" in a red box replaces "MISSILE 3 O'CLOCK 8.0s" (first built as a yellow triangle; the words are his pick on seeing it), and a missile at the end of each bar shows where it comes from. A trial picture from the missile's own view, top right, was built and taken out the same night at his word.

**The drain: how hard the missile has to pull.** First built as the target's g alone (owner: "why can't this just be a function of pulling Gs?"). He then asked whether a hard pull should count while the missile is still far off, and settled on the missile's own pull against its limit, ignoring the first second. It replaces turn rate plus energy lost. Accepted with it: pulling straight away from a missile does little, and a missile that overshoots spends its lock turning back.

**Numbers chosen by the agent**, all on the F1 Lock page: heat 1 to 3 in 20 s of burner; a twentieth of the rate at the cone's edge, with the square between; the drain 100 a second at the missile's limit; heat still feeds a missile in flight, or the burner would be free once it is fired; the tone and the bots' firing line stay at 35. The orange heat line beside the arc under the tail is the agent's too: heat is no longer lock, and the owner had asked to see his own.

## 2026-12-24: Bots drop the burner for a missile, turn and flare; balance is measured on Hard

**Owner's ask.** "Bots need to stop burner when a missile is tracking them, and prioritize deploying flares and turning. (if hard bots already do this then no change needed)". And, on a call: "All the balancing should just be on hard bots."

**Found.** No level did it. With a missile 3 to 5 s out in bot 2v2s the burner was lit 31% of the time on Easy, 79% on Medium and 73% on Hard. They fought on until about 2 s before impact. The reaction delay also worked backwards: it was taken off the time to impact, so a bot slow to notice turned earlier than an alert one.

**Decision (agent).**
- All three levels: once the pilot has seen the missile, no burner while it tracks them. The throttle comes right back, because easing it only to dry power leaves the flame lit for 1.6 s; this way it is out in half a second. A bot slow near the ground, or running from the SAM ring, keeps its power.
- The reaction delay now runs from the warning. Easy still notices late twice as often as Medium and forgets its flares 4 times in 10.
- The hard turn starts 3 s before impact (was about 2), the flares 2 s (was 1.5).

**Measured** on the new lock and flare rules, Hard 2v2s, 300 matches each against the bots as they were (±6):

| Turn from | Flares from | New bots win | Missiles fired at them that kill |
|---|---|---|---|
| 3 s | 1.5 s | 53% | 23% (27% for the old bots) |
| **3 s** | **2 s** | **62%** | **12%** |
| 5 s | 2 s | 60% | 11% |
| 3 s | 2.5 s | 67% | 6% |

The flares do most of it; turning earlier than 3 s adds nothing. 2 s was taken over 2.5 s so that a missile is still worth firing at a bot. `Flares: Bots: start at seconds to impact` on F1 changes it.

**The balance harness flies Hard bots** (`BotLevels.Default`, set in tools/BalanceHarness/Program.cs). The game's menu still starts at Medium. Numbers from before this date are Medium unless they say Hard.

**Balance, Hard bots, rate jet's share of decided matches** (2,000 matches a cell, the new missile rules in both): 1v1 46% before, 43% after; 2v2 47% before, 45% after (±2). In 0.6.0 it was 51% and 59%. So the new missile rules moved it most and this a little more, toward the radius jet: fewer missiles kill, and the radius jet wins the gun fights. Not rebalanced here.

## Mobile SAM sites replace the closing ring (2026-12-24)

**Owner's ask.** "The SAM ring should be replaced by mobile SAM sites that spawn outside some radius. And then slowly move towards the center so it'll have the same effect as the SAM ring, but it'll actually be a mobile SAM site that will actually fire missiles." In every mode, apart from the attack and defend idea.

**Decision (agent).** Ten trucks spawn 28 km out at 1:00 and drive to 13.5 km by 5:30, each firing at jets within 9 km ([design.md](design.md), `sim/SamSites.cs`).

- **They can't be destroyed.** The owner didn't say. They are the match's only clock: a gap shot in the circle is a way out and a place to hide. If the owner wants them shot at, the attack and defend mode's ground targets are the way in.
- **Ten trucks, 9 km.** Together they leave about 19 km free when they spawn and 4.5 km at the end, close to the old ring's last 4 km.
- **Their missiles follow the ordinary lock rules,** so turns and flares beat one. Each further missile at a jet that stays leaves with 15 more lock, so nobody can sit out there. In tests a jet flying straight on is dead in 15 to 42 s, by where it started; one turning hard with flares was alive after 60 s, having beaten six of seven.
- **They launch fast (350 m/s), at the point where the jet will be.** Launched slowly and steeply, the pull of their own first turn used up the lock.
- **Where they are follows from the clock,** so nothing is sent online and a replay needs nothing new.
- **A SAM kill has a final kill replay now,** as there is a missile to follow.

**Measured,** Hard bots, before (the ring) and after, both on the lock rework and the bots' new missile defense:

| | Matches | Median length | Draws | Time-outs | Rate jet wins |
|---|--:|---|---|---|---|
| 1v1, rate jet v radius jet | 800 | 259 → 270 s | 22 → 25% | 21 → 24% | 37 → 38% |
| Benchmark, two-circle | 800 | 207 → 208 s | 13 → 12% | 13 → 12% | 50 → 51% |
| Benchmark, one-circle | 800 | 345 → 348 s | 30 → 32% | 30 → 32% | 30 → 32% |
| Free-for-all, 3 jets | 60 | 252 → 284 s | 1 → 2 | 6 → 9 | 59 → 53% |
| Free-for-all, 5 jets | 60 | 426 → 405 s | 5 → 4 | 20 → 15 | 53 → 52% |
| Free-for-all, 8 jets | 60 | 391 → 388 s | 3 → 4 | 22 → 21 | 40 → 50% |

At 80 matches a size, 2v2 goes from 174 to 178 s on average with 0 → 2 time-outs, and 4v4 stays at 171 s with none. The jets' balance does not move by more than chance (±4 points in the rows of 800).

**The cost: bots fly into hills more.** Ground crashes go from 11 to 40 over the 180 free-for-alls, and from 16 to 41 in the 2,400 1v1s: slow, low bots turning back for the middle among the mountains. Four other rules for the turn home were tried; each lost as many jets or more. Team matches have almost none.

## No wobble at slow speed (2026-12-24)

**Owner's ask, after flying 0.7.0.** "At slow speeds the jets seem to get into this weird wobble. It's not fun. If we can damp that out somehow or figure out what is causing it that'd be good."

**Found, two causes, both in the flight model and neither in the drawn shake or the online smoothing:**
1. New in 0.7.0: the wing rock added with the gradual stall, a 1.1 Hz roll push past the alpha limit. Holding the limiter off for 1.3 s of every 2 s at 70 to 140 m/s, the jet spent 7 to 8 of 12 s in that band, rolling left and right at up to 45°/s with 5° of sideslip. In 0.6.0 the same pull was in the band for under 1 s before it stalled.
2. Older, in 0.6.0 too: below about 60 m/s (117 kt), letting go of a roll left the nose wagging. The computer swung stray sideslip out at up to 0.3 rad/s, but so slow the rudder needs most of a second to stop that, so it overshot each way with the rudder on its stops. The rate jet at 50 m/s still swung 7° of sideslip after 5 s.

**Done.** The rock is removed (code and F1 slider), not turned down: any size of it is a wobble nobody asked for, and the shake, sound, rumble, vapour and horn already warn. The sideslip correction now plans to stop with half the rudder (`YawBrakeShare`), the rule pitch already had. The stall's timing, break and recovery are otherwise untouched. The wing that drops first is again the way the jet rolls or slips, else chance; the rock used to pick it.

**Measured.** Balance benchmark with Hard bots, 3,000 fights before and after, share the rate jet wins (±3): two-circle 63% and 61%, one-circle 38% and 39%, nothing set 49% and 47%. After a roll at 50 to 80 m/s the sideslip is still within 1° in both jets. Rejected: a smaller rock, and rolling more gently when slow, which would dull the stick to hide the wag. Protocol 31, replay version 14.

## 2026-12-24: Two tiles come off the start screen

**Owner's ask.** Remove the "Last team flying wins" and "Up close, use the gun" tiles from the start screen.

**Calls (agent).** The other four (donuts, fight your fight, missiles, shaking a missile off) fill the same space two by two, so each is wider. Their words and pictures are unchanged. The two removed pictures' code is deleted; git has it.

## 2026-12-24: Attack and defend

**Decision (owner, by voice).** A new mode to start with: attack and defend. One team, chosen at random, defends an airfield on the terrain. The attackers can lock onto it and fire missiles at it, and do gun runs. If they destroy it, they win.

**Decisions (agent).** What the owner left open:

- **Two more ways to win.** The attackers also win when every defender is down, since nothing is left to stop them; the defenders win when every attacker is down, or when time runs out with the field standing. Without these a match could go on with nobody able to end it.
- **The field is near the arena's middle, on levelled ground.** The SAM sites drive for the middle, so a field anywhere else would end up under their missiles. The map has few flat places, so the best dry strip within 4 km (flat, few hills, low enough to sneak up on under the radar) is levelled for it.
- **The defenders start 4 km behind it and the attackers 25 km out.** The teams are about as far apart as in any match, and the defenders reach the field first.
- **Lock on it builds from the angle off the nose alone.** A building has no tail and no burner, so aspect and heat mean nothing; it can't pull g or drop flares, so a missile's lock on it is never lost.

**Also (agent).** Ties go to the field first, then to the defenders, so there is no draw. Online, gun hits on the field are sent as ten events a second per jet rather than every one ([network.md](network.md)).

## 2026-12-25: Attack and defend on an island, in two rounds

**Decision (owner).** "Attack and defend needs a different map. The attackers should spawn farther out in a random direction each time (20 miles) and the airbase should be on an island That the defenders spawn at. No SAM sites for attack and defend, instead it should be a timer for reinforcements to show up ( a carrier battle group is moving in to help defend). After the first round it should immediately switch attack/defend roles to complete a match". This replaces the field near the arena's middle, the levelled ground, the starts and the 8-minute limit of the entry above.

**Decisions (agent).** What the owner left open:

- **20 miles is 20 nautical miles** (37 km), as the TSD's rings are.
- **The carrier group takes 6 minutes, replaces the 8-minute limit too, and can be seen**: on the water and on the TSD. It only ends the round. Ships that shoot would decide fights before they arrive.
- **What wins a match when each team won one round:** both took the base, the sooner; both held it, the more damage done; then who shot the attackers down sooner; else a draw. When the first attackers take the base the second round stops at their time, since it is decided then.
- **One fixed island**, not one per seed: the ground is the same on every machine without sending it, and the attackers' direction already changes the approach.
- **Each round is its own match underneath** (its own seed, replay and match start, which says how the first ended). A friend who left between the rounds keeps a bot in the seat.
- **110 health per attacker (was 130), one missile kept for the defenders (was two).** These are the numbers that put matches near even between Hard bots.
- **Bot defenders patrol toward the attackers and turn back when the base is hit.** Circling as before, a lone defender was often pointing away when the attacker came by, and attackers won 95% of 1v1s.

## 2026-12-25: The over-g blackout clears much more slowly

**Owner's ask.** "The blackout needs to dissipate at a much slower rate. So there's like a real price to pay for overpulling."

**Calls (agent).**
- **10 s from black to clear, was 1.5 s.** Building up stays at 3 s. Coming back is over three times slower than going, so quick pulls with short rests in between add up instead of clearing each time.
- **Easing back to the limit is enough to start clearing.** A pull at the ordinary limit neither dims the view nor holds the dark, so the price is for over-pulling alone.
- **Spectating shows none.** Radius jet bots over-pull after the first pass, and whoever watched one would have sat in the dark for seconds they had not pulled.
- **The debrief runs its follow view further back after a jump** (13 s, was 2 s), or skipping to a moment would show a clearer view than the player had.
- **F1 Feel slider up to 30 s** (was 10), so it can still be made longer.

**Alternatives.** A pause at full dark before it starts to clear (a second number for much the same effect); bots paying too (they don't use a screen: it would need a rule of its own, and would move the balance).

## 2026-12-25: Bots keep fighting for their own circle, and the rate jet gets 5% more thrust

**Owner's ask.** Hard bots in 1v1 are the balance benchmark. Bots should always try to maneuver into the fight that suits their jet; improve that first, then balance the jets with the smartest bots, starting with the rate jet's thrust. Every balance run measures three sets: unrestricted, all two-circle and all one-circle, with every turn set.

**Found.** In 0.7.1 each bot chose its circle once, at the first pass. Whichever chose last got its fight, so the first turn was a coin toss (50 / 50), and the fight then stayed that kind to the end. The rate jet also wasted its own fight: below 1.1 times its best turn speed it eased the pull to save speed, and lost the angles.

**Bots (agent's calls, one rule for both jets).**
- They choose again at every pass, and between passes reverse out of the other jet's kind of fight after 2 s of it, with no shot near and the other nose at least 100° off them (`BotCircleSwitch`, `BotCircleSwitchNose`). At 60° or less the reversal costs the rate jet more than the right circle gives it.
- The rate jet arrives faster (1.5 times its best turn speed, 1.3 before), pulls to the limit down to 0.75 times (1.1 before) and tilts the turn uphill more steeply (`BotRateZoom` 1, 0.6 before).
- None of the new numbers joins the F1 menu (the arrival speed is there already): the lobby packet that carries every shared value has room for one more, and attack and defend takes it. The next one needs room made first.

**Jets.** Rate jet thrust x1.4 to x1.47 (+5%). With the new bots, unrestricted fights (1,200 each) went 44% at no change, 49% at +3% and 50% at +6%. Protocol 35, replay version 18.

**Measured** (Hard, 1v1, fresh seeds from 90001; 2,000 fights a set before, 3,000 after; ±2):

| Set | Rate jet wins | Draws |
|---|---|---|
| Unrestricted | 43% → 49% (goal 50) | 22% → 10% |
| Two-circle, every turn | 54% → 83% (goal 70) | 12% → 12% |
| One-circle, every turn | 31% → 36% (goal 30) | 32% → 34% |

2v2, rate pair against radius pair, 1,000 each: 44% → 54% (±3). The benchmark on its own seeds ([sims/balance-benchmark.md](sims/balance-benchmark.md), 3,000 a set) agrees: 52 / 82 / 34. Head-on gun kills stay at 27% of kills in unrestricted fights.

**What it leaves.** The rate jet is over its goal in two circles, and the radius jet under its own in one (64%, goal 70). One-circle fights held to one circle still draw a third of the time.

**Online.** Harder, longer turning puts the worst-drawn gun round of the worst-case free-for-all test at up to 10.5 m from the host's (8.2 m before, six seeds each); 99% are still within a metre. Its limit goes from 10 to 12 m (owner approved, 2026-12-26).

## 2026-12-25: Each jet its own aerodynamics; the stall and the buffet come from flow separation

**Owner's ask (by voice).** Each jet gets its own full flight characteristics, tuned independently, as the six classical force and moment coefficients and the rates. The critical angle of attack comes from the jet's CL against alpha plot and the hysteresis; the buffet is a result of flow separating off the wing, the same separation that stalls it. Start as close to today as possible, then tune. The flight computer can still control the jet past the stall.

**Decisions (agent).**

- **Two complete jets, not one airframe with multipliers** (`JetAero`). Shared sliders and the `Extra*` offsets are gone; each jet has five F1 pages. A test moves every slider of one jet and checks that the other's stay put.
- **The plot is 12 points a jet**, and the critical angle is its peak. The share of attached flow is worked back from the plot with Kirchhoff's relation, `CL = CLalpha alpha ((1 + sqrt x) / 2)^2`, so lift, buffet, horn and drag can't disagree about where the wing separates. A formula with an angle and a steepness would have been fewer numbers, but could not follow today's curve or a real jet's plot.
- **Two separations.** The leading edge's from 12° (drag rise and light buffet, lift kept, as on a thin swept wing with a strake) and the wing's own from about 16° (lift lost, buffet to full).
- **The hysteresis is a latch at 35°, back under 12°.** Goman and Khrabrov's model gives a loop only in quick motions; with their time constants at a real wing's 4 chords the loop here is a few hundredths of a second. They are in, as sliders, at 0, because more adds 5 to 10% lift in a quick pull inside the limit, which is balance.
- **Drag no longer dips past the peak.** Between 24° and 30° the old drag fell by 12% while the wing stalled. Now it keeps rising or stays level. At the 24° limit the rate jet's drag is within 1% of before and the radius jet's within 2%.
- **`StallTuning` and the switch back to the old sudden stall are removed.** Each number is the jet's own now.
- **Kept, though not physics:** at least 1.2 s stalled, the nose pushed toward the ground, one wing dropping. Without them the recovery the owner liked is gone. The wing drop is 0.095, from 0.06, because the flight computer now fights it.
- **The lobby packet.** About twice as many shared values, so they go as whole slider steps from the default instead of floats. Protocol 36, replay version 19.

**Sources.** [Goman-Khrabrov, generalised 2021](https://arxiv.org/pdf/2110.08516); F-16 wind tunnel, [NASA TP-1538](https://ntrs.nasa.gov/citations/19800005879); F/A-18 lift, [NASA](https://ntrs.nasa.gov/api/citations/19970012895/downloads/19970012895.pdf); F/A-18E wing stall, [NASA](https://ntrs.nasa.gov/api/citations/20030007921/downloads/20030007921.pdf); F/A-18 fin buffet from burst vortices, [NASA](https://ntrs.nasa.gov/api/citations/20040087341/downloads/20040087341.pdf).

**Measured** (before and after). Best turn: rate jet 29.5°/s at 199 m/s, radius jet 28.1°/s at 128 m/s, unchanged; held turns 19.7 and 17.2°/s, unchanged; top speeds unchanged. Ten seconds of full pull ends within 2° of heading and 2 m/s. Limiter off to stall: 1.5 s, unchanged. Roll as the wing drops: 74 to 102°/s before, 77 to 106 after. From level flight the rate jet is out of the stall in 1.2 s where it took 2.1; from a 70° bank both take 1.7 to 1.9 s (1.8 to 2.1 before). Balance benchmark, 3,000 Hard bot fights a row, share the rate jet wins (±2): two-circle 53% and 55%, one-circle 31% and 31%, nothing set 41% and 42%.

## 2026-12-26: The rate jet rolls 30% faster, with the rudder to do it in a turn

**Owner's ask.** "I want the rate jet to roll faster, let's increase its roll rate by 30%".

**Decision (agent).** Its roll rate goes from 281 to 365°/s (`RollRate` 6.37), and its rudder power up 30% too (`Cndr` 0.12 to 0.156). A coordinated roll at an angle of attack is also a yaw, which only the rudder makes, so slow or in a hard pull the rudder is what holds the roll back: the roll rate alone changed nothing there, and at 110 m/s with no pull it made the first 90° slower (1.28 s against 1.00). Aileron power and roll sharpness made almost no difference. The radius jet is unchanged.

**Measured** at 4,000 m (peak roll, before and after, at 110 / 160 / 220 / 300 m/s): no pull 260 / 279 / 280 / 280 to 281 / 357 / 361 / 362°/s; full pull 92 / 123 / 185 / 231 to 117 / 158 / 225 / 300. Sideslip stays under 3°. The price: it carries on a little further after the stick is let go (46° to 64° at 220 m/s). Balance benchmark on the combined game (per-jet aerodynamics, the new roll, the smarter bots and the 5% thrust; 3,000 Hard fights a set, ±2), rate jet's share against the same bots before: unrestricted 51% (52), two-circle 81% (81), one-circle 39% (36).

## 2026-12-26: The radius jet's critical angle goes up to 35°, and bots learn when to use it

**Owner's ask.** "40 deg is a lot, but the critical AoA should be higher in the radius jet. The hornet is classically a high alpha jet", and that an earlier test going badly was probably an aero modeling or bot problem. It was both. The owner saw the plot and the numbers and approved 35° for main (2026-12-27); nobody has flown it yet.

**Decision (agent).**

- **The jet.** Its lift plot rises on to CL 1.50 at 35° (was 1.37 at 24°), its limiter holds 30° (was 24°), and the wing lets go at 41° (was 35°), the same 11° past the limiter as before. The earlier test had only raised the limiter to 40° with the lift flat past 24°, so the extra angle was all drag. A peak of 1.59 gave the radius jet a faster best turn than the rate jet, which is the rate jet's side of the pair. Its stall lasts at least 1.8 s (was 1.2), or the nose had not dropped yet after a stall out of a straight pull-up.
- **What is worth holding is a number of its own** (`FlyByWire.WorkAlpha`, 24° for both jets). The best turn speed, the bots' reading of the two jets and every pull of a bot go by it; past it a bot pulls only with the gun nearly on, above 0.6 of the best turn speed. A bot's stick also goes forward of centre when slow, because at 80 kt even level flight asks for more than 24°. Not in the F1 menu: the lobby packet has no room for more shared values.

**Why.** Bots that pulled to the new limit all the time got stuck near 80 kt with the nose at the limit and all the thrust going into drag, and sank into the ground (about 290 of 1,800 fights at a 35° limit). And a radius jet that seemed to turn over 2% better switched the rate jet to its hit-and-run plan, which then won 97%.

**Measured.** Radius jet, full pull from 233 kt at 4,000 m, before and after: nose 66 and 74° in 2 s, path 196 and 198° in 10 s, speed then 146 and 130 kt; tightest circle 851 and 791 ft; best turn 28.2 and 29.3°/s (rate jet 29.7). Balance benchmark (3,000 Hard fights a set, ±2), rate jet's share, before and after: unrestricted 51 and 52%, two-circle 81 and 81%, one-circle 39 and 40%. Letting bots go deep for a dodge or a head-on pass too made no clear difference (1,200 fights each).

## 2026-12-28: Heavier jets, and a smaller wing for the rate jet

**Owner's ask.** "I want the rate jet to have a smaller wing (30% less?), and both to add a little weight (maybe 25%) but keep the same thrust to weight ratio". From the numbers he then picked the gentler version, with a wing 15% smaller. Nobody has flown it yet.

**Decision (agent).**

- **Weight.** Both jets' empty weight and moments of inertia go up 25%. Thrust goes up 24%, because the weapons don't get heavier: loaded thrust to weight stays 2.18 (rate jet) and 1.15 (radius jet).
- **The rate jet's wing** is 37.6 m² (was 44.2), and its turning drag 19% lower (`InducedDrag` 0.17, was 0.21), so it still holds the faster turn.
- **Rudder and yaw.** Slow, the rudder holds a roll back, and a heavier jet needs more of it. Rate jet: `Cndr` 0.24 (was 0.156), with a steady roll allowed half of it (`CouplingShare` 0.5, was 0.65), or the nose slips 9° sideways in a long slow roll. Radius jet: `Cndr`, `Cnb` and `Cnr` up 25% with its yaw inertia, or a stall lasts over 3 s because its nose swings too wide to get out.
- **Bots.** The rate jet's hardest turn is now a little slower than the radius jet's, and that used to switch its bots to hit-and-run. A jet now slashes only when it turns over 7% worse (`BotSlashEdge`). Bots reverse out of the other jet's kind of circle sooner (`BotCircleSwitch` 1 s, was 2; `BotCircleSwitchNose` 70°, was 100), and the rate jet climbs a little less in its turn (`BotRateZoom` 0.8, was 1).

**Why not 30% smaller.** The rate jet's held turn fell to the radius jet's (15.1 against 15.2°/s), its bots went hit-and-run, and 56% of open fights ended in a draw. Made to stay and turn, it won 26%.

**Measured** at 13,000 ft on full burner with all weapons, before and after. Rate jet: wing loading 44 and 64 lb/sq ft, held turn 20.2°/s on 2,170 ft and 18.3 on 3,040, hardest turn 29.6 and 24.5°/s, stall 119 and 144 kt, roll at 200 kt 363 and 354°/s. Radius jet: 30 and 37 lb/sq ft, 17.3°/s on 2,090 ft and 15.2 on 2,440, 29.2 and 26.2°/s, 94 and 105 kt, 281 and 281°/s. Balance benchmark (3,000 Hard fights a set, ±2), rate jet's share, before and after, draws in brackets: unrestricted 52% (10) and 47% (23), two-circle 81% (13) and 67% (24), one-circle 40% (34) and 25% (40). The goals are 50, 70 and 30. More fights run to the 8-minute limit; the likely reason, not tested, is that both jets take longer to bring their nose round.

**Online: other jets' attitude is drawn with their turn rates.** The heavier jets put the rounds a client draws up to 16 m off the host's (limit 12; 99% within 1.3 m, was 0.8). The cause was older: between two snapshots a jet's attitude turned at a constant rate, which misses a roll or pull that is just starting. `NetClient.Between` now uses the turn rates it already receives, as it does velocity for position. 99% of rounds are within 0.1 m and the worst of three seeds 2 m, on the old jets too. Nothing more is sent.

## 2026-12-28: The keyboard's pull key pulls to the limit; Ctrl eases it to the buffet

**Owner's ask.** Whether the turn limiter differs between keyboard and controller, and, on seeing that it does, to swap the S and Ctrl + S pulls. This reverses the keyboard half of the 2026-12-10 entry (#116).

**Found.** The flight computer's limiter is the same for both, but the plain pull key stopped at the buffet onset (12° of alpha), where a full stick goes to the limiter (24° rate jet, 30° radius jet). Level 180s at 4,000 m on full burner: rate jet from 428 kt, 12.1 s out at 556 kt on the plain key and 9.5 s out at 288 kt on full stick; radius jet from 330 kt, 11.8 s at 283 kt and 9.1 s at 145 kt (today's heavier jets). Above about 620 kt (rate jet) or 375 kt (radius jet) the g limit comes first and both pull the same. In 1,000 mirror fights a jet, flown on the jets before they got heavier, a Hard bot held to the plain key's pull won 1 in the rate jet and 14% in the radius jet; it did not know it was held back, so a person would lose less.

**Decision.** S alone now pulls as hard as a full stick, and Ctrl + S gives the old plain pull. Shift (limiter off) still wins over Ctrl. The controller and the bots are unchanged, and nothing goes over the network differently.

**Details (agent).** The action is `Bind.EasePull`, "Ease the pull (saves speed)"; a saved keybinds file's `PullToLimit` line is read as it, so a player's own key stays the modifier. The price is that holding S bleeds the speed away, as holding the stick back always has.

## 2026-12-28: Sim reports say who got the first clean shot and how fast each jet really turned

**Owner's ask.** A better way to judge a sim than wins, losses and draws: say what each jet should do, then measure whether it does.

**Found** (4,500 Hard fights on the heavier jets). The report's "first shot" counted locks and head-on solutions on the way in: 74% came before the first pass, so it read 72 to 80% for the rate jet in every kind of fight. The first gun solution after the pass with the other jet's nose 60° or more away follows the design instead (rate jet 82% of two-circle fights, 36% of one-circle) and goes with winning (73% and 67% of decided fights). Time spent with the nose nearer the other jet does not: in two-circle fights the jet ahead longer won 44%.

**Decision.** `simrun` reports the first clean shot in place of the old first shot, and adds the first gun hit and the turn rate and circle each jet flew in the first minute after the pass. They have no goals: that is the owner's call. Nothing in the game changes. Older reports in docs/sims keep the old column, with its meaning written under it.

**The picture is three win bars (owner).** Who wins unrestricted fights, fights restricted to two-circle and fights restricted to one-circle. The open fights sorted by their first turn, and how many went each way, are gone from it: fights swap between the kinds as they go on, so the first turn says little. Bars for when the kill came and for gun or missile were tried and dropped. The new measures, with the kill time, stay in the written report.

## 2026-12-29: The radius jet's wing 5% smaller

**Owner's ask.** Make the radius jet slightly less dominant in one-circle fights without changing anything else much. He had 5% and 10% simulated, and picked 5% from its picture. Nobody has flown it yet.

**Decision.** The radius jet's wing is 64.22 m² (was 67.6). Nothing else about it changes: weight, thrust, coefficients, g limit and flight computer are as they were. Of its own numbers, wing size gave the most one-circle change for the least two-circle change in the 2026-12-23 screening.

**Measured** at 4,000 m on full burner with all weapons, before and after: wing loading 177 and 187 kg/m² (36 and 38 lb/sq ft), held turn 15.8 and 15.3°/s, hardest turn 25.5 and 24.9°/s (rate jet 24.7), best turn speed 142 and 145 m/s. The rate jet's hardest turn now reads about 1% behind it, not 3%, so its bots are further from the hit-and-run plan (`BotSlashEdge`).

Balance benchmark on Hard bots, rate jet's share, before (3,000 fights a set, ±2) and after (5,000, ±1 to 2), draws in brackets: unrestricted 47% (23) and 54% (21), two-circle 68% (24) and 71% (23), one-circle 19% (40) and 22% (45). The goals are 50, 70 and 30. So one-circle moved 3 points as wanted, but unrestricted fights moved 7, from 3 under the goal to 4 over.

## 2026-12-29: The radius jet's wing 10% smaller, on trial

**Owner's ask.** "Can you put the 10% smaller wing on main for me to try out?" Release 0.8.0 keeps the 5% cut.

**Decision.** The radius jet's wing is 60.84 m², 10% under the 67.6 it had before the 5% cut (not 10% off that). Nothing else changes. To go back to 5%, set `WingArea` to 64.22 in `JetAero.RadiusJet` and in `JetTypeTests`, and bump the protocol and replay versions again.

**Measured** at 4,000 m on full burner with all weapons, 5% and 10%: wing loading 187 and 197 kg/m², held turn 15.3 and 14.8°/s, hardest turn 24.9 and 24.2°/s (rate jet 24.7), best turn speed 145 and 149 m/s.

Balance benchmark on Hard bots (5,000 fights a set, ±1 to 2), rate jet's share, 5% and 10%, draws in brackets: unrestricted 54% (21) and 56% (22), two-circle 71% (23) and 73% (24), one-circle 22% (45) and 25% (52). The goals are 50, 70 and 30.

## 2026-12-29: The radius jet's wing stays 5% smaller

**Owner's ask.** "keep the 5% wing and cut a new release", after the 10% trial above.

**Decision.** `WingArea` goes back to 64.22 m², and everything else about both jets is as it was before the trial. The protocol (41) and replay (24) versions go up again rather than back, because builds with 39 and 40 exist. The numbers for 5% in the two entries above stand, and `docs/sims/balance-benchmark.*` is back to that run.

## 2026-12-29: No draws, no time limit: the SAM trucks close in until a side has won

**Owner's ask.** "Draws should be removed, and the same trucks should randomly spawn closer and closer to the center of the map until one jet is killed. There should be no time draw."

**Decision (agent, on how).**

- **No time limit.** The 8-minute limit is gone from every match but attack and defend, and the HUD's clock counts up. The ten trucks still drive in from 1:00 to 5:30. From 6:00 another comes up inside their circle every 15 s, at a bearing drawn from the match's seed and nearer the middle each time; the eighth, at 7:45, stands on it. By then every place on the map is in some truck's reach.
- **Several trucks in reach take turns,** up to four, so a missile comes every 2 s, not every 8. One truck alone could be held off for minutes on 120 flares.
- **A match goes on until a side has won,** not until the first kill: in a 1v1 that is the same thing. In a team match and a free-for-all the pressure stays on until one team or one jet is left.
- **The last jets going down on the same tick** (a mid-air, or both into the ground) still leaves a winner: the one hurt less before that, then the one with more energy. The price: a jet that is ahead gains by ramming.
- **Bots** steer for the most room left while there is any, then stop minding the trucks and fight on under fire.
- **6:00 for the first one inside** (1v1, 150 matches for each start: at 5:00 the trucks decide 35%, at 6:00 25%, at 7:00 23% with the longest over 9 minutes).
- **Attack and defend is left alone:** its ending is the owner's own. It can still end in a draw if both teams hold the base, do it exactly the same damage and take the same time; none of 200 bot matches a size did.

**Measured,** Hard bots, before (0829f13) and after. The kills of a team match or free-for-all are over all its jets.

| | Matches | Draws | Median length | Longest | Matches the trucks end | Kills by trucks | Ground crashes | Rate jet wins |
|---|--:|---|---|---|--:|---|---|---|
| 1v1 | 400 | 19% → 0 | 240 → 243 s | 480 → 472 s | 26% | 0 → 106 | 14 → 13 | 54 → 58% |
| 2v2 | 400 | 7% → 0 | 234 → 229 s | 480 → 485 s | 20% | 0 → 99 | 36 → 35 | 49 → 48% |
| 4v4 | 120 | 6% → 0 | 277 → 284 s | 480 → 476 s | 24% | 0 → 61 | 18 → 20 | 56 → 57% |
| Free-for-all, 3 jets | 120 | 3% → 0 | 368 → 376 s | 480 → 470 s | 39% | 0 → 48 | 13 → 10 | 56 → 57% |
| Free-for-all, 5 jets | 120 | 18% → 0 | 480 → 426 s | 480 → 466 s | 67% | 0 → 115 | 17 → 25 | 52 → 59% |
| Free-for-all, 8 jets | 120 | 18% → 0 | 480 → 432 s | 480 → 486 s | 76% | 3 → 181 | 36 → 47 | 59 → 58% |

Balance benchmark, rate jet's share, before (5,000 fights a set) and after (3,000, ±2), and draws before against fights the trucks end now: unrestricted 56 → 57% (22% drawn → 28% by trucks), two-circle 73 → 73% (24% → 29%), one-circle 25 → 45% (52% → 46%), goals 50, 70 and 30. **One-circle fights move away from their goal:** nearly half of them used to be drawn and left out of the score, and of those that reach the trucks the rate jet outlives the other 62% of the time (65% unrestricted, 68% two-circle). Nothing is retuned.

**As merged**, with the 5% wing and the bots of PR 279 (3,000 fights a set, ±2; [sims/balance-benchmark.md](sims/balance-benchmark.md)): unrestricted 52%, two-circle 69%, one-circle 37%, against 54, 71 and 22% with the 5% wing before either change (5,000 a set). The trucks end 40, 36 and 54% of them, and the longest took 9:02. One-circle is 7 points over its goal, the other two meet theirs. Nothing is retuned.

**How long can two careful jets hold out?** Two Hard bots that never shoot and only save themselves, 300 matches: half are over by 7:05, 99% by 8:02, and the longest took 9:12. With the bots of PR 279, which dodge missiles better, 300 matches: 99% by 8:12, the longest 8:22; in fights where they shoot, the trucks then end 44%.

Online nothing new is sent, as where a truck comes up follows from the seed and the clock. Protocol 42, replay version 25.

## 2026-12-29: Hard bots break early and flare for the lock they face

**Owner's ask.** Two of his missiles killed a Hard bot that had the time and the flares to beat them: "what do we need to change to ensure the bots can defeat missiles with more manevering and earlier flares".

**Found** in the replay (seed 271121298). The bot saw the first missile 0.4 s after launch and had the burner out in 0.8 s, then went on chasing his wingman for four seconds. Its heat took the missile's lock from 105 to the most there is, 150. At 3 s it turned, at 239 kt, where it could pull 2.5 g: nothing off the lock. At 2 s it flared, 24 flares, which take off about 100. The missile arrived with 49 left, the second 1 s behind with 62, and 96 flares were still aboard. A fixed flare time beats an ordinary lock and never a full one.

**Hard only (owner).** "This should be reserved for hard bots." Easy and Medium defend as before (turn from 3 s, flares from 2 s to 0.3 s): 60 whole matches at each level are bit for bit those of the build before this.

**Decision (agent), for Hard.** Turn as soon as a seen missile is within 8 s or 4 km. Flare when a press from now to impact would take off only 1.6 times the lock it has (at 2 s at the latest), and hold until it is beaten. That is the bar a player sees too. Flares now wait for the pilot to notice the missile, as the turn does. The missile and flare rules are unchanged.

**Measured.** That fight taken over by the new bot as the first missile leaves: 0 of 100 die (old bot 16 of 16), both missiles beaten about half a second before impact with 46 flares. One or two missiles from 0.5 to 1.9 NM at 60 or 150 lock, 250 to 470 kt: Hard dies in about 1% (old 40%). Of the two changes the flares do nearly all of it; turning early saves about a quarter of the flares, and by itself does not save a slow jet.

Hard bot matches (400 2v2s and 600 1v1s a row, standard missiles):

| | Missiles that kill | Kills by missile | Length | Draws |
|---|---|---|---|---|
| 2v2 before | 16.4% | 53% | 254 s | 9% |
| 2v2 after | 7.2% | 32% | 298 s | 13% |
| 1v1 before | 10.6% | 39% | 315 s | 31% |
| 1v1 after | 5.3% | 24% | 332 s | 37% |

New bots beat old ones in 63% of decided 2v2s and 58% of 1v1s. On the owner's own missile settings (7 kN for 7 s) 5% kill in 2v2 and 3% in 1v1.

**Tried and dropped.** Diving for speed when slow, and a corkscrew that keeps the lift across the missile's line: neither saved more jets. A margin of 1.2 or 1.4 did as well in matches but beat this fight's missiles with only 0.1 s to spare.

**If missiles come to feel pointless,** `Flares: Hard bots: start early by` on F1 is the lever: 1 brings strong locks back.

## 2026-12-29: The dev menu has a tab per jet and one for gameplay

**Owner's ask.** "a separate tab for rate jet, radius jet, and gameplay (everything else)."

**Decision (agent).** A slider is on a jet's tab when it moves that jet alone; what both carry or share (missiles, flares, health) is gameplay. The four bot numbers named for one jet (its arrival speed, the two-circle speed, limiter off after the pass) went from the Bots page to a Bots page on that jet's tab. Changing from one jet to the other keeps the page, to compare them. Only what is shown moved: each value keeps its key and its place in the list, so saved values, replays and the lobby packet are as they were (no new protocol).

## 2026-12-29: SAM sites need line of sight, and say less

**Owner's ask.** "Remove the text on screen about the sam truck countdown. Just have a momentary "SAM site detected" and label the site on the map with "SAM". Also ensure SAM sites have line of sight to detect and launch at aircraft".

**Decision (agent, on how).**

- **Text.** All the SAM lines go, not only the countdown: the distance to their reach, IN SAM RANGE: TURN BACK and SAMS REACH EVERYWHERE too ("just have"). "SAM site detected" shows for 2.5 s when one comes up, once for the first ten together. The TSD still has the line of their reach, faint for the half minute before.
- **Line of sight.** Until now a truck fired through mountains. Now the straight line from its mast to the jet must clear the ground, for the 4 s before the first missile and at each launch. Losing sight starts it over. A missile in flight is a heat seeker and does not need the truck.
- **Trucks that hunt.** With line of sight alone a match could go on for ever: of the ground 16 to 30 km from the middle, 27% has a 1.2 km turn nobody sees at 60 m up. So from 7:45 a jet no truck has fired at for 15 s gets one on high ground near it. Where these stand depends on the fight, so snapshots carry them (1 byte, and 12 for each): protocol 43, replay version 26.

**Measured,** Hard bots, 300 matches each, before → after: 1v1 median 338 → 338 s, longest 499 → 488 s, ended by trucks 38 → 38%, rate jet wins 48 → 48%; 2v2 median 295 → 295 s, longest 504 → 485 s, trucks 28 → 28%, rate jet 43 → 43%. Bots don't use mountains against the trucks, so nothing moves.

**Can a jet hide?** Two test pilots that never shoot, start at 8:20 in valleys 25 km out and keep to ground no truck sees, 80 matches: without the hunting trucks 40 were still going at 30 minutes; with them all ended, the longest at 10:28.

**Alternatives.** Trucks that ignore the ground beyond their circle: not what was asked. More trucks at fixed places: the ground repeats without end, so some valley is always left.

## 2026-12-29: The main derivatives are curves

**Owner's asks.** "I want the game engine driven by control and stability derivatives (full plots)", then "each curve (and we don't need ALL of them, just the main ones) should be fit to a n-order polynomial" and "CL-alpha is the exception, as that should be the most complicated and needs historesis for the stall".

**Before.** The engine already was the textbook six-degree-of-freedom model (240 Hz, quaternion, gyroscopic terms). Only CL changed with angle of attack; every other derivative was one number.

**Which curves (agent).** Nine: stability `Cma`, `Clb`, `Cnb`; damping `Cmq`, `Clp`, `Cnr`; control `Cmde`, `Clda`, `Cndr`. Cross terms and side force stay single numbers, most of them 0. CL keeps its 12-point plot and the stall's hysteresis, unchanged.

**Order 3 (agent).** Up to 35° a cubic is within about 5% of the data for most curves; the F-16's `Clb`, `Clp` and `Cnb` are worse (16 to 20%), as its data jumps about. Orders 2 and 4 were tried too. A cubic is set by four values, at 0, 20, 40 and 60°, which can be tuned by hand where polynomial coefficients cannot. F1's new "Curves" page draws all nine, has those four as sliders and writes out the polynomial.

**Data.** Rate jet: F-16, NASA TP-1538, through github.com/isrlab/F16Model.jl (MIT). Radius jet: F/A-18 HARV, the polynomials in Chakraborty, Seiler and Balas, JGCD 2011, tables 8 and 9. Only the shapes are used: each curve is scaled to start at the number that jet already had, so low-angle handling is as it was.

**Where the game leaves the data (agent).** The radius jet's `Cma` is much flatter than the F/A-18's: with the real one the tail could not take it to its own 41° stall. The rate jet's `Cndr` from 20 to 40° is a little lower than the F-16's, or it rolled faster in a hard pull than before. The scripted push of the nose in the stall (`StallPitchBreak`) went from 0.40 to 0.42 (rate) and 0.44 (radius), and the rate jet's `WingDrop` from 0.095 to 0.085, so that stalls stay as they were.

**Measured,** single numbers against curves, 4,000 m. The flight computer solves the same curves for its surfaces, so an ordinary pull is the same: from 330 kt, 8 s of full pull turns the path 133 and 133° (rate jet), 161 and 162° (radius jet), at the same end speed.

| 90° of roll | Rate jet | Radius jet |
|---|---|---|
| no pull, 251 kt | 0.55 → 0.55 s | 0.53 → 0.53 s |
| full pull, 251 kt | 1.35 → 1.38 s | 1.82 → 2.28 s |
| full pull, 194 kt | 1.58 → 1.60 s | 2.02 → 2.58 s |

The radius jet rolls slower deep in a pull because the F/A-18's rudder loses more than half its power by 40°. Stalls from 156 to 253 kt last 2.0 to 2.5 s (2.0 to 2.6) in the rate jet and 1.9 to 2.9 s (2.0 to 3.1) in the radius jet.

Balance benchmark (Hard bots), rate jet's share, single numbers (1,000 fights a set, ±3) and curves (3,000, ±2): unrestricted 51 → 52%, two-circle 70 → 70%, one-circle 39 → 39%, goals 50, 70 and 30.

**Not done, and the owner's to decide:** letting the curves fly the stall in place of the scripted nose push and wing drop, and tuning the two jets further apart.

The new sliders are sent online with the rest: 362 values, at worst 864 bytes of the 1,200 a lobby packet may have. Protocol 45, replay version 28. (44 and 27 were kept free for other open work.)

## 2026-12-29: Flares fade with the missile's distance, and a held burst keeps growing

**Owner's ask.** After a free-for-all where one bot beat about 20 missiles: flares should be "less effective the farther away" the missile is, so one burst is not "very effective against all 5" on you. "We need to use distance, not seconds." Full strength "within like half a mile", "about half strength at 1 mile", "almost useless beyond 2 miles". And the burst: "lower that multiplier", "remove the cap", since "if you drop like 60 flares, then it should break almost anything".

**What it was.** A pair took 1 × closeness (×3 inside 1 s to impact, falling to ×1 at 6 s and never less) × 1.7 per pair of the last second, capped at ×4. So flares kept a third of their strength at any distance, and the burst stopped growing at the 4th pair, a third of a second in.

**What it is** (`World.FlareStrength`, `LockDef.FlareChunk`, `FlareFull`, `FlareHalf`, `FlareBurst`). 2.4 × strength × 1.13 for each of the jet's pairs still burning. Strength is 1 out to 0.5 NM, then 1 / (1 + ((d − 0.5) / 0.5)³): 50% at 1 NM, 11% at 1.5, 4% at 2. There is no cap; as a flare burns 3 s, the growth levels off after 25 pairs, at 21 times the first. Inside 0.5 NM a held button takes off 37 in 1 s, 150 (the strongest lock) in 2 s with 36 flares, 628 with 60. All four numbers are on F1.

**Bots.** Hard bots work out what a press would take off with the same rule, so they follow the curve. Two changes (agent): never early from beyond 1.5 NM (`BotFarthest`), and the margin goes from 1.6 to 2.5, because a growing burst does most of its work at the end. At 1.6 and at 2 the owner's fight that PR 279 set out to win was lost again, 20 of 20; at 2.5 the bot lives 20 of 20.

**One burst against five missiles** (100 lock each, 0.5 NM apart, the jet flying straight, flares held 3 s), beaten:

| Nearest at | Before | After |
|---|---|---|
| 0.5 NM | 4, the 5th with 1 left | 3, the others with 48 and 84 left |
| 1 NM | 3, the others with 1 and 2 left | 2, the others with 48, 84 and 93 |
| 2 NM | 1, the others with 1 to 2 | 0: 48, 84, 93, 97, 98 left |

**Hard bot matches,** 250 a row, before and after:

| | Missiles that kill | Most beaten by one jet, average (most) | SAM kills a match |
|---|---|---|---|
| 1v1 | 6.4 → 10.1% | 3.1 → 2.5 (10 → 8) | 0.30 → 0.31 |
| 2v2 | 6.0 → 8.3% | 4.9 → 4.3 (11 → 10) | 0.43 → 0.44 |
| 4v4 | 6.3 → 8.0% | 6.6 → 6.1 (16 → 16) | 0.67 → 0.62 |
| Free-for-all, 8 jets | 6.1 → 10.4% | 6.9 → 5.4 (14 → 10) | 1.63 → 1.51 |

That sits between the bots before PR 279 (11% in 1v1, 16% in 2v2) and after it. The distance curve alone changed little: bots' flares do most of their work inside 0.5 NM. Turning still beats a quarter to a third of all missiles, which this does not touch.

**The jets.** Benchmark, rate jet's share: 48 / 66 / 34% (unrestricted, two-circle, one-circle; goals 50 / 70 / 30), from 52 / 69 / 37. The trucks still end 38% of unrestricted fights.

**Easy and Medium** still flare from 2 s to 0.3 s, which no longer beats a strong lock, so missiles kill them more often: in 100 Medium v Easy 2v2s, Easy's missile kills went from 35 to 67. Hard still beats Easy 92% in 1v1.

Protocol 46, replay version 29.

## 2026-12-29: Locks from as far as the jet's own radar sees

**Owner's ask.** "allow locks from that same 8 NM distance please": the 8.1 NM at which a jet's own radar picks someone up. Lock stopped at 5.4 NM.

**Decision (agent).** `LockDef.Range` is 15 km, the radar's range, and a test holds the two equal. Nothing else moves. Distance still makes no difference to how fast lock builds (owner, 2026-12-24), and a low jet the radar can't see still can't be designated, so not locked. The enemy base in attack and defend can be locked from there too.

**What it gives.** Head-on, lock builds slowly (1.5 a second on a cold jet, 4.5 on a hot one), so the extra 2.7 NM is worth about 17 to 50 lock at a closing speed of 860 kt, and a missile reaches 11.7 NM. From behind it builds at 30 a second and more, but a missile fired at a jet running straight away reaches 4.6 NM at 8,000 ft and 5.8 at 20,000: a full lock there can still be a wasted missile.

**Bots don't waste them.** They fire only with the target inside the missile's reach (`Aircraft.LockInRange`). In 360 Hard bot matches 9 of 3,676 missiles left from beyond 5.4 NM, the farthest from 6.6. In 1v1 they shoot 12% more, and early shots carry less lock: 6.7% kill, from 9.7%; 2v2 and free-for-all move less than a point. The HUD does not show that check to a player; a cue is on the roadmap.

**The jets.** Benchmark with this, the flare change and the derivative curves, rate jet's share: 50 / 67 / 34% (unrestricted, two-circle, one-circle; goals 50 / 70 / 30).

**Known.** A missile's motor is seen from 5.4 NM (`SimConfig.WarnMotorRange`), so one fired from farther gives no warning until it is that near.

Protocol 47, replay version 30.

## 2026-12-29: A resolution cell for each kind of radar, a sweep you can see, and a jet radar the ground blocks

**Owner's ask.** The ground radar "should have a visual effect on the jet when it gets hit", and its cell should be "much more coarse than the jet radar, meaning jets should appear as a single return if they are in formation. Maybe 75% of what that distance is today". The onboard radar "should still have a res cell, but be much tighter". Then: the ground radar "should have like a visible sweep graphic on the TSD, and then if your jet gets hit, it should have some sort of kind of graphic on your jet showing that it's been tagged". And: "fix this so jet radar is blocked by terrain, and can pick up any targets above 1000 ft (if they have line of sight)".

**Before.** The ground sweep was one instant for everybody. No radar was blocked by anything, and a jet's lost targets under 5,000 ft above the sea beyond 5 km. One distance, 200 m, served both radars.

**Calls (agent).**
- **Ground radar 150 m** (75% of 200, about 500 ft), chained as before.
- **Jet radar 50 m** (about 165 ft), a third of it and about four wingspans: close enough to need real formation flying, and enough room not to touch. Both are on F1, Gameplay tab, General page.
- **So a loose formation hides its number from the sweep but not from a jet whose radar is on it** (15 km, ahead of its nose). To fool that too takes the tight one, and eyes inside 3 km still break it.
- **The HUD says which:** IN FORMATION, or IN TIGHT FORMATION.
- **The effect** is a green line over the skin from nose to tail with a glow that dies behind it, 1.7 s. It is on every jet the sweep sees and nobody under the floor. It gives nothing away: the sweep puts the same jets on the map at that moment, and how many fly together can only be made out from near.
- **The sweep is a beam that goes round,** clockwise from north about the middle of the map in 5 s, drawn on the TSD with a glow behind it. It is the rule, not only a picture: each jet is seen, its blip placed and its skin lit as the beam passes. A formation is seen at once, by the first of its jets the beam reaches. The beam follows from the clock, so it isn't sent online.
- **1,000 ft over the ground** (`RadarFloor`), since much of this map stands higher than that over the sea. Lower jets still show inside 5 km, as before, if nothing is in the way. The ground radar keeps its 5,000 ft over the sea and sees over everything.
- **Lock follows the radar's rules too** (`Sensors.Open`): line of sight, and a jet under 1,000 ft only inside 5 km, now that lock reaches as far as the radar. Without that, an enemy only a teammate sees, or one lost in the last 6 s, could be locked where your own radar can't see it. Ground targets are not radar contacts and lock as before. Missiles in flight are as before. Eyes (3 km) are not blocked: not asked.
- **A contact that slips behind a ridge or under the floor is held 1 s** (`RadarHold`), so one on the edge doesn't flicker. Then the TSD shows its last ground-radar ping, if it has one, and a designation lasts 6 s as LOST, as it does for any lost contact.
- **One check for line of sight,** `Terrain.Clear`, shared with the SAM sites. It steps far while the line is high over the ground.
- **Bot wingmen fly closer,** 90 m out and 60 m back a place (120 and 80), and hold it more firmly. They had been settling well behind their place, which 200 m mostly hid. Behind a level leader, all four now stay one blip all the time (17% of it before the change, at 200 m). Behind a leader turning at random, 200 one-minute flights: 40% of the time (17% before), with one mid-air (none before).

**Measured,** Hard bots, balance benchmark at 1,000 fights a row (±3), rate jet's share before → after: two-circle 66 → 65%, one-circle 43 → 39%, nothing set 52 → 51%. `BalanceHarness 40`, before → after: 1v1 fights last 282 → 270 s, 2v2 195 → 169 s, 4v4 171 → 183 s, with no trend in how they end. The first merge comes at the same time (70 and 66 s), as bots fly to where the enemy should be when they see nobody. Bot teams with no person leading don't fly formation on purpose.

**Alternatives.** A cell that widens with range, as a real radar's does: harder to learn than one number, as in 2026-12-22.

Protocol 48, replay version 31.

## 2026-12-29: A turn beats a missile by the g it needs

**Owner's ask.** Bandit 7 beat his missile "with a simple turn from beyond 0.5 NM", and it "barely stressed the missile": "It should be based on distance and required G for the missile. Right now it looks like it's a bit too strong." Then, on a first version with a separate distance factor: "Do we need to have distance factor into the G?", to be settled by firing at different distances, aspects and turns.

**Found** in the replay (seed 322708192, 1:24). Launched at 1.10 NM and 21,000 ft with 44 lock, it was "shaken off" 1.8 s later at 0.90 NM; no flares, and the target's heat was adding 20 a second. The drain was the missile's pull as a share of the most it could make at that moment. Just off the rail at 640 to 780 kt it could make only 5 to 7 g and needed about 8, so it read as 100% strain.

**Found by the shot grid:** a missile flies two steps a tick, but its target stood still between them. Close in that looked like a jump aside, so in the last 0.1 s every missile needed 20 g and lost 8 to 11 lock for nothing. The target now moves between the steps.

**Decision (agent), replacing the share of its limit (owner, 2026-12-24).** 100 a second × (the g it needs / 13)³, at most 1; no distance. The 13 falls with the root of the air's density above 10,000 ft (and rises below it), because the fins have less to pull with and jets turn wider up there. Only the g the target's own turn causes counts, at most twice its g across the missile's line of sight; the rest, the missile lining up after launch, is free. All on the F1 Lock page.

**Why no distance factor.** The g a missile needs already falls with distance: for the rate jet's hardest turn seen from behind at 25,000 ft it peaks at 6.9 g from 0.5 NM and 3.5 g from 3 NM. With the square, small pulls over a long flight still added up; the cube makes them nearly free.

**Why lining up is free.** Asked for next: "crossing shots at close range should be very hard to hit. I mean, they still should be possible" (then "not necessarily very hard"), and "it should be hard to defeat a missile with no flares, but ... just ensuring maneuvering is still effective if all you have is maneuvering". A shot across from 1 NM lost over 150 lock on a jet flying straight, all of it to the missile's own turn onto its lead. Now that takes nothing, and a hard break 50 to 150. At 0.5 NM with the nose on the target it cannot turn fast enough at all; 15° ahead, it can.

**Tried first: a free window,** until the missile was lined up, 3 s at most. The owner: "3 seconds. That seems like a lot, right? What if we shoot close?" It was: head-on from 0.5 NM a missile arrives in 1.7 s, so the target's turn cost it nothing. Hence no window, but a cap from the target's own g. 2 rather than 3 times: at 3 a hard turn from launch beats any lock across from 1 NM.

**What it takes with no flares** (BalanceHarness `defeats`: real jets fly breaks, reversals, beams, runs and dives; the numbers are the most lock beaten). The best defence against a shot from behind at 1 NM, a break down and in about 3 s out, beats 99 (rate jet) and 72 (radius jet, 5 s out); half of Hard bots' missiles leave with 62 or more. 1 s out it beats 38, from launch 18, and running beats nothing.

**Bandit 2.** The owner's four missiles at a slow jet, 150 lock each (seed 332610094), all fell to flares: 44 beat the first two together, 36 each the next. Turning took 4 to 24. Fired 8 s apart instead of 4.5, one of four kills in 98% of 40 reruns. The flares are unchanged; `FlareBurst` 1.09 for 1.13 would make a full lock cost about 50 flares, not 38, and is the owner's call.

**Hard bots,** 200 matches each, main with the radar rework → this: missiles that kill 9.3 → 14.7% in 2v2 and 6.9 → 13.7% in 1v1; turned off 27 → 9% and 35 → 13%. They turn to the beam and hold it, one of the weaker defences in the table; a late break is the follow-up.

Protocol 49, replay version 32.

## 2026-12-29: Flares do nothing from 1.5 NM

**Owner's ask.** "At 1.5 miles, it should be basically flares are doing nothing"; it should "go to zero at like 1.5 nautical miles". This replaces the tail of the curve in "Flares fade with the missile's distance": 11% at 1.5 NM, 4% at 2.

**What it is** (`World.FlareStrength`, `LockDef.FlareFull`, `FlareNone` in place of `FlareHalf`). Full out to 0.5 NM, then a smooth S (1 − 3x² + 2x³) down to 0 at 1.5 NM. It passes through half at 1 NM by itself, so his other two numbers still hold. Both ends are on F1.

**The burst stays at 1.13 a pair** (owner): 1.09 was tried and turned down; the distance is what to tune.

**What it gives.** His aim for a salvo: four in rapid fire may be beaten together, four about 3 s apart "should put someone in a bad spot". Four full-lock missiles at a Hard bot from astern, 200 runs a row, on top of the turn rule above; runs where the jet is hit, and flares used (of 120) by those that live:

| Fired from | 0.4 s apart | 3 s apart, before | 3 s apart, after | 4.5 s apart, after |
|---|---|---|---|---|
| 0.8 NM | 13%, 35 | 19%, 82 | 20%, 83 | 100% |
| 1.5 NM | 0%, 39 | 0%, 96 | 0%, 100 | 100% |
| 2.5 NM | 0%, 42 | 0%, 114 | 22%, 117 | 100% |

So 3 s apart mostly costs the target its flares, not its life; the end of the curve is not what decides it, because bots hold their flares until a missile is well inside it. In whole matches (100 a row) the missiles that kill stay within a point: 1v1 14.4 → 13.6%, 2v2 12.9 → 13.0%, 4v4 13.8 → 14.7%, free-for-all 13.3 → 13.4%.

Protocol 50, replay version 33.

## 2026-12-30: SAM sites come up ring by ring, each ring on its own clock

**Owner's ask.** First, on a call, no "perfect ring" of sites. Then, 2026-12-29: "SAM sites should randomly spawn (outside the range of any existing site) based on distance from the center of the map." After a simulation of that, 2026-12-30: the outermost ring "should spawn a random SAM site every 30 seconds, weighted toward areas that don't have a site. Each ring should be independent and spawn randomly at different intervals. That will be how the whole map gets covered." After a simulation of that: "Nothing should spawn within 15 NM from the center before 4 min", beyond 25 NM every 15 seconds, 15 to 25 NM every 60 seconds, then 5 to 15 NM the first at minute 5 and then every 2 minutes, center at 11 minutes. And after that one: "remove the center one all together", "There should be a max overlap possible with site locations. Sites should stop spawning once there is no longer a valid spawn location (based on that max overlap, say 15% area)", "The 5 NM ring should be a 10 NM ring, and SAM sites should have a 7 NM range. Their missiles should have a longer burn time and sites should always fire 2 missiles ( 3 sec apart)", and sites "weighted toward not covered space". Last: "Once there are no more valid sites then the center can be used. let's try slightly more allowable overlap too and see how that plays." This replaces the ten trucks that drove in from 1:00 and the ones that came up inside their circle from 6:00.

**Decision (agent, on how).**

- **The outermost ring** goes to the map's edge, corners included. Every time is on F1, Gameplay tab, with the reach ("We can also play with the radius of the SAM site") and the overlap.
- **The middle, inside 10 NM, opens when the last of the three rings is full**, and then takes one every 2 minutes until it is full too: one or two, the first between about 9:00 and 13:00.
- **The overlap is between any two sites:** 20% of what one reaches. 15% gave 24 sites and 85% of the map in the end, 20% gives 27 and 91%, 25% gives 33 and 96%, 30% gives 38 and 99%, but the last then comes up as late as 17:00 to 19:00. Counting what all the others reach together was tried: it leaves the 10 to 15 NM ring without a site in some matches.
- **They stay put.** A site that drove would run into another's reach.
- **Weight:** the fourth power of the distance to the nearest site, 40 km at most. Whole numbers on whole 1 km cells, so every machine draws the same.
- **Once the last site is up, a jet no site has fired at for 15 s gets one near it** (`SamSites.Hunted`), as it did from 7:45 before, so a match still has to end: a tenth of the map stays uncovered, and hills hide a jet in the rest. Before that it goes only for a jet past the map's edge.
- **Missiles:** 50 s of burn (35 before) at a little more thrust, and 75 s of life. The second of a pair goes only to a jet the site still sees, since "SAM sites should only fire when they have line of site". Both leave with the same lock; each further pair has 15 more.
- **"SAM site detected" shows only for a site within 10 NM.** With one every 15 s it would be on the screen for minutes.
- **Bots** stay within 10 NM of the middle and out of reach, with 10 s notice as on the TSD, and caught inside they take the shortest way out (`SamSites.WayOut`): without that about twice as many teams that wait at home were shot down when a site came up on them.
- **The TSD** shows a site's reach as one quick, faint turn of an amber beam (0.7 s) that fades over 2.2 s, every 5 s, each at its own moment, in place of an outline. A beam that turned all the time came first; the owner found it too much: "much more subtle. Like a quick rapid sweep and fade over time".

**Tried and dropped** on the way: ten trucks at uneven bearings and distances that drove in (still read as a ring), five at random bearings (a side open by up to 160 degrees), one site at a time closing on the middle, five rings at 30 s, 1, 2 and 4 min with the middle at 8:00, and four with the middle at 11:00, a 4.9 NM reach and up to 100 sites.

**Measured.** Hard bots, 200 matches a size, main (756b9b7) to this: 1v1 median 233 to 238 s, longest 458 to 802 s, ended by SAMs 41 to 27, rate jet's wins 37 to 42%; 2v2 median 228 to 228 s, longest 476 to 814 s, ended by SAMs 45 to 25, rate jet's wins 45 to 44%. Half are over by 4:00, 81% by 8:00, 90% by 10:00 and all by 14:00 (all by 8:00 before). Two bots that only defend: 40 of 40 over, the last at 14:38. Two teams that wait at home (Cap): 40 of 40 over, the last at 13:34.

Protocol 51, replay version 34.

## 2026-12-30: Attack and defend: bombs, a small island chain, 15 NM

**Decision (owner).** "Make it so jet's carry a air to ground bomb that can be dropped on the airbase. Missiles can no longer be used against the airbase. The base should take two bombs or a bomb and some gun runs to destroy. Remove all the islands and make the base just a small island chain. We probably don't need to start as far away. (make it 75% the distance it is now)." And: "Carrier group should arrive at base island at 6 minutes". This replaces the island, the 20 NM, the lock on the base and the health per attacker of "Attack and defend on an island, in two rounds".

**Decisions (agent).** What the owner left open:

- **One bomb per attacker, none for the defenders.** Two jets that both hit take the base at once; a lone attacker needs its gun as well. F1 has the number.
- **The missile button drops it, with the base designated.** Nothing else can be fired at the base, so no new key, and nothing new in an input.
- **A mark on the HUD shows where it would land,** green with DROP when that counts. A free-falling bomb with no mark would be a guess, a guided one no flying at all.
- **A hit is anything within 120 m of the base's middle,** all or nothing: "two bombs" should mean two.
- **The base's health no longer grows with the team,** since two bombs is a fixed number. It makes attacking easier the more there are (table in design.md); per-size health would even it out but break the rule.
- **A gun round takes 0.75 (was 1.5):** at 1.5 one run finished what a bomb left, and "some gun runs" is more than one.
- **A bomb is a missile that only falls** in the code (`TrackKind.Bomb`), so snapshots, replays and the debrief carry it as they are.
- **The carrier group stops where its ships run out of water,** and comes in at least 45° off the line of the chain. Straight along it the outer islands held it 5 km short.
- **Bot defenders wait 12 km out, not 6, and chase to 18, not 12.** From 15 NM the attackers were over the base before the defenders had met them, and won 85 to 100%.

Protocol 52, replay version 35 (51 and 34 are the SAM sites').

## 2026-12-30: Attack and defend: a debrief between the rounds, a full second round, a hidden attack

**Decision (owner).** "There should be a debrief between attack and defend switches. Also the second round shouldn't end once the first rounds winning time is surpassed, we can just wait until the end of the round. The defending team shouldn't start facing the attackers, it takes away the "where are they coming from" surprise." This replaces the "time to beat" and the start behind the base.

**Decisions (agent).** What the owner left open:

- **The debrief opens by itself, and a key ends it.** Offline round 2 waits for the player. Online the host starts it for everyone, and it starts by itself after 2 minutes in which the host touched nothing: any vote or "everyone ready" would let one idle friend hold the rest.
- **Who wins the match stays as it was:** both took the base, the sooner. Only the early end is gone.
- **The defenders' heading is a plain random draw,** also toward the attackers at times. Never facing them would itself be a hint: not in front.
- **The carrier group comes from a side of its own.** It always came from the side opposite the attackers, so it gave them away on the TSD from the first second.
- **The first ground sweep is at 30 s here, not 10.** At 10 s it showed every high attacker before anyone had turned. No earlier contact is possible: a jet's own radar reaches 8 NM.
- **Bot defenders lose the attackers' start too,** which they had flown to without any radar. They circle until it shows one. Circling opposite ways round covered more but had them collide; so one way, on separate rings.
- **The HUD's clock counts down in this mode.** Its label said "carrier group arrives in" over a clock that counted up since matches lost their time limit.

Protocol 53, replay version 36.

## 2026-12-30: Keybinds on every Esc menu, a jet that flies on under it, slow down on Square

**Decision (owner).** "Keybinds needs to be on the main esc menu from any screen. Keybinds needs to be set by each player during online play. No game inputs while in the menu (jet just keeps flying as it was). Speedbreak should default to square instead of left bumper."

**Details (agent).**

- **One page, two ways in.** `KeybindsPage` sits over the Esc menu, as Send feedback does; Settings opens the same one. Back or Esc returns to where it was opened. A binding is saved on the player's own PC and never sent, so a joined player changes theirs like the host.
- **The page outlives the screen under it.** When the host launches, a match ends or a round begins while someone is binding keys, the menu stays up over the new screen; otherwise the key meant for a slot would fly the jet.
- **"As it was" is the bank, the pull and the power** (`PlayerPilot.LetGo`), where before the autopilot levelled the wings. A turn goes on turning, so the bank is held; a stick left alone in a hard turn overbanks into a dive within seconds. A roll stops at the bank it had, as it would otherwise go on for good. What is only held for a moment ends: limiter off, speed brake, gun, flares. When the ground gets in the way the autopilot takes over and flies straight on until the menu closes, so binding a key is not a crash.
- **Slow down is on X**, which is Square on a PlayStation controller, and D-pad left is free. The default was D-pad left, not the left bumper, which is limiter off and stays so. A saved file with slow down on either of those two moves to X once, unless X is already used in flight; any other button is the player's own choice.
- **X also starts a match**, so flying controls on a button held since before the screen came up do nothing until it is let go.

## 2026-12-30: Bots that defend the airbase better

**Decision (owner).** "We should also train bots to get better at defending", and "Run the sim and keep trying different techniques for defending bots".

**What was wrong.** Bots saw a bomber some 50 s before its bomb fell and were on it, but met it head-on far out, passed it and were 8 to 13 km from the base when the bomb fell. In a team two often went for the same one.

**Tried** (Hard bots, share of round 1 the attackers win, so lower is better; ±5 points at 100 matches):

| technique | 1v1 | 2v2 | 4v4 | matches |
|---|---|---|---|---|
| Before (circle, then to and fro toward the last contact) | 33 | 60 | 81 | 200 |
| Patrol: figure of eight, spokes, orbit (with radar marks, memory, spreading out) | 39 / 54 / 41 | 59 / 62 / 59 | 66 / 76 / 81 | 100 |
| + stay within 9 km of the base | 45 | 69 | 74 | 100 |
| + swing 2.5 km wide to come in behind | 47 | 72 | 88 | 100 |
| + rush out at 450 m/s | 46 | 65 | 76 | 100 |
| + press head-on gun shots | 42 | 59 | 66 | 100 |
| + run down whoever got past | 36 | 52 | 40 | 100 |
| + run down, engage from 4 / 15 km (8) | 39 / 42 | 67 / 47 | 59 / 51 | 100 |
| + run down, slow for the pass | 39 | 46 | 55 | 100 |
| + run down, nose right on it | 30 | 41 | 47 | 100 |
| + the same, inbound attackers first | 30 | 49 | 56 | 100 |
| + the same, chase to 25 km (18) | 33 | 52 | 49 | 100 |
| + the same, an attacker each | 29 | 33 | 34 | 100, fresh |
| + an attacker each, slow for the pass, engage from 12 km | 29 | 23 | 28 | 100, fresh |
| **an attacker each, no lead or dash on the way out (taken)** | 20 | 29 | 30 | 100, fresh |
| an attacker each, without the run down | 44 | 54 | 55 | 100, fresh |
| an attacker each, without memory | 30 | 38 | 32 | 100, fresh |

**Decisions (agent).**

- **An attacker each, and run down whoever gets past.** These two do nearly all of it. Coming in behind and rushing out both make it worse: they give up the head-on gun pass or overshoot the turn after it.
- **The simplest version that gets there.** Slowing for the pass and engaging from 12 km gain a little more at 2v2, but push attacking down to about one in four.
- **No more knowing the unseen.** For 20 s after a hit, defenders knew every attacker within 6 km of the base. Now they only know to come back to it.

1v1 is as it was: 600 matches a side, 29% before and 31% after.

## 2026-12-30: Bombs brake as they fall

**Owner.** "Bomb physics needs to be evaluated. I dropped a bomb from 7 NM out and hit -- That shouldn't happen".

**What it was.** No fault in the fall. The bomb left with the jet's own speed and had drag close to a real smooth 1,000 lb bomb's (the Mk 82 database, DTIC ADA329921: 0.15 below the speed of sound, 0.36 above), and from 15,000 ft at 650 kt in a 45° climb, or level from 25,000 ft at 750 kt, such a bomb does carry 7 NM. What isn't real is hitting with it: the mark on the HUD has no error and there is no wind.

**Decision (agent).** The bomb gets a tail that opens after 1 s, as the Snakeye's and the later air-bag tails do for close, low runs. Its drag for its weight is the Snakeye's, 0.0189 ft²/lb (US patent 4112843), scaled to 1,000 lb: 1.74 m². No cutoff in range or height, just the fall. At most 0.9 NM from 8,000 ft at 600 kt, 1.4 NM from 25,000 ft at 750 kt, 2.5 NM from 40,000 ft at 1,000 kt.

- **Against more drag on the smooth shape:** no real smooth bomb has it, and an in-between number is a guess.
- **Against scatter that grows with the fall:** luck, where a braked bomb takes flying.
- **The mark leaves the screen from high level flight,** since the bomb now falls some 40° under the nose from 3,300 ft. An arrow at the bottom edge stands in, and a dive brings the mark back up.
- **Bots drop at the end of the dive.** Level drops cost attackers their gun run (24% of 1v1 and 11% of 2v2 rounds won over 100 matches); flying the bomb's fall onto the base over the last 1,200 m of the dive gives 35 / 29 / 32%, against 37 / 27 / 30% before.
- **The mark is worked out at the simulation's own step.** At the coarse one it had, the tail opened late and the mark was 13 m off.

Protocol 54, replay version 37.

## 2026-12-30: One normal turn, a share of each jet's critical angle

**Decision (owner).** "I want to get rid of the 3 types of turns (soft turn, full turn, and limited off turn) and replace it with a unified normal turn vs limiter off turn." "I want to keep limiter off as it is." "... tuned per jet (because a single 12 or 16 degrees doesn't take into account the different jet's critical AoA). Can we add a slider to see what % of critical AoA feels right for each jet?"

**Details (agent).**

- **The Ctrl pull is gone,** with its keybind and `BuffetStick`. The pull key and a full stick stop at the same angle; part of the stick is still part of the pull.
- **`PullShare` times `LiftCurve.CriticalAngle`,** so the limit moves with the lift plot. The g limits stay.
- **Starting values, for the owner to tune by feel: 75% in the rate jet (18°) and 57% in the radius jet (20°).** Before, the pull went to 100% (24°) and 86% (30°), and he found it bled too much speed.
- **`MaxAlpha` stays, and is no longer the normal limit.** The limiter-off pull goes fast up to it and creeps on, and the buffet, horn and vapour are scaled by it. Lowering it would have changed all of that. A test holds the limiter-off flight equal to the last bit whatever the share.
- **The slider takes the place of "Max angle of attack (deg)",** so the lobby packet has as much room as before. A value saved for the old slider is ignored: it would have moved the limiter-off pull.
- **The HUD's LIMIT goes by the angle.** It went by the buffet, which is weak at a low share.
- **Limiter off is now also a harder turn when slow.** The normal pull leaves lift unused: from 130 m/s the radius jet's path turns about 15% further in 1.2 s with the limiter off, where it was level before, and pays in speed. It follows from the ask.
- **Bots pull to the same limit,** so they change with the slider. A bot's deeper pull for a gun shot in the radius jet has nothing left to use below 69%.

**Tuned by what it costs (owner, same day).** "Can we tune what a "normal" turn is based on what % of corner speed we should exit a 180 turn with if we enter at 120% corner speed?" F1 flies that turn on the sliders as they are and shows the exit speed under the full pull slider. The slider still sets the angle: a target exit speed as the setting itself would shift with every other flight slider, and at low height the rate jet can't meet one.

Protocol 55, replay version 38.

## 2026-12-30: The nose is calm at low speed

**Owner.** "Guns kills need to be easier up close, and I think this is tied to the "twitchiness" of the jets. It's very hard to get the reticle on target because the jets are flailing around at low speed. The jets need to be much more damped and stable". No F1 slider for it: "we don't need a slider here".

**What it was.** The flight computer asked for the same sharpness at every speed. At 200 kt the tail can't give it: it takes about as long to swing over as the whole correction. A 0.15 s tap of the pull threw the nose up 10° (rate jet) and 13° (radius jet), back past where it started, and on for over a second.

**Decision (agent).** Under 20 rad/s² of pitch acceleration from a full elevator (`FlyByWire.SharpFrom`; about 460 kt in the rate jet and 350 kt in the radius jet at 3,000 m) `PitchSharpness` and `RateSharpness` fall together, to no less than 35% (`SlowSharpness`). The same tap now moves the nose 3 to 4° and it stays within 2° of there.

- **Measured with a stand-in pilot** (0.2 s late, an unsteady hand, stick or tapped keys) behind a weaving jet or a Hard bot at 180 to 250 kt, 300 to 550 m back: a gun kill within 30 s in 13% of runs before, 24% after. Tapped keys gain most.
- **It is the shooter's own nose.** Calming only the target changed nothing; calming only the shooter gave nearly all of it.
- **Not the roll.** Capping how far a slow roll coasts on gained nothing, so the rate jet keeps its faster roll (2026-12-26).
- **Not more stick smoothing.** It made aiming worse: more delay.
- **Price: a slower full pull when slow.** 90% of its angle comes after 1.1 s at 200 kt in the rate jet (0.6 before), 2° less turn in the first 3 s.
- **Limiter off keeps its full sharpness.** A 25% floor aimed no better and let a jet at 90 kt sink through its alpha limit.
- **Gun damage and spread are as they were.**

Bots, 333 1v1s of each kind, before and after: rate jet's share unrestricted 55 / 56%, two circles 82 / 81%, one circle 33 / 33% (±6).

Protocol 56, replay version 39.

## 2026-12-30: A slow bot keeps a shot that is nearly on

**Owner.** Asked why Bandit 1 left a clear shot at 2:53 of a 1v1, and whether the logic is sound; then yes to the fix.

**What it was.** Not a tactic. The last rule of `Autopilot.ApplySafety` levels off any jet under 55% of its best turn speed. That speed grows with height (569 kt at 19,400 ft), so it came on at 313 kt, with 13,000 ft under the jet and no stall. The bot rolled off for a second and ended 50° off a shot that was 9° away. In 200 Hard 1v1s, one broke off an attack like it (the gun within 15° inside 1,100 m) in 24% of fights.

**Decision (agent).** With the gun's lead within 15° of the nose inside 1,600 m (`BotShotSlowCone`, `BotShotSlowRange`) and 1,500 m over the ground (`BotVerticalFloor`), a bot levels off only under 40% (`BotShotSlow`). Every level, not the `Classic` yardstick. A wider cone (30°) won no more fights. In that fight, flown again with the person's stick as recorded, the gun is on 1.7 s later.

It is about not looking foolish, not strength: on fresh seeds the changed bots won 203 of 400 1v1s and 104 of 200 2v2s against the old ones, and lost as many jets to the ground (3 to 3, 9 to 8).

No protocol or replay version: bots fly on the host and a recording holds their stick.

## 2026-12-30: The rate jet's engine 10% weaker, the radius jet's 10% stronger, and an end to the climb

**Owner.** "the rate jet has crazy thrust right now and the radius jet can barely get out of it's own way. [...] The rate jet can also climb to over 90k ft". After a test version with 20% less: "yes cut thrust by 10% for the rate jet", "and the radius jet needs 10% more thrust". The missiles stay at four each.

- **Both changes are to dry thrust and burner:** rate jet 101,700 and 226,350 N, radius jet 67,650 and 150,600 N.
- **The rate jet gets less drag in a turn** (`InducedDrag` 0.17 to 0.135, `SuctionLost` 0.75 to 0.64; owner's pick, to keep the fights even).
- **From 36,000 ft up, thrust fades with the square of the air left** (`FlightBody.Lapse`), not its 0.75 power (agent). Nothing changes below that.

| at 10,000 ft | rate jet before | after | radius jet before | after |
|---|---|---|---|---|
| 200 to 400 kt | 5.1 s | 5.8 s | 7.3 s | 6.6 s |
| 5,000 to 30,000 ft, best climb | 21 s | 24 s | 39 s | 35 s |
| top speed | Mach 2.1 | Mach 2.0 | Mach 1.10 | Mach 1.13 |
| turn it can hold | 19.9°/s | 20.5°/s | 16.1°/s | 16.8°/s |
| highest level flight | 88,600 ft | 56,100 ft | 63,300 ft | 49,500 ft |

A zoom from top speed at 36,000 ft still peaks near 98,000 ft in the rate jet; it can't stay there.

**Balance.** Hard bots, 1v1, 333 fights a kind (±5), the rate jet's share unrestricted / two-circle / one-circle: 56 / 81 / 33% before, 30 / 53 / 28% with the engines alone, 46 / 76 / 28% with the lower turn drag too (goals 50 / 70 / 30).

Protocol 57, replay version 40.

## 2026-12-30: Missiles weigh nothing and have no drag on the jet

**Owner.** "Yes make missiles weightless and add no drag", shown sims where a bot that threw its four missiles away at almost no lock beat the same bot keeping them 78 to 80% of the time, though 1 in 400 hit.

- **On the jet only** (`Aircraft.UpdateStores`). A fired missile weighs its 86 kg and flies as before. Bombs and flares keep their weight, bombs their drag (agent).
- **No jet number moved to make up for it** (agent). A jet with all four aboard is 344 kg lighter and cleaner than it was.
- **What it does to the trick.** The campaign's bot S10, throwing its missiles away against itself, 400 fights each: rate jet 75 ±4% before, 55 ±5% after; radius jet 53 ±5% both.

| at 4,000 m, four missiles aboard | rate jet before | after | radius jet before | after |
|---|---|---|---|---|
| turn it can hold | 19.2°/s | 19.9°/s | 15.7°/s | 16.2°/s |
| best turn | 22.2°/s | 22.5°/s | 23.3°/s | 23.7°/s |
| top speed | 653 m/s | 675 m/s | 377 m/s | 389 m/s |

**Balance.** Hard bots, 1v1, 333 fights a kind (±5), the rate jet's share unrestricted / two-circle / one-circle: 45 / 71 / 28% before, 42 / 69 / 21% after (goals 50 / 70 / 30). Not rebalanced.

Protocol 58, replay version 41.

## 2026-12-30: AGL shows below 5,000 ft MSL

**Owner.** "If you drop below 5,000 MSL, it should start showing AGL. I think right now it's at 1,000."

- The old trigger was 1,000 ft above the ground, not the sea. It stays as a second one (agent): peaks reach 10,000 ft, and over them a jet close to the ground is above 5,000 ft MSL and would have lost its AGL.
- Still red under 300 m (984 ft) AGL. The debrief's follow view is the same HUD, so it follows.

## 2026-12-30: The HUD stays up with the view locked on the target

**Owner.** With the view locked on the designated target, "you look at the target, but you keep your HUD so you can see your pitch lines and speed", to be less disoriented.

- **What went away before.** Speed, g, height and heading always stayed; the pitch lines, nose and flight path are drawn out in the world and left the screen with the nose.
- **Now they stay in the middle, as they look straight ahead** (agent). They tell the jet's own pitch and bank, so they do not line up with the horizon seen behind the target.
- **Near the nose nothing changes** (agent). Within 12° the real marks are the ones to aim with; from there to 25° the two sets fade into each other. The held nose is a winged W, never the aiming mark, and the gun pip stays out in the world.
- **Only with the view lock** (agent), not when looking round by hand. The debrief's follow view shows the same.

## 2026-12-30: Gun damage falls with distance

**Owner.** "Guns should be basically useless beyond 2000'. Maybe we make gun damage a function of distance? I want a 500' kill to be much quicker / easier than a 2000' kill", then: "The same 25 hits should kill at 2000', and no damage beyond that. Maybe 10 hits at 500'."

- **Replaces 25 hits at any range** (2026-12-23). Damage is even between his two points: 10 a round at 500 ft and nearer, 4 at 2,000 ft. Still the same from any side.
- **A round beyond 2,000 ft goes through** (agent) instead of showing a hit that does nothing.
- **Distance is measured when the round is fired** (agent) (`Bullet.Fired`). By where they met, a head-on shot from 2,500 ft would have counted as one from inside 2,000.
- **Bots hold their fire beyond it, and the pip goes green only inside it** (agent). They shot from 3,600 ft before. The attack and defend base takes the same gun damage at any distance.

## 2026-12-30: Every enemy within 2 NM is known, unless the ground is in the way

**Owner.** "Jets should have full SA within 2 NM." Then: "Terrain should be the exception. No auto SA if terrain blocks LOS."

- **What there was.** A jet's eyes knew every enemy within 3 km (1.6 NM), even through a mountain, except in the 45° either side of the tail past 800 m (0.4 NM), where a jet closing from behind was on nobody's display.
- **Now it is 2 NM all round, with no blind spot** (`SimConfig.VisualRange`, F1's General page). The contact is live, its own, and can be designated, for people and bots, on and offline, and shared with the team as before. The two blind spot numbers are gone from the code and from F1.
- **Ground hides a jet at any range now** (`World.InSight`), close in as well: within 1.6 NM a ridge used to hide nobody. One that slips behind a ridge is held 1 s (`RadarHold`), in any direction, as the radar already did (agent), so it doesn't flicker; a designation lasts 6 s as LOST. Bots lose it the same way.
- **Locks and missiles are as they were.** What follows from being seen: the red arc under your tail now shows the lock of a jet behind you out to 2 NM, and wingmen in a tight formation are told apart from 2 NM instead of 1.6.
- **Missiles are not part of it** (agent): one with its motor out is still first seen at 2.5 km (1.35 NM), a burning one at 10 km.

**Balance.** Hard bots, 1v1, 1,000 fights a kind (±3), the rate jet's share unrestricted / two-circle / one-circle: 45 / 73 / 23% before, 47 / 75 / 24% after (goals 50 / 70 / 30). No clear change. Measured before the gun damage change above, on both sides. SAM sites catch as many jets as before (72 and 73 of 384 over 96 Cap v Cap matches); the test's 12 matches went from 11 to 12 with its limit at 12, so the limit is now 16.

## 2026-12-30: A gentle auto aim for the gun

**Owner.** "The longer you're in position, can it do like a little auto aim thing? Can the pip just naturally lock on?" Shown three strengths as GIFs: "I like the gentle auto-aim, so go ahead and include that".

- **Gentle is 2 s to lock and 1.5° of bend**, with brackets closing on the pip. The medium (1 s, 3°) and strong (0.4 s, 5°) ones, and a spread that grows with distance, stay on `experiment/close-guns`.
- **Damage by distance stays the way close shots hurt more** (agent). The growing spread on top would weaken far shots twice.
- **It fades with the square of the distance left to 2,000 ft** (agent), so far shots stay hard. The first version locked as fully from afar, only slower.
- **Bots have it too** (agent): one gun for everyone.

A scripted pilot, 100 chases of 20 s a cell, two ways of correcting its aim; kills by hand and with the auto aim, by the distance it tries to hold:

| | 500 ft | 1,000 ft | 1,500 ft | 1,900 ft | 2,500 ft |
|---|---|---|---|---|---|
| Behind a weaving jet | 54, 63 → 86, 97% | 79, 70 → 99, 100% | 49, 63 → 99, 100% | 33, 31 → 51, 59% | 1, 0 → 2, 0% |
| Behind a Hard bot | 30, 29 → 40, 39% | 50, 36 → 60, 51% | 57, 31 → 78, 47% | 43, 12 → 47, 16% | 22, 3 → 22, 3% |

The kills in the 1,900 ft column behind the weaving jet come at about 1,550 ft on average: it drifts closer.

**Balance.** Benchmark, Hard bots, 200 fights a kind (±7), the rate jet's share unrestricted / two-circle / one-circle: 53 / 85 / 25% before (with full awareness within 2 NM), 53 / 85 / 26% after (goals 50 / 70 / 30). Not rebalanced.

Protocol 61, replay version 44.

## 2026-12-30: Free for all: respawns, first to 5 kills

**Owner.** "In free for all mode getting killed should respawn you and first to 5 kills wins."

**Calls (agent).**
- **Bots come back too,** and everyone comes back from any death. Otherwise the match thins out to the people in it.
- **Only shooting a jet down scores.** A crash or a SAM kill costs the 5 s and the place, no points.
- **5 s,** long enough to see who did it, short enough not to wait.
- **The place is worked out, not drawn:** 72 places round the middle, the one farthest from everyone, with being on a tail counted as 0.4 of the distance. No random draw, so replays and team matches are untouched.
- **SAM sites stay out of the middle until 25:00.** In other modes they fill the whole map by about 15:00, which would kill people as they come back. The outer ones stay: they are what keeps a fight together. With the change at 15:00 only 9 of 24 three-jet bot matches got to 5 kills; at 25:00, 22 of 24 (before the gun damage change above; all of them since).
- **After 25:00 nobody comes back,** so a match always ends, with no draw and no time limit (owner, 2026-12-29). The most kills win then, so hiding does not pay.
- **The numbers are constants, not on F1:** the lobby packet is nearly full of shared F1 values.
- **The replay of the final kill** shows the winner's kill if two jets go down on the last tick.

**Measured.** Hard bots, 40 matches a size, before and after: the median match 244 → 874 s with 3 jets, 445 → 759 s with 5, 571 → 600 s with 8, and all 120 were won with 5 kills. The rate jet's wins (±15 points) fall from 70 / 78 / 80% to 55 / 45 / 35%, from about half the seats: it survives, the radius jet kills. Not rebalanced. Team bot matches (`BalanceHarness -- 20`) are the same as before.

**Not known yet.** How it feels with people: whether 5 s and 5 kills are right, and whether three-jet matches run too long.

Protocol 62, replay version 45.

## 2026-12-30: One gun: a bullet is a bullet, and the auto aim draws the cone in

**Owner.** "I like the idea of the spread. That way a bullet's a bullet, and the physics of a bullet is just a bullet. And it's just, if you're farther away, you're less likely to get hit. That might work out on the auto-aim thing, too." He asked for damage by distance, auto aim and spread "all together in one coherent PR".

- **Every round does 10 damage.** Damage by distance is gone. The rounds leave in a cone, and a cone thins out with distance by itself, so nothing in the gun needs to know how far off the target is. That is instead of the exponential spread he named (agent): one that widened with the target's distance would again be a gun that knows it, and a plain cone already lands a quarter of the rounds at twice the distance.
- **The lock is the one thing that makes the gun better** (agent): as the brackets close, the cone draws in from 1.6° to 0.5° and the rounds bend onto the pip. Out of position the gun sprays.
- **Rounds to kill with the pip held as well as can be:** 10 at 500 ft and 12 at 1,000, where the lock is full; 36 at 1,250, 94 at 1,500, about 250 at 2,000. Out of position 17, 60, 94, 137 and 250. His "25 hits at 2,000" was for damage by distance; a perfectly held pip that far out now needs ten times that, and nobody holds one. What is kept is how often a hand-flown gun kills from there (below).
- **1.6° loose** (agent) keeps far shots hard. One 0.5° cone for everything catches a shaky aim's misses: 85 to 87% kills from 1,900 ft behind the weaving jet below, for 51 to 59% today.
- **The pip is green only where the cone is no wider than a jet** (agent), so green means most rounds land: about 700 ft without the lock, 1,000 to 1,200 with it.
- **Rounds are still spent at 2,000 ft**: his "no damage beyond that" stands.

A scripted pilot, 100 chases of 20 s a cell, two ways of correcting its aim; kills with the gun before → now, by the distance it tries to hold:

| | 500 ft | 1,000 ft | 1,500 ft | 1,900 ft | 2,500 ft |
|---|---|---|---|---|---|
| Behind a weaving jet | 86, 97 → 84, 96% | 99, 100 → 99, 100% | 99, 100 → 93, 99% | 51, 59 → 46, 49% | 2, 0 → 0, 0% |
| Behind a Hard bot | 40, 39 → 37, 38% | 60, 51 → 57, 53% | 78, 47 → 67, 39% | 47, 16 → 52, 23% | 22, 3 → 8, 4% |

**The price.** Guns-only bot fights last longer: with the bots' turning test at eight hits a kill, 23 of 80 pass 400 s, where the test allows 16. It now pins the old cone too, since it checks their turning. Without the lock (head-on, or a snapshot across the nose) the gun is weaker than before, more so the farther off, however well it is aimed. That suits the owner's wish to discourage head-on gun kills. In 400 head-on passes a kind at 400 kt (1.3 s inside 2,000 ft, and the lock never starts), a Hard bot's hits a pass go from 0.8 to 0.9 down to 0.2, and the scripted pilot's kills on a jet flying straight at it from 5% to 1%.

**Attack and defend.** 60 bot matches a size: attackers win 43 / 27 / 33% before, 35 / 25 / 25% after (1v1 / 2v2 / 4v4). Inside the noise of so few, but all three go the defenders' way.

**Balance.** Benchmark, Hard bots, 200 fights a kind (±7), the rate jet's share unrestricted / two-circle / one-circle: 53 / 85 / 26% before, 55 / 85 / 31% after (goals 50 / 70 / 30).

Protocol 63, replay version 46.

## 2026-12-30: Events use the room a snapshot has left

**Problem.** The online flare test broke its time bound with the new Hard bots, and with 14 of 32 seeds on main too. Neither the bots nor the bound were wrong. An envelope carried at most 240 bytes of events, two flare pairs, and repeated those until the client confirmed them, so a third pair waited on the host for a round trip. With several jets dropping bursts, flares came up on a friend's screen as much as 53 ticks (0.9 s) after the drop at 60 ms each way, and every event behind them (kills, launches, hits) waited too.

**Decision.** Events may also take the bytes that the snapshot's missiles and rounds don't need, up to the same 1,200. Those still have everything but 240 bytes when the room is short, so nothing more is left out. Nothing changes on the wire, so the protocol stays.

**Measured.** 3v3, 60 ms each way, 5% loss, 32 seeds each with main's bots and with the coming Hard bots: the last flare drawn 19 to 53 ticks (main) and 19 to 84 ticks (new bots) after the drop before, 11 to 14 now, against a bound of 20. No pair waits on the host any more.

**Instead of** another seed, as each rule change had done, or a higher bound: both would have hidden the wait.

## 2026-12-30: Hard bots that look ahead, Medium the old Hard, a softer Easy

**Owner.** A long campaign of bot fights, each generation measured against the one before; "Hard" is the best generation, Medium a lesser one, Easy easy. On the levels: "I think easy, medium, hard is simple. ... We'll just decide what generation bot should go in each", and "I think we just want easy bots to be the easiest to kill, for kids and stuff, and then hard bots to be the best we have." And, 19:39 UTC: "can you get the latest gen of bots on main please".

**What came in.**
- **Hard is generation 17.** Every fraction of a second it flies a set of moves a few seconds ahead in its head against a guess of the enemy's, and takes the best (`sim/bots/Foresight.cs`, `Eight.cs`, `Maneuvers.cs`). Its numbers were evolved, a set for each pairing of jets and for teams (`HardNumbers.cs`, written by `tools/Arena/port.py` on branch `bot-generations`, not by hand). Same stick, same flight computer, same physics as a player.
- **Medium is generation 1**, the Hard bot up to 0.8.1, without the early missile defense, which stays Hard's alone (owner, 2026-12-28).
- **Easy is softer** for children: 3 g, a looser aim, seldom a missile or flares.
- The sim runs faster with the same fights: matches recorded on main play back on this build with every checkpoint held, so protocol and replay version stay.

**Measured** (one-bullet gun). Generation 17 against generation 1 with its early defense, which is main's Hard bot: 97.9 ±1.4 of 100 in 480 1v1s (campaign). Hard v Medium 98 / 100 / 100% at 1v1 / 2v2 / 4v4 ([sims/bot-levels.md](sims/bot-levels.md)). Eight Hard bots cost about 0.06 to 0.14 ms a tick of the 16.7, 99 of 100 ticks under 0.9 ms.

**Known faults, taken as they are because he asked for the newest now.**
- With the same bot in both seats the rate jet beats the radius jet 86 to 14 (campaign), mostly by gun in the head-on pass. That is Hard bots, not a measure of the jets for people.
- Hard bots don't keep to a circle they are told to fly, so the balance goals for two-circle and one-circle fights (70 and 30) can't be read from them.
- They make their own team plan. The result screen names no plan for them, and the `plans` matrix flies Medium.
- Attack and defend, 60 matches a size, Hard on both sides, main then now: attackers win 35 / 25 / 25% then 37 / 47 / 57% (1v1 / 2v2 / 4v4), but the base goes down in 28 / 25 / 25% then never: the two sides settle it in the air.
- More fights end in a collision in 1v1 (5 of 40, none before in the same 40).

**Also.** The final kill's replay took a round from ahead or the side for network lag and drew the victim up to about 20 m off; it now goes by the way the round flew. The smoke tests fly Hard bots (`--bots=hard`, for one run, never saved).

**Rejected.** Waiting for the campaign's final generation (he asked for the latest now). Putting the campaign's tools and logs on main: 140,000 lines nobody needs to play or build the game.

## 2026-12-30: A mid-air between the last jets is a draw, and flares weigh nothing

**Owner.** Asked whether it is fair that ramming can win a match: "So mid-air collision should result in a draw. ... No, ramming should not win." And on weight: "Just remove flares as weight as well."

- **A draw when both teams' last jets go down in a mid-air.** Since 2026-12-29 the one hurt less won, so a jet that was ahead gained by ramming. This replaces that part of "No draws"; time still never makes one.
- **A mid-air that leaves one team flying is still that team's win** (agent). A draw there would hand a lone jet facing two a way out by ramming.
- **The last jets lost on one tick any other way** (both into the ground) still go to the one hurt less, then the one with more energy (agent).
- **Free-for-all: most kills still win** (agent). Only the last ones flying, level on the most kills, make a draw by flying into each other.
- **Attack and defend keeps its own ending** (agent): with every attacker down, the base has held.
- **Flares weigh nothing on the jet**, 60 kg less with all 120 aboard. Only bombs weigh anything now.

**Measured.** BalanceHarness, 20 matches a size: draws in 1v1 / 2v2 / 4v4 0 / 0 / 0 before, 1 / 0 / 0 after; mean length 162 / 115 / 123 s before, 152 / 106 / 118 s after. In the 80 turning fights of Full v Full, 7 end in a draw. Too few matches to read anything into the wins.

Protocol 65, replay version 48 (64 and 47 are the staggered missiles branch's).

## 2026-12-30: The goals say what the owner wants now, and the required check flies the real jets

**Owner,** answering questions about why the game is as it is:
- On energy: "We should not want to spend it all. ... maybe the radius jet is more prone to cashing it in early and trying to go for a quick kill, whereas the rate jet maybe wants to conserve energy and stretch the game long. Basically, we're trying to tune the jets so they have two distinct personalities and want to fly their own style."
- On the rate jet: "I don't think they want to accept a slow fight. ... they accidentally get slow and then they're in a bad spot."
- On loadouts: "All that loadout code and all that milestones and all that should be removed. We're not doing loadouts right now."
- On squads: "maybe the balance should be more about 2v2 fights and not 1v1 fights. I'm not really sure. We can test that out." He then picked 2v2 as the main balance benchmark, with 1v1 as the check; that change to the goals comes with the benchmark itself.
- "We can update goals and the README with the current what the game does."

**GOALS.md** has the two personalities and no loadouts. Its milestone list lost the loadout item and the three that are done (debrief, front menu, head-on collisions). SAM sites, flares and head-on missiles read as they work today. The loadout code itself went on 2026-12-24.

**`BalanceHarness -- 20`, the run every sim change must show, flies the rate and radius jets** (agent). It flew the base airframe, which nobody can pick, so a change to either jet's own numbers could not show in it. Both sides get as many of each jet over every four seeds. Numbers from before this can't be compared with numbers after it: run both sides of a comparison on this version. `plans`, `duel`, `jets` and `situations` stay on the base jet, since their written results are measured on it.

## 2026-12-30: 25 gun hits to kill again, with a quicker auto aim

**Owner.** "I think the gun balance should probably go back to 25 hits, but it is still 4 missiles." Shown the numbers below, he picked 25 hits with a quicker auto aim over 25 hits alone and over staying at 10.

- **25 hits kill** (`GunDef.Damage` 4), from any distance and side. The loose cone, the 2,000 ft reach and the four missiles stay.
- **The auto aim locks on in 1 s at best, was 2, and draws the cone in to 0.3°, was 0.5°** (agent's proposal). With 25 hits alone, a kill at 1,000 ft takes 2.4 s of firing from no lock, more than the 2 s that overheats the gun; now 1.6 s, near the 1.4 s of 10 hits. Where it locks and how far it bends rounds are unchanged.
- **At 500 ft nearly every round hits already**, so only fewer hits would make that quicker: 1.0 s, was 0.5 s.

| Rounds, seconds from no lock, pip held | 500 ft | 1,000 ft | 1,500 ft |
|---|---|---|---|
| 10 hits | 16, 0.5 | 41, 1.4 | 100, 3.3 |
| 25 hits alone | 36, 1.2 | 72, 2.4 | 237, 7.9 |
| 25 hits, quicker auto aim | 30, 1.0 | 47, 1.6 | 213, 7.1 |

A scripted pilot, 100 chases of 20 s a cell, two ways of correcting its aim, kills before → now: behind a weaving jet 84, 96 → 63, 83% at 500 ft, 99, 100 → 97, 100% at 1,000, 93, 99 → 51, 51% at 1,500; behind a Hard bot 35, 45 → 23, 39%, 49, 40 → 48, 22% and 70, 57 → 19, 18%.

**Head-on.** A Hard bot's kills in one pass at a jet flying straight at it fall from 9% to none in 400. In 150 Hard 1v1 bot matches head-on gun kills fall from 101 to 39. Fights that end by gun: Hard 73 → 54% at 1v1 and 92 → 89% at 2v2, Medium 49 → 21% and 31 → 17%.

**Balance.** Benchmark, Hard bots, 200 fights a kind (±7), main with PRs 314 and 315 before and after, the rate jet's share unrestricted / two-circle / one-circle: 78 / 84 / 44% → 72 / 76 / 54% (goals 50 / 70 / 30). The median fight goes from 81 to 120 s.

**Attack and defend.** 60 bot matches of two rounds a size: attackers win 40 / 45 / 62% before, 13 / 43 / 65% after (1v1 / 2v2 / 4v4, about ±13). At 1v1 a lone attacker now mostly loses. Each side attacks once, so the match stays even.

**Not known yet.** How it feels: he has not flown it. The Hard bots were bred on the 10-hit gun.

Protocol 67, replay version 50.

## 2026-12-30: Each missile takes its own flare burst, under g, and long shots only growl

**Problem (owner).** Four full-lock missiles, 3 to 4 s apart from right behind, were beaten with half the flares. Defending should cost a lot: flares, energy and altitude, pulling as hard as you can. His yardstick: one full-lock missile is almost always beatable at a price, three well spaced kill about 75%, four almost always.

**Cause.** The burst multiplier counted every pair still burning, 3 s of them, so the second missile met a burst already at full growth and each next one was cheaper than the first. Letting flares touch only the nearest missile changed nothing while that carried over.

**Decision.**
- **The burst belongs to the missile and to the hold.** It builds on the closest missile and those within 0.35 NM behind it, and runs down within half a second or so of letting go (20 pairs a second, agent), so a slip of the finger costs little. Missiles fired together can still be beaten together (owner, 2026-12-29).
- **A pair works by how hard the jet pulls:** 0.3 flying straight, 1 in the normal full turn, 2 at the critical angle with the limiter off. By angle of attack or g, whichever says more, so a slow jet pulling all it has gets it all.
- Chunk 2.4 -> 1.2, growth 1.13 -> 1.10.
- **Lock tops out by distance:** 150 inside 3 NM, 30 from 4 NM, under the tone at 35. The tone should mean a good shot; from 4 NM one full-lock missile hit nobody who reacted. You can still fire on the growl, and it can still catch a jet that never sees it.
- **Lock builds faster the closer you are** (owner): 40 a second inside 1 NM down to 16 at 4 NM and beyond, where it was 30 at any distance (agent). Keeping 30 as the most and only slowing the long shots cut Hard bots' missiles from 150 to 28 in 100 1v1s, since a head-on lock is built on the way in; with 40 they fire 146, and 44% of losses are by missile (42% before).
- Hard bots keep turning while they flare and take the limiter off in the last 2 s. Without that they rolled out on the beam at 1 g, where flares now do little. They fly on past a weak missile only if their flares would beat it at the pull they are in: counted as in a full turn, they flew straight at weak head-on missiles and died (200 Hard 1v1s, losses by missile 40 -> 33%, a missile's kills 30 -> 19%). Medium and Easy flare as before, late and whatever the lock (owner, 2026-12-28: the early defense is Hard's alone), so missiles beat them more.

**Measured.** Full lock from dead astern, 390 kt at 11,500 ft, 12 runs a range and spacing. Kills, before (1 to 3 NM) -> after (0.8 to 3 NM):

| | 1 missile | 2, spaced 3 to 4 s | 3 spaced | 4 spaced |
|---|---|---|---|---|
| Hard turn and flares | 0 -> 13% | 0 -> 31% | 0 -> 76% | 10 -> 92% |
| The same, limiter off at the end | 0 -> 4% | 0 -> 22% | 0 -> 70% | 5 -> 95% |
| Hard bot | 0 -> 19% | 0 -> 47% | 3 -> 91% | 21 -> 100% |

One costs about 45 flares, where it was 34. A break about 2 s before impact beats one from 2 NM or more every time; turning from the launch arrives slow. A slow jet, hot from its burner, dies to one from 1 to 2 NM about half the time or more: that is the price of being caught there, and the owner's fight of 2026-12-28 (146 m/s, hot, two missiles from 1 NM) now kills every bot, so its test is replaced by the yardstick above.

Bot matches, losses by missile: Hard 1v1 26 -> 42% (150 each), Medium 1v1 44 -> 53% (80 each; a shot on a Medium bot now kills 58% of the time, 36% before), Hard 2v2 10 -> 14% (50 each). The rate jet's share of Hard 1v1s against the radius jet hardly moves: 73 -> 70 of 80.

**Head-on it is deadlier than before.** From 800 m ahead there is a second or so, too little for a burst to grow. One missile, a scripted pilot who turns hard and flares, 60 runs, before -> after: at 20 lock 0 -> 26%, at 35 18 -> 60%, at 75 68 -> 100%. From 400 m it always killed, from 1,500 m a lock of 35 never does.

**Instead of** a turn that drains more lock (`PullDrain`, `PullG`): it made the easy escapes come back, since a turn works on every missile at once. **Not solved:** flying alone, with no flares, a perfect break costs a rate jet only about 25 kt, so there the second missile is no harder than the first.

Protocol 68, replay version 51.

## 2026-12-30: The balance benchmark is 2v2, and scores position and energy, not only wins

**Owner.** 2v2 is the main balance benchmark, 1v1 the check: the game is about a squad, not an ace. All fights unrestricted, then score "where they were able to gain advantage by flying their circle". And energy: "the radius jet is more prone to cashing it in early and trying to go for a quick kill, whereas the rate jet maybe wants to conserve energy and stretch the game long. Basically, we're trying to tune the jets so they have two distinct personalities".

**Decision.** `BalanceHarness -- balance` ([sim-report.md](sim-report.md#the-balance-benchmark)): two rate jets against two radius jets first, 1v1 and mixed pairs beside it, nothing set. It gives wins, position gained in each kind of turning, energy spent, and who wins early and late. The agent's calls: the cutoffs for a position gain (nose 60° nearer than the enemy's, 3 km, 0.75 s), and holding gains, not wins, against the 70% goals. The restricted 1v1 benchmark stays as a side check.

**Why not restricted circles.** Setting the circle changed the result it was meant to measure. With generation 15 of the bot campaign (measured on branch `bots-balance`, `docs/sims/balance-new-bots/README.md`) the rate jet won 63 ±3% of the one-circle fights it was held to, and 35 ±3% of those the bots chose themselves.

**Measured** ([Hard](sims/balance-hard.md), 1,000 fights a row; [Medium](sims/balance-medium.md), 300), with the 25-hit gun and the new missile rules (before the rate jet's weaker engine; the reports linked are from after it, see the next entry). Hard in 2v2: the rate jets win 67%, and make 62% of the gains in two-circle turning and 38% in one-circle turning (goals 50 / 70 / 30). In 1v1 they win 89%, and 74% of the gun kills there are head-on. The same run on earlier versions of main that day: 70 / 60 / 41 and 76% before those missile rules, 47 / 63 / 34 and 82% before the 25-hit gun too. The styles are not there yet: the rate jet spends 39% of its energy in the first 10 s of a 1v1 and does worse in long fights than in short ones. Medium in 2v2: 52 / 37 / 30.

**Not known yet.** The 2v2 share still moves with each new set of bots: 66 ±4% with generation 15 (same branch), and 34 ±4% with generation 18, both flown with the 10-hit gun; generation 18 is not on main. No jet was changed.

## 2026-12-30: The rate jet's engine is 20% weaker, so a hard turn costs it

**Owner.** "I think the rate jet has just insane thrust to weight, so bleeding its energy is not really a cost. It can just punch it and get out of there. You probably need to kill some of the rate jet's thrust."

**What it is.** Rate jet 81,400 N dry and 181,000 N on the burner (was 101,700 and 226,350): 1.62 times its weight at sea level, was 2.03. Nothing else changes.

**Measured** at 13,000 ft on full burner, a normal-pull 180 from 400 kt, holding the height:

| | Today | -10% | **-20%** | -30% | Radius jet |
|---|---|---|---|---|---|
| Ends at, kt | 373 | 357 | **341** | 324 | 312 |
| Seconds to win the speed back | 0.8 | 1.4 | **2.2** | 3.3 | 3.2 |
| Best held turn, deg/s | 19.6 | 18.8 | **17.8** | 16.7 | 15.9 |
| 200 to 400 kt, s | 6.2 | 7.0 | **7.9** | 9.1 | 6.9 |

**Balance**, the rate jet's share before → after, the 2v2 benchmark with the 25-hit gun and the new missile rules, Hard 1,000 fights a row (±3) and Medium 300 (±6):

| | Goal | Hard | Medium |
|---|---|---|---|
| 2v2 won | 50% | 67 → 44% | 52 → 36% |
| 2v2 position gained, two-circle | 70% | 62 → 54% | 37 → 38% |
| 2v2 position gained, one-circle | 30% | 38 → 36% | 30 → 28% |
| 1v1 won | 50% | 89 → 76% | 45 → 33% |

In Hard 1v1s the rate jet spends 34% of its energy in the 10 s after the pass, was 39%, and its wins come later (59 s after the pass, was 47). It still wins more when it spends most: no bot has trained on the weaker engine yet. On the 10-hit gun, 300 fights a row, 10 / 20 / 30% less thrust took generation 17's 48% in 2v2 to 50 / 47 / 36%.

**Rejected.** Only undoing the lower turn drag of earlier today (1.4 s to win the speed back). Taking away the rate jet's burner boost in clean flight (1.1 s). A weaker boost for the radius jet to win back the balance: no clear gain, and it would undo what the owner asked for on 2026-12-23.

Protocol 69, replay version 52.

## 2026-12-30: Missiles on the wings, and a launch worth watching

**Owner's ask.** "You could see missiles on the wings, maybe, and then visually they should kind of be a pretty impressive. Separation and ignition."

**Calls (agent).**
- **The jet shows what it has left:** one missile on each wingtip, one on a pylon under each wing, the under-wing ones fired first because their drop shows best. The same model on the jet and in the air (a touch thicker than life), so nothing changes size as it leaves. The bombs of attack and defend are still not drawn on the jet.
- **Every missile drops, then lights, 0.3 s later.** Michael's pick (2026-12-31), after seeing 0.25 and 0.45 s. Real wingtip missiles slide off a rail with the motor already burning; a drop and a flash reads better and is what he asked for.
- **Only the picture changes.** Moving the sim's missile to the wing and holding its motor back would change its range and every kill number in this file. So the drawn one starts at the wing and is eased onto the sim's by 0.75 s. The fuse arms at 0.6 s, so a hit from point-blank range in between bursts ahead of the drawn missile, by up to about 8 m.
- **It is worked out from the missile's age and its shooter alone,** nothing kept between frames, so replays, seeking in the debrief and online play need no extra messages.
- **The launch sound's ignition** moved from 0.09 s to 0.3 s after the release, to match.

**Not known yet.** How it feels at the stick, and the frame rate with several launches at once on a real graphics card: a launch adds about 300 more smoke puffs in its first second.

## 2026-12-31: Hard is generation 19

**Owner.** "Hard bots should be the best top generation bots" (2026-12-30); bots "are trained against a mix of all previous generations"; every win counts, a head-on gun kill too: "they should count as a win no matter what". A Fable agent reviews each piece and decides the merge.

**What came in.** Generation 17 was trained on the one-bullet gun, the old missiles and the stronger rate jet. Generation 19 is trained on main as it stands (25 hits, collision draws, staggered missiles, 20% less rate jet thrust), against a pool of every earlier generation. New in its code:
- **The pass:** it can come in wide of the nose-to-nose line, or only when the other jet does (`PassAngle`, `PassMin`).
- **Missiles:** flares are counted for what they do at the pull it can hold now, and the limiter comes off late in the turn against one (`FlareOver`).
- **Attacking the base:** attackers fly to the base in every size of match and bomb it.
- **Not hitting things:** it keeps room at the last moment a dodge still works (`DodgeMiss`), and room over the ground with the limiter off (`GroundSpare`).
- **What a player gets, no more:** always on, see "Difficulty" in [design.md](design.md). Generation 17 knew who had missiles left and whether a shot would reach.

**Measured** (fresh seeds, campaign; ± is the 95% margin):

| Generation 19 against | 1v1 | 2v2 | 4v4 |
|---|---|---|---|
| Generation 18 | 75.8 ±1.5 of 3,000 | 64.4 ±2.9 of 1,000 | 67.7 ±2.8 of 1,000 |
| Generation 1 | 98.9 ±0.6 of 1,020 | | |

Against each of the 18 earlier generations, 180 1v1s each on the same seeds, it wins 92% on average (generation 18: 84%), and nowhere more than 3 points less than generation 18. Against itself in 300 fights a pairing: at most 2 collisions in 100 fights, one jet into the ground in all.

In the game's code it flies the same fights as in the campaign: 400 of 400 (360 1v1, 30 2v2, 10 4v4). Medium's balance report comes out number for number as before; Easy and Medium don't change.

| `BalanceHarness`, Hard in every seat | Before | Now |
|---|---|---|
| `balance 1000`: rate pair v radius pair (goal 50%) | 44% ±3 | 46% ±3 |
| `balance 1000`: 1v1 | 76% ±3 | 56% ±3 |
| `balance 1000`: gun kills head-on, 2v2 / 1v1 | 52% / 67% | 17% / 60% |
| `airfield 60`: attackers win, 1v1 / 2v2 / 4v4 | 5 / 53 / 65% | 27 / 40 / 55% |
| `airfield 60`: base destroyed | 2 / 7 / 8% | 2 / 28 / 52% |
| `ffa 40`: median length, 3 / 5 / 8 jets | 874 / 759 / 600 s | 491 / 384 / 298 s |

Eight Hard bots cost about 0.11 ms a tick of the 16.7 on one core, everything else in the sim included. `tools/smoke-online.sh` passes all six runs with Hard bots.

**Known faults.**
- 1v1s were short missile duels; the lock tone rule below ended that.
- A lone attacker hardly ever destroys the base.
- Sliders on F1 that nothing reads: "Hard bots: turn across a missile" (both), "Hard bots: start early by", "never early from beyond", and "No burner with an armed nose behind". Taking them out changes what the lobby and replays carry, so it waits for a protocol change that is needed anyway.
- Two radius jets chasing a pair that runs can hit each other; a fix is in the next generation.

**Rejected.** Counting a win for less when it came head-on (tried in training for a few hours; the owner's word above). A rate pair that wins 86% by running from radius pairs until the SAM sites take them: no gain over all line-ups, and no fun to fight.

## 2026-12-31: Bots fly a controller, and react as late as a person

**Owner.** "Update the bots so they are limited to inputs the controller or keyboard can make, and give them some reaction speed delay."

**Before.** Bots moved the stick from stop to stop in one tick, pulled and rolled fully at once, idled the engine without the speed brake (no player can) and knew an enemy's motion the moment it happened.

**Calls.**
- **A controller, not a keyboard.** Bots aim with part pulls and part rolls, which a stick has and a key does not.
- **One filter for every bot** (`sim/BotHands.cs`, called by `World.Tick`), outside the brain, so every generation and level gets it: a round stick, 0.1 s from the centre to the stop, buttons held at least 0.1 s, and cruise power or the speed brake but no idle. Agent's estimates of a good player.
- **The delay is the level's:** 0.25 s Hard, 0.35 s Medium, 0.5 s Easy, each with an F1 slider. The bot carries the turn it saw on to now, as anybody tracking a jet does.
- **Room for what it can't know yet.** With the delay and the old dodge, two Hard bots collided in 15 of 100 1v1s. A dodge now makes 60 m more room for each second of delay (`BotDodgeLate`) and starts 0.1 s sooner (`BotDodgeHand`).
- **Off the fight, bots tap the speed brake** when over 3 m/s too fast: without the idle, wingmen slid out of formation.
- **Five dead F1 sliders are out** ("turn across a missile" twice, "start early by", "never early from beyond", "No burner with an armed nose behind"), since the new ones change the protocol anyway (70).

**Measured.** Wins against the same bot without the limits (`BotBrain.Superhuman`) and without the wider dodge, `levels 300`, and `levels 200` for 2v2:

| | Wins | Mid-airs against itself |
|---|---|---|
| Hard, 1v1 | 53% ±6 (37% before the dodge was fixed) | 0 in 300 |
| Medium, 1v1 | 48% ±6 | 8 in 300 |
| Easy, 1v1 | 46% ±6 | 0 in 300 |
| Hard, 2v2 | 59% ±7 | 10 in 200 |

Hard still beats Medium in 98% of 1v1s, and Medium beats Easy in 91%.

| Hard in every seat | Before | Now |
|---|---|---|
| `balance 300`: rate pair v radius pair (goal 50%) | 44% ±6 | 50% ±6 |
| `balance 300`: rate jet in 1v1 | 53% ±6 | 33% ±5 |
| `airfield 20`: attackers win, 1v1 / 2v2 / 4v4 | 25 / 30 / 55% | 40 / 45 / 75% |
| `ffa 20`: median length, 3 / 5 / 8 jets | 467 / 370 / 286 s | 552 / 395 / 307 s |

`airfield` and `ffa` are 20 matches a size: a rough look only.

**Known.** Hard's numbers were trained without the limits. Generation 20 is being trained with them, and jet balance has to be measured again on it: in 1v1 the limits cost the rate jet much more than the radius jet. Bots still judge range and angles exactly, know the ground behind a ridge, and see a missile's lock and time to impact as they are. `docs/sims/` still shows generation 19 without the limits.

**Found on the way.** The online smoke test caught the missile launch smoke (PR 319) throwing in the debrief when the missile's direction was a rounding error off length 1 (`SmokeFx.Ignition`). Fixed here.

**After the review.** The speed brake and the flares are held at least 0.1 s too: bots tapped the brake for one tick at a time, a finer brake than any player has. A bot new to a seat starts with the stick centred, and a bot flying a client's own seat goes through the limits as well.

**Rejected.** Mapping a wish for idle to the speed brake in a fight: a trial bot that did so won 35% instead of 51%.

## 2026-12-31: Missiles need the lock tone to fire

**Owner.** "I want to keep developing BFM tactics and somehow disincentives for 'cheap tricks'. The head on 0.5 nm missile trick and things like that should be used to identify potential game engine improvements, not reward bots." Then his pick of four: "Fire only with lock tone".

**The trick.** Generation 19 fires nose to nose inside 0.5 NM at a lock of 8 to 26, with the tone at 35. The missile arrives in about 1.1 s, too soon to turn or flare. It caused 97% of the losses in rate v radius 1v1s, 76% in rate v rate, 55% in radius v radius and 40% in 2v2.

**Decision.** No missile leaves below the tone (`World.ShotBlocker`); on the growl the button does nothing. This ends "you can still fire on the growl" of 2026-12-30, and with it shots past about 3.9 NM, where the lock tops out under the tone. Locks still build from any side. A jet on its burner can still be locked to the tone from ahead.

**Tried** (side branch `bots-tricks`, `tools/Arena/results/tricks`), each against a bot that fires from other distances too:
- **No lock from dead ahead:** works as well, but takes back part of the any-aspect lock.
- **A minimum range:** works only at about 3 s of flight, some 1 NM head-on; at 2 s the bot fires from farther out.
- **A floor of 20 lock:** too low.

**Measured.** `balance 1000` with Hard bots under the controller limits above, the rate jet's share: rate pair v radius pair 48 → 49% (±3, goal 50%), 1v1 36 → 56%. No 1v1 ends before the first pass now (39% before). In the campaign's 2v2s, kills from behind go from 31 to 47% of losses. Easy and Medium already waited for the tone: `plans 4` is the same number for number.

**Not solved.** Hard 1v1s between the two jets are now decided by head-on gun passes: 90% of their gun kills. Generation 19 was bred with the missile trick. A radius jet that comes in 45 to 60 degrees wide and never shoots head-on beat its rate jet about 85 to 15 in trials, so this is for the next generation to learn. A wider gun spread or a shorter reach did little.

## 2026-12-31: Hard is generation 20

**Owner.** "I want to keep developing BFM tactics and somehow disincentives for 'cheap tricks'", and "Update the bots so they are limited to inputs the controller or keyboard can make, and give them some reaction speed delay". Generation 19 won with a close head-on missile that no longer exists, and never trained under the limits.

**What came in.** Trained on main as it stands (lock tone to fire, controller limits, 0.25 s reaction) against all 19 earlier generations. New in its code:
- **Attack:** behind an enemy it slows down in time not to fly past (`CloseTime`), and in radius v radius weighs flying to the spot behind the turning jet, with a high and a low yo-yo (`PlanTrail`).
- **Defense:** a second set of numbers with an enemy on the tail (`Tail.`), in rate v rate. Before, it switched its look ahead off just then.
- **Merge:** each jet plans its passes after the first, the radius jet from 30 s and the rate jet from 14 s after it (`MergePlan.cs`, `MergeAfter`).
- **Cutting across:** a slower jet turning at the same rate settles about 950 m behind a faster one and never gets into gun range, however long both hold it. Stuck there, the radius jet now flies straight across the circle (`CutAcross.cs`).
- **Teams:** against rate jets only, radius jets come in 3 km high and 3 km to one side. They know the enemy's jet types from the start.

**A trick trained out.** The first version of generation 20 won more too, but in 1v1 its rate jet kept away from the radius jet until the SAM sites took it: of 120 fights with the same bot in both, 56 ended that way, after a median of 569 s. In training, a 1v1 the SAM sites end is now worth 0.15 to both instead of a win and a loss. Reports still count every win in full, head-on gun kills too.

**Measured** (fresh seeds, campaign; ± is the 95% margin):

| Generation 20 against | 1v1 | 2v2 | 4v4 |
|---|---|---|---|
| Generation 19 | 73.0 ±1.6 of 3,000 | 56.8 ±2.9 of 1,000 | 53.5 ±3.8 of 600 |
| Generation 1 | 97.5 ±1.1 of 600 | | |

In those 3,000 1v1s its kills come from behind, the side and nose to nose 882 : 467 : 717, generation 19's 280 : 174 : 249. Against each of the 19 generations, 84 1v1s each on the same seeds, it wins 85% on average (generation 19: 78%); 60 2v2s each: 70% (generation 19: 70%). In the game's code it flies the same fights as in the campaign: 202 of 202.

| `BalanceHarness`, Hard in every seat | Main | Now |
|---|---|---|
| `balance 1000`: rate pair v radius pair (goal 50%) | 49% ±3 | 47% ±3 |
| `balance 1000`: 1v1 | 56% ±3 | 72% ±3 |
| `balance 1000`: gun kills head-on, 2v2 / 1v1 | 17% / 90% | 17% / 20% |
| `airfield 60`: attackers win, 1v1 / 2v2 / 4v4 | 10 / 27 / 48% | 3 / 25 / 55% |
| `airfield 60`: base destroyed | 0 / 20 / 45% | 0 / 20 / 50% |
| `ffa 40`: median length, 3 / 5 / 8 jets | 754 / 498 / 379 s | 640 / 493 / 399 s |

**Known faults.**
- In 1v1 the rate jet wins 72%. The two now fight as the jets are meant to: every one of the 157 fights that ended within 30 s of the first pass went to the radius jet, and 86% of the 822 that lasted over a minute to the rate jet. But the radius jet can hardly win a long one.
- About 3 in 100 1v1s against generation 19 end in a collision, and 1 in 100 with it in the ground.
- A lone attacker hardly ever wins the attack.
- One free for all of three in 40 ran past 25:00.

## 2026-12-31: A new map, shaped by water, with one gorge

**Owner's ask.** First more drastic terrain: cliffs, "something that you'd have to be real bold to try to fly through". Then, over six layout pictures: landmarks that are recognizable and not repeated, no caves, a large lake, one or two big peaks that ease down through smaller mountains to rolling hills, most of the map close to the old terrain with fewer lakes, and a single river that "cuts through the mountains and causes the river gorge" and empties into the lake. The river is as wide as the gorge, the walls close to vertical, and it runs downhill from high ground. He approved the layout with those last changes.

**Calls (agent).**
- **The map is a file, not noise from a seed.** Ridges and valleys that belong together come from an erosion model (rain, rivers and creep on a repeating grid), which takes minutes and leans on libraries the sim can't use. Its result ships instead: 4.7 MB, the same for everyone, read in well under a second. The old generator is gone; the island map of attack and defend still makes its own.
- **Seven new start spots, either end,** so the rule of 2026-12-22 stands: one map, a random start. Each meets over a different landmark. Two of them start over higher ground than before (up to 1,100 m); starts still have 900 m under them.
- **The river's water is only drawn.** A jet that dips under it hits the bed 3 m further down, and the kill reads "went into the water". That keeps the ground check as cheap as it was.
- **A look across the map skips open air a block at a time** (`Terrain.Clear`). The gorge's walls are more than three times as steep as anything before, and stepping for them everywhere would have made every line-of-sight check slower.

**Measured** (`balance 1000`, Hard bots of generation 20, same seeds, main's map then this one). The rate pair's share of 2v2s goes from 47 to 55% (±3, goal 50%) and the rate jet's of 1v1s from 72 to 63% (±3). Position gained in two-circle turning 42 then 43%, in one-circle 41 then 46%. With the bots before them (generation 19 without the lock tone rule, 400 fights) the two maps were even: 49 then 45% (±5) and 35 then 35%. So the lean depends on the bots, and they were bred on the old map. Nothing on the jets was changed for it.

**Rejected.** Seven gorges with caverns, one by each start spot (built on a branch: he wanted one, and no caves); a map that is an island; a waterfall from the gorge into the lake ("seems forced"); a wide river round the north and west.

Protocol 72, replay 54: both ends need the same ground, so old replays don't open.

## The look of the land (2026-12-31)

**Owner's ask.** "Today's terrain looks decent, but the new terrain needs to look great!"

**Calls (agent).**
- **Our own textures, made by a script.** `tools/GroundTextures/make.py` draws rock, tree tops, open ground, scree and foam from noise, so there is no outside source or license. They are stored lossless: compressed ones took minutes to load on a machine without a graphics card.
- **A lower sun** (about 31° up), so ridges and the gorge's walls throw shadows that show their shape.
- **Clouds a bit darker than the first try,** because the HUD's pale numbers wash out over bright white.
- **A simpler scenery setting,** because the cost on a real graphics card is not measured yet.

## 2026-12-31: A generation for each jet, Rate 21 and Radius 21

**Owner.** "Each bot, each generation should be specific to its jet. It should be training for its specific jet. So there shouldn't necessarily just be like one generation. There should be a rate generation and a radius generation." And the balance benchmark at all its goals: rate pairs win 50% of 2v2s, rate jets make 70% of the position gains in two-circle turns and 30% in one-circle.

**What came in.** Hard flies Rate 21 in a rate jet and Radius 21 in a radius jet. Generations 1 to 20 stay common to both. The bots were trained on the map before this and finished on the new one.
- **Radius 21 closes in.** Its look ahead counted a gun shot from 768 m, but bullets end at 610 m, so it sat behind a rate jet just out of reach. Now it values a spot about 340 m behind.
- **Radius 21 reads the enemy** (`ReadFoe.cs`). From 3 s after the first pass it watches the enemy's speed. One still above its best turn speed kept its energy: the radius jet changes to a second set of numbers (`Fast.`), and when slow without a shot it flies out straight, gets its speed back and comes in again (`Reattack.cs`). One that slowed is pressed as before.
- **Rate 21 keeps its speed:** energy and staying out of the enemy's gun weigh more than twice as much as before.
- **Teams:** a jet goes for the enemy that looks easiest a few seconds ahead, but only if its nose points away; radius jets in full, rate jets about half as much. At most one missile a team is in the air at one enemy.
- A bot that respawns forgets the pass and the cut it was planning.

**Calls (agent).**
- **2v2 flies for the goals, not for the most wins.** A rate pair that flies Rate 21's 1v1 way in teams wins about 70% against every radius pair the campaign could train (four trainings, about 45 changes by hand). That breaks the 50% goal, so it stays out until the jets are rebalanced.
- **The radius jet's team flying is generation 17's.** Newer numbers had both jets fly the two circles alike. Against generations 15 to 20 the old ones cost about 2 wins in 100, and the split comes back.
- Rate v rate and radius v radius stay generation 20's: seven trainings found nothing better against all generations.

**Measured** (fresh seeds, campaign; ± is the 95% margin):

| Against generation 20 | Wins |
|---|---|
| Rate 21 v its radius jet, 1v1 | 92% of 756 |
| Radius 21 v its rate jet, 1v1 | 90% of 756 |
| All four 1v1 pairings (two are unchanged) | 63.6 ±1.8 of 3,024 |
| 2v2 | 56.4 ±3.1 of 1,008 |
| 4v4 | 53.2 ±4.0 of 600 |
| Generation 1, 1v1 | 98.7 of 600 |

In those 1v1s its kills come from behind, the side and nose to nose 858 : 529 : 305, generation 20's 334 : 253 : 293. Against all 20 earlier generations (56 fights a foe in 1v1, 40 in 2v2) it wins 86% of 1v1s, generation 20 85%, and 71% of 2v2s, generation 20 72%: the step is against the newest bots, not the old ones. In the game's code it flies the same fights as in the campaign: 72 of 72.

| In the game, Hard in every seat (goal) | Generation 20 | Rate 21, Radius 21 |
|---|---|---|
| `balance 1000`, rate pair v radius pair: won by the rate pair (50) | 55% | 56% |
| the same: position gained in two-circle turns, rate jets' share (70) | 43% | 58% |
| the same: position gained in one-circle turns, rate jets' share (30) | 46% | 41% |
| `balance 1000`, 1v1: won by the rate jet | 63% | 49% |
| `airfield 60`: attackers win, 1v1 / 2v2 / 4v4 (generation 20 on the old map) | 3 / 25 / 55% | 7 / 25 / 53% |
| `airfield 60`: base destroyed (the same) | 0 / 20 / 50% | 0 / 17 / 50% |
| `levels 60`: Hard beats Medium, 1v1 / 2v2 / 4v4 (the same) | 100 / 98 / 92% | 100 / 88 / 98% |

**Known faults.**
- SAM sites end about 1 in 6 1v1s with the same bots in both (generation 20: 1 in 5), and 1v1s are long: the rate jet's wins come a median of 316 s after the first pass, the radius jet's 344 s. The radius jet's quick kill is gone (5 of 1,000 1v1s end within 30 s of the pass, with generation 20 it was 246).
- 3.5 in 100 1v1s against generation 20 end in a collision.
- The two-circle goal is not met. Bots alone don't get there on these jets.

## The EM diagram: g lines in, limiter off out (2026-12-31)

**Decision (owner).** The yellow limiter-off line is gone from the EM diagram, and faint lines of constant g are in its background. Limiter off itself flies as before.

**Calls (agent).** 2, 4, 6 and 8 g, solid where the radius lines are dashed, labelled along the top. The same for both jets, on the menu and in the debrief. The limiter-off numbers went from `EmDiagram` too, since nothing else read them.

## 2026-12-31: One main menu for local and online play

**Decision (owner), from drawn layouts.** Settings, Quit and Debrief last match leave the main screen for the Esc menu, beside Keybinds and Send feedback. The left side is one box with **Local | Host | Join** over **Dogfight | Attack and Defend | Free for All**, a row that follows the mode (teams, or 3 to 8 jets) and the bots, then the jets, the EM diagram and the button. It stays the same on all three; only the right side changes, from the how-to-play pictures to the online parts. The button says FLY everywhere and sits under the EM diagram. No tile for friends on the network on the Host page: they appear under the teams.

**Agent's calls.**

- **Picking Host opens the game at once,** so friends can come in while the host still picks. Leaving it with friends in asks once more ("Stop hosting?").
- **After joining, mode, teams and bots show the host's picks, greyed out.** FLY says what it waits for.
- **On Join, clicking a game goes in,** and FLY takes the typed address, or else the game lit green.
- **The PC's own network address is no longer shown:** games on the same network list themselves.
- **A Menu (Esc) button** top right, or nobody would find Settings and Quit with the mouse.

`game/HudMenu.cs` draws all of it.

## 2026-12-31: Rate 22, the stronger rate pair is let in

**Owner.** On the rate pair that was left out above: "I don't want it to be held back. If it wins 70% of the time, that's fine. [...] if the bots are smarter and flying better, then that's good." The jets, not the bots, are to bring 2v2 back to 50%. No more bot training until the jets are changed (his call the same day).

**What came in.** Only how rate jets fly in teams against radius jets (`TRX.` in `HardNumbers.cs`): they now fly by the numbers the rate jet learned in 1v1, so they keep their speed there too. 1v1, the radius jet, and rate jets against rate jets are as before. Hard is now Rate 22 and Radius 21.

**Measured.** Fresh seeds: 2v2 57.6 ±3.1 of 1,008 against Rate 21 and Radius 21 (kills from behind 584 : 510), 61.3 ±4.3 of 504 against generation 20; 4v4 51.8 ±4.0 of 600 against Rate 21 and Radius 21.

| In the game, Hard in every seat (goal) | Rate 21, Radius 21 | Rate 22, Radius 21 |
|---|---|---|
| `balance 1000`, rate pair v radius pair: won by the rate pair (50) | 56% | 73% |
| the same: position gained in two-circle turns, rate jets' share (70) | 58% | 58% |
| the same: position gained in one-circle turns, rate jets' share (30) | 41% | 36% |
| the same: gun kills head-on | 28% | 9% |
| `balance 1000`, 1v1: won by the rate jet | 49% | 49% |
| `airfield 60`: attackers win, 1v1 / 2v2 / 4v4 | 7 / 25 / 53% | 7 / 18 / 40% |
| `airfield 60`: base destroyed | 0 / 17 / 50% | 0 / 12 / 35% |
| `levels 60`: Hard beats Medium, 1v1 / 2v2 / 4v4 | 100 / 88 / 98% | 100 / 90 / 100% |

**Known.** 2v2 now favours the rate jet clearly, and no radius pair the campaign could train closes that on these jets.

## 2026-12-31: A normal pull finds the best held turn

**Decision (owner: "a max sustained performance turn at all flight conditions", limiter off is the "cash in" mode; flown and approved as a trial the same day. Numbers by the agent).** Instead of stopping at a fixed share of the critical angle, a player's full normal pull is worked out live so the jet settles into the best turn it can hold at its height and power (`sim/flight/HeldTurn.cs`). Replaces the fixed limit of 2026-12-30 for players.

- **Not drag = thrust at the present speed**, which would hold any speed, a poor one too. Too fast it pulls deeper and bleeds; too slow it eases off. It aims to be at the best speed in about 5 s (`Settle`, F1 General); slow, it puts at most half of the thrust to spare into speed.
- **Off the burner** it holds the best turn full dry thrust can. Below full dry it still plans on full dry, since cruise and idle can hold next to no turn: the speed falls.
- **Only a player's stick asks for it** (`PilotInput.HoldTurn`). Bots keep the fixed limit their numbers were evolved with. The setting travels with each input, so host and client work out the same pull.
- **It never pulls past the fixed limit**, and the limiter off is untouched.
- **Flares count it as the normal full turn it is** (`World.FlarePull` goes by `PullNow`), so a full pull gives them what it did. Measured against the fixed limit, the gentler pull would have weakened them.
- **The way back** is F1, "Flight feel": 0 is the fixed limit. The trial's F2 key is gone: a stray press would change how the jet flies.
- **Known cost, accepted:** the radius jet's best held turn rate is at about 395 kt on a radius of about 2,300 ft (4,000 m, burner), where the fixed pull ends at 151 kt on about 1,200 ft. Its tight circle then comes from the limiter off.

## 2026-12-31: Half the flares beat a missile, about 24 in a hard, well timed pull

**Owner**, after a match in which flares seemed to do nothing: "dumping half your flares should defeat almost any missile. If you have to use 50% of your flares to defeat 25% of your opponents missiles that's still bad for you", and "Pulling hard G will make it so you only have to use about 20% of your flares well timed to defeat a missile".

**Decision (numbers by the agent).** Chunk 1.2 -> 5, growth 1.10 -> 1.08 a pair, flying straight 0.3 -> 0.4. More from the first pairs, less from the growth, so a short burst counts, a late start still works and a slip off the button costs less. Distances (full 0.5 NM, nothing from 1.5), limiter off (2), the counts (4 missiles, 120 flares) and the build-up ending when you let go are as they were.

**Measured.** One missile, both jets at 253, 389 and 505 kt, cold to full heat (18 set-ups a row), the button first pressed at every quarter of a second. "Beaten" is the share of set-ups some press time beats; the window is how many seconds of press times do.

| Shot (lock) | 60 flares, flying straight | 24, limiter off | 24, full normal pull | Fewest in a full normal pull, median |
|---|---|---|---|---|
| Behind, 0.5 NM (150) | 0 -> 100%, 1.3 s | 11 -> 94%, 1.3 s | 0 -> 16% | 58 -> 32 |
| Behind, 1 NM (150) | 0 -> 100%, 2.5 s | 22 -> 100%, 2.1 s | 11 -> 38% | 52 -> 26 |
| Behind, 2.5 NM (150) | 0 -> 100%, 2.9 s | 33 -> 100%, 4.7 s | 27 -> 66% | 40 -> 22 |
| Side, 0.8 NM (100) | 0 -> 100%, 1.6 s | 55 -> 100%, 5.7 s | 16 -> 33% | 52 -> 28 |
| Head-on, 1.5 NM (75) | 0 -> 100%, 1.9 s | 38 -> 100%, 3.3 s | 11 -> 61% | 44 -> 22 |
| Head-on, 0.8 NM (45) | 5 -> 100%, 0.9 s | 66 -> 100%, 6.1 s | 33 -> 94% | 34 -> 14 |
| Head-on, 0.43 NM (45) | 0 -> 27% | 77 -> 100%, 7.4 s | 66 -> 100% | 22 -> 8 |

Before is 0.9.1 (fixed pull), after has the pull that finds the best held turn. A missile from 0.43 NM head-on arrives in 1.6 s, time for 27 flares at most: that is the shot half the flares can't beat in straight flight. "Hard G" is read as the limiter off; the full normal pull needs about 22 to 32.

**What it gives up.** The yardstick of 2026-12-30 (three spaced missiles kill about 75%, four 80% or more) no longer holds for a pilot who defends well: at about 30 flares each, 120 beat four. Full lock from behind at 0.8 to 2.5 NM, 3 to 4 s apart, kills before -> after, hard turn: one 9 -> 0%, two 40 -> 0%, three 90 -> 0%, four 97 -> 34%. Gentle turn (3 g): 56 -> 1, 84 -> 1, 100 -> 85, 100 -> 100%. Going by g instead of angle of attack, so that a jet that has spent its speed gets less from its flares, did not bring it back, and left slow jets unable to beat a missile with 24.

**Bots** (losses by missile): Hard 1v1 21 -> 6% (150 matches), Hard 2v2 55 -> 20% (40), Medium 1v1 72 -> 65% (80; a missile's kills 65 -> 31%). No bot numbers were changed. **2v2 leans further to the rate jets**: `balance 200`, Hard, the rate pair wins 77 ±6 -> 85 ±5% (goal 50), 1v1 53 ±7 -> 64 ±7%; the shares of position gained hardly move. With fewer missile kills, more is left to the gun.

Protocol 76, replay version 58.

## 2027-01-01: Both jets a step closer to the real ones

**Owner**, after flying the real F-16C and F/A-18C numbers as a trial: "The game's jets feel much better than the real jets", and "start with the current game's jet's and see where we can tweak them to bring them maybe slightly closer to reality without losing too much of the current game feel. I think having a slower feeling fight would be ok, a bit". On this step: "we can just go ahead and merge that. Work from there".

**Decision (numbers by the agent).** The rate jet is 10% heavier (12,512.5 kg) and the radius jet 15% (13,512.5 kg), each on the same wing and engine; the rate jet's limit is 9.5 g (was 10.5), 14.25 with the limiter off.

- **Weight is the lever** because it moves the two numbers furthest from real at once: the weight for the wing and the power for the weight. A smaller wing with a weaker engine would do the same with two changes.
- **The radius jet gets more** because it is further from the real one (45% of the Hornet's wing loading, now 52%; the rate jet 74% of the F-16's, now 82%). It also widens the gap between the jets, which the real pair does not have: held turn 1.9 -> 2.4 deg/s apart, tightest circle 960 -> 1,000 ft.
- **The inertias stay**, so the nose and the roll answer as they did.
- **Bots: `BotSlashEdge` 0.07 -> 0.085.** A bot in a faster jet that turns clearly worse makes one pass and runs. At 9.5 g the rate jet's quickest turn is 8% slower than the radius jet's (was 5%), just past the old mark, so its bots gave up the two-circle fight their jet is for. The mark is there to keep them in it, and stays short of the 9% at which the harness's plain jet should still run from its better-turning variant.

**Measured**, `balance 200`, Hard bots (not retrained), rate jet's share, main -> this: 2v2 fights won 85 -> 90% (goal 50), two-circle gains 61 -> 57% (70), one-circle gains 40 -> 42% (30); 1v1 won 64 -> 66%. Each is ±3 to 7, so no change in balance is shown. The trial on the older flares read 73 -> 68% in 2v2, with the bots' fault above in it.

Protocol 77, replay version 59.

## 2027-01-01: The radius jet's normal pull holds its tightest circle

**Owner:** "Best should be different for each jet. I'd think the best for the radius jet is to minimize radius and best for the rate jet is to maximize rate."

**Decision (numbers by the agent).** `FlyByWire.HoldTightest`: a player's normal pull in the radius jet settles on the tightest circle it can hold at its height and power, in the rate jet still in the fastest turn. Replaces the cost accepted on 2026-12-31. The limiter off, the fixed limit and both jets are untouched.
- **Within 5% of the tightest** (`HeldTurn.TightSlack`), at the most speed that allows. The very tightest sits where the engine only just holds it: 157 kt and 10.0°/s at 13,000 ft, and at 20,000 ft without the burner the jet fell off it and mushed along at 1 g. 5% wider gives 193 kt and 11.1°/s there, and holds.
- At 13,000 ft on the burner: 2,702 -> 1,675 ft, 14.2 -> 11.1°/s, 396 -> 193 kt. So it is slow once settled: 2.1 g and little speed left to go up with.

**Measured.** Head-on pass at each jet's best speed, full pull and burner, 13,000 ft: the radius jet's lead when it gets its nose on in one circle 16 -> 73°, the rate jet's in two circles 68 -> 36°. Bots fly the fixed limit, so the game's bot matches are the same. With bots made to fly the player's pull (branch `best-turn-bots`, `BOT_BEST_TURN=2`, 300 fights a row), rate jet's share, before -> after: 2v2 won 91 -> 91%, two-circle gains 61 -> 60%, one-circle 44 -> 41%, 1v1 won 78 -> 60%.

Protocol 78, replay version 60.

## 2027-01-01: A heavier radius jet, and thrust set by thrust to weight

**Owner:** "The jet turn radius seems really tight, the radius jet"; "what about just more weight, but then more thrust to keep the same thrust to weight?"; without the burner "at the true hornet's 0.71"; and "let's make the game code always calculate thrust from a set thrust to weight, so when we change weight thrust will move accordingly". After flying it as a trial: "Looks good."

**Decision (numbers by the agent).** The radius jet weighs 15,134 kg (+12%) on the same wing, with its inertias and speed brake up by the same 12%. Burner thrust to weight stays 1.14, dry goes 0.51 -> 0.71. `Airframe` holds the two ratios; the thrust in newtons is worked out from them and `EmptyMass`. The rate jet has the ratios it had, so it flies the same.

- **Full burner per weight is the same at every speed.** More dry thrust under the same total leaves the burner less to add, which would have changed full burner slow and in the boost, so `StaticDryShare` (0.7 -> 0.503) and `BurnerBoost` (1.75 -> 2.57) were set to cancel it.
- **Cruise throttle 0.36 -> 0.255**, so that hands off the jet cruises about as fast as before on the stronger engine.
- **Bombs are left out of the weight** that sets thrust, or carrying one would cost nothing.
- **Attack and defend bots also let the bomb go in the pull-out.** The jet now runs in faster, and its pull-out began just before the bomb would reach the field, so they never dropped it and finished the field with the gun.

**Measured.** At 13,000 ft on the burner the normal pull goes 1,675 -> 1,846 ft, 11.1 -> 10.7°/s, 193 -> 204 kt. Head-on pass, full pull and burner: the radius jet's lead in one circle 73 -> 69°, the rate jet's in two 36 -> 44°. `balance 200`, Hard bots (not retrained), rate jet's share, before -> after: 2v2 fights won 90 -> 91% (goal 50), two-circle gains 57 -> 59% (70), one-circle gains 42 -> 39% (30); 1v1 won 66 -> 69%. Each is ±3 to 7, so no change in those is shown; in 1v1 the rate jet's two-circle gains went 30 -> 35% (±2), more than chance.

**Attack and defend got easier for the attackers in teams** (`airfield 60`, Hard): they win 35 -> 55% of rounds at 2v2 and 63 -> 83% at 4v4 (12 -> 7% at 1v1), dropping 0.8 -> 1.3 and 1.4 -> 1.8 bombs a round. The release in the pull-out and the stronger engine without the burner were not measured apart.

A tuning file saved with the old thrust sliders in kN loses those two lines; the rest of it loads.

Protocol 79, replay version 61.

## 2027-01-01: A full pull is caught at Best Rate or Best Radius, in every jet

**Owner:** "a turn/throttle capture mechanic where it'll function the same for every jet. Each jet will have it's best sustained rate and radius, and then a max performance where the jet will give it everything"; "Computer controls throttle in a capture turn, but never lights the burner"; under best rate "it should remain on best rate ... If we fall too far from best rate it'll automatically switch over to best radius ... We can try just whichever we are closer to". Shown the test copy and its pictures: "yes this is great. build it, merge it". He named the indicators Rate, Radius and Override, under the g.

**Decision (numbers by the agent).** `PullGate` and `HeldTurn`; what it does is in docs/design.md. Replaces the pull that held one turn per jet (`FlyByWire.HoldTightest`, gone).
- **The switch is the speed halfway between the two gates.** It needs no buffer: above it the pull speeds up toward Best Rate, below it slows toward Best Radius, so a jet doesn't sit on it.
- **Letting go of the limiter off always gives Best Radius**, held until the pull is let go. Else a tap while still fast would jump straight back to Best Rate. It is a fourth state of the gate, in the jet's own flight-computer memory (one more byte a snapshot), so a client's prediction agrees with the host.
- **A partial pull never turns harder than a full one.** With no cap, easing a slow jet's stick a little would have pulled deeper than all of it.
- **The gates go by the power asked for, not the engine's now**, or easing the throttle would move the gate it is easing toward.
- **3 s to arrive, was 5.** At 5 the last 20 kt took over 10 s. The pull is at the g or angle limit for longer on the way down.

**Cost:** the radius jet no longer goes to its tight circle by itself from a fast pass. Head on at 13,000 ft on the burner, each jet at its best speed (556 and 335 kt), nose on first: one circle on a plain full pull, the rate jet by 12°; with the override tapped at the pass, the radius jet by 39° (by 69° with the pull before). Two circles: the rate jet by 78°, tapped 58°.

Protocol 80, replay version 62. Bots are untouched.

## 2027-01-01: The gates never touch the pilot's burner

**Owner**, after flying the gates: "The flight computer was cutting my afterburner, that needs to be fixed. It shoudl never override the pilots afterburner, but could just pull harder if it needs to slow down". Told the cause: "ok great, build the fix, merge it".

**Decision.** With any burner asked for, the throttle is the pilot's alone and only the pull slows the jet, up to the normal g limit. Without it the computer runs the throttle as before.

**Cost:** low and fast on the burner no g allowed can slow the jet, so it runs away from the gate again (numbers in docs/design.md). The speed mark above the band is the cue to come off the burner.

**Also (agent):** the limiter off gave the throttle back to the pilot, so with the trigger left alone a full pull dropped from full dry to cruise power (about a third) the moment Override was pressed. It now keeps full dry. Found in review.

Protocol 81, replay version 63. Bots are untouched unless `BOT_GATES=1`.

## 2027-01-02: A jet too slow for its gate always wins the speed back

**Fault.** The owner's rule is that under Best Radius a full pull slowly wins its speed back. It didn't always: the pull never went under the g of the centred stick, which holds the height at the bank flown, and only put half the thrust left over at that g into speed. Slow, that turn's drag was all the thrust, so nothing was left and the jet stayed there. At 13,000 ft without the burner the radius jet from about 165 kt or less ended at 132 kt and 4.5°/s. The same at 26,000 ft in both jets, and there in the radius jet on the burner too.

**Decision (agent).** Too slow, the pull leaves at least 1 m/s² (2 kt a second) for speed, and may ease to 0.8 g for it. 0.6 was too slow (the rate jet at 26,000 ft still wasn't back after 90 s); 1.5 sank the radius jet 430 ft there. The throttle is as before: never the burner, and never the pilot's taken.

**What moved.** Level full pulls started at 72 mixes of jet, height, power and speed: the 48 started at or above their gate fly as before to 0.01 kt after 10, 20 and 60 s. Of the 24 started 7 to 10% under it three moved, all the radius jet without the burner: it is up to 11 kt faster after 10 to 20 s, having turned up to 8° less.

Protocol 82, replay version 64. Bots are untouched unless `BOT_GATES=1`.

## 2027-01-02: The rate jet rolls at 300°/s, as a real F-16 does

**Owner:** "We need to reduce the roll rate down to 300 degrees per second to match a real F16." It was 365 (his +30% of 2026-12-26).

**Decision (agent).** Only the roll the flight computer asks for changes (`RollRate` 6.37 to 5.24). The rudder power that came with the faster roll stays, since slow and in a hard pull it is what lets the jet roll at all.

**Measured** at 13,000 ft, peak roll at 350 kt: 365 to 300°/s with no pull, 259 to 195 in a full pull. Half a roll takes 0.84 s (was 0.75), in a full pull 1.32 (was 1.22). In a full pull at 214 kt and slower nothing changes: there the rudder is the limit, not the computer.

Protocol 83, replay version 65. The radius jet is unchanged (281).

## 2027-01-02: One simple graphics choice, for PCs without a graphics card

**Owner:** "We need a super simple graphics settings for older pcs with no graphics cards".

**Decision (agent's calls).** Graphics: Normal or Simple, one button on the Settings page. What it changes is in docs/design.md.
- **It replaces "Scenery: full / simpler"**, which was for slow PCs too; whoever had that on gets Simple.
- **Everything at once, from the next launch.** The renderer can only be chosen before the engine starts, and it is what matters most: old built-in graphics may have no Vulkan, and Normal's shaders are made for it. One restart also keeps the jets and the land from having to rebuild themselves in flight.
- **A PC without Vulkan gets Simple by itself.** A setting inside a game that runs at one frame a second is no use. A PC with slow built-in graphics that does have Vulkan starts on Normal: newer built-in graphics may manage it, and the game can't tell beforehand.
- **Smoke, vapour and flares stay**, because they are part of the fight: smoke gives a missile away, vapour shows who is pulling. Asked "can smoke and flares be drawn very basically?", they became flat dots of one colour.
- **No clouds (owner):** "you can just remove clouds for simple, that's probably better than solid clouds (that seems like a disadvantage)". The agent's first version had solid ones. Online, a Simple player now sees a jet that a cloud hides from a Normal player; nothing in the rules uses clouds.

**Alternatives.** A page of separate settings (he asked for super simple). Lowering the resolution alone: the land's shader and the see-through clouds would still be most of the work.

## 2027-01-02: A real-looking lift curve and stall loop, and the rate jet's Override at 12 g

**Owner (by voice).** Of the rate jet's lift curve, which peaked at 24°, dropped and ran flat: "No aircraft has a lift curve that shape." Of the stall: "these hysteresis curves below at post stall need to be fixed too." And: "let's limit the rate jet to 12 Gs. In the override."

**Decision (numbers by the agent).**
- **The rate jet's curve rounds over and falls smoothly**: the same up to 20°, peak 1.38 at 26°, 1.16 at 35° (was 1.37 at 24°, 1.01). The normal pull stays at 18° (`PullShare` 75% of 24° is now 69% of 26°).
- **Not the real F-16's curve**, which climbs to 1.9 at 35° (NASA TP-1538): its computer, not its wing, stops it at 25°. With it both jets would peak at the same angle, and the owner wants the radius jet to have the higher one (2026-12-26).
- **A stalled wing keeps most of its lift**: 73% in the rate jet, 62% in the radius jet. It kept under a third, while its drag was already a flat plate's; now the lift is the same plate's. On the way down it meets the plot again at 12° instead of jumping to it. The pilot's cues (shake, horn, vapour) still last until the jet flies again.
- **The rate jet's Override is 12 g** (`OverG` 12 / 9.5). A 12 g pull now blacks out as fast as 14.25 g did, because the blackout goes by the jet's own Override limit.

**Measured** at 13,000 ft on full burner. Rate jet, hardest Override turn: 27.7°/s at 545 kt to 25.6 at 501 kt, circle 1,902 to 1,889 ft. Radius jet: 27.7°/s at 360 kt, as before. Full pulls and held turns: unchanged in both. Override to stall: rate jet 1.47 to 1.49 s, radius jet 1.92 s as before. Out of the stall again after another 2.3 and 2.9 s, as before. Bots, 500 decided fights each with the newest trained bots, the rate jet's wins: 1v1 53 to 50, 2v2 73 to 69, within chance. They were run on these jets in another thread.

## 2027-01-02: Lock by one aspect angle, in a wider cone with no aim penalty

**Owner:** "I want to make missile lock build faster from a side profile." Then: "if you're lead or lag turning you won't have the target centered in your nose cone. I don't think we should deduct for that. It should be a binary they are or are not in you're cone. The cone should be pretty large." On the angles: "35 degree cone is good"; "just be a single aspect angle measured from nose to nose"; "just make it a clean equation based on that angle"; "max lock rate at 0, and the slowest at 135".

**Decision (owner's rule, a trial he has yet to fly).** Each on its own F1 slider (Lock page).
- **Cone 35° (was 20°), all or nothing.** Flown in the flight model at 13,000 ft, a radius jet on the same circle as its target holds it 7 / 19 / 28 / 40° off the nose at 1,000 / 2,000 / 2,500 / 3,000 ft at its Radius gate, and 2 / 10 / 15 / 21° at the Rate gate. The nose points 10 to 17° inside the flight path in a full pull, so these are lower than plain circle geometry says.
- **Share = (135 − aspect) / 135**, aspect being the angle between the two noses: 0° nose to tail, 180° nose to nose. Nothing from 135°. It replaces the curve by where you sit round the target.
- **Nose to nose the lock stops, it is not taken away (agent's call).** Out of the cone it drains as before.

| Inside 1 NM, cold target | Before, on the nose | Before, 15° off | Now, anywhere within 35° |
| --- | --- | --- | --- |
| 0°, nose to tail | 0.9 s | 8.0 s | 0.9 s |
| 45° | 1.9 s | 17.7 s | 1.3 s |
| 90°, crossing | 5.2 s | 47 s | 2.6 s |
| 120° | 10.3 s | 94 s | 7.9 s |
| 135° and up | 13.5 s and up | over 2 min | never |

**Tried first.** 40% at the side and a flat nothing within 70° of the target's nose: the owner wanted one clean equation.

**Front-quarter passes.** Two jets at 400 kt on a collision course from 8 NM: a true head-on pass gives nothing. At 120° the tone comes at 3.5 NM on a cold jet and 3.8 on the hottest; at 130° never on a cold one, 3.5 NM on the hottest; from 135° never.

**The tone is not a promise of a hit.** A missile needs room to turn: no flares, 400 kt, 75 lock, one fired 30° or more off the nose inside 2,000 ft mostly flies past, as does one 20° off from straight behind.

**Not measured.** The bots' fights will change: no lock comes from a head-on pass any more, and crossing and turning shots come much sooner. No bot fights were run: bot work is stopped at the owner's word. SAM missiles get their lock from `SamLock`, so none of this touches them.

Protocol 86, replay version 68.

## 2027-01-02: A missile swings onto its target in a launch phase

**Owner:** "It'd be cool to see it launch and pull hard toward the high aspect jet", and then: "I wonder if we just make it have some initial launch / track situation so we don't have to completely redo how the missile lock works."

**Decision (owner's idea, numbers by the agent).** On main at his word after the clip and the numbers below, before he had flown it; the lock rules above came with it. From 0.3 to 1 s after launch the motor's exhaust adds 30 g sideways, as an AIM-9X's does, and until 1 s following the target costs no lock. After that nothing is changed: 35 g at most, the fins, the lock drain and the flares. Both numbers are on the F1 Missile page. In the picture the missile's nose leads its path in a turn.

- **It aims at the meeting point in that phase.** The plain law steers by how fast it closes; fired at a crossing jet off the nose it closes slowly at first and barely turned (18° in the first second, 53° now).
- **Flares work from the first moment**, or a close shot could not be beaten.
- **1 s, not longer.** At 1.5 s and more an Override break at launch no longer saves a jet that was fired at from ahead (15 of 24 hit, for 5 at 1 s, aspect 135°), and turning saves almost nobody.

**Measured** at 13,000 to 18,000 ft, full lock behind, 100 crossing, 45 from ahead, no flares, both jets:

| Hits | Before | Now |
| --- | --- | --- |
| From behind, jet already in a steady full pull | 0 of 10 | 7 of 10 |
| From behind, Override break at launch | 7 of 10 | 8 of 10 |
| Crossing, flying straight | 18 of 40 | 30 of 40 |
| Crossing, full pull at launch | 9 of 40 | 30 of 40 |
| Crossing, Override break at launch | 6 of 40 | 23 of 40 |
| Aspect 135°, Override break at launch | 0 of 24 | 5 of 24 |
| Nose to nose, flying straight | 12 of 24 | 24 of 24 |
| Nose to nose, Override break at launch | 5 of 24 | 8 of 24 |

Crossing shots were at 1,500 to 6,000 ft and 0, 15 and 30° off the nose each way. From 1,500 ft it always flies past: it is too close to come round in time. Flares, best timed: 24 in a full pull beat every shot tried, as before, and 60 flying straight beat all from behind, 83% crossing and 87% nose to nose, as before; but on a crossing shot the time in which to start them fell from 5.6 to 2.4 s with the full pull, and from 3.8 to 1.4 s flying straight.

**Tried first.** Steering with the exhaust for the whole burn and a 60 g limit: the owner's short phase does as much and leaves the lock rules alone.

**Reversing.** A crossing jet already in a full pull rolls and pulls the other way at a set time after launch (3,000 to 6,000 ft, hits of 30, no flares):

| | At 0.3 s | 1 s | 2 s | 3 s | Keeps turning |
| --- | --- | --- | --- | --- | --- |
| Rate jet, full pull | 15 | 21 | 26 | 24 | 10 |
| Rate jet, Override | 8 | 15 | 23 | 23 | 10 |
| Radius jet, full pull | 26 | 29 | 30 | 29 | 25 |
| Radius jet, Override | 12 | 18 | 27 | 29 | 25 |

Only an Override reversal during the swing or just after it helps, and the radius jet much more than the rate jet, for which keeping the turn in is as good. Later the roll takes the g off for a moment, and that gives the missile an easier target.

**In fights** (Hard bots not trained for it, another thread's count): missiles made 82% of the weapon kills in 1v1 and 89% in 2v2, for 15% and 51% before; with the lock rules alone 19% and 55%. The owner had these numbers and a balance sheet of it; the numbers are to be tuned with the bots trained on it. Nose to nose no lock builds any more, but one built earlier is kept, so a head-on shot is possible and stronger against a jet that flies straight on.

Protocol 91, replay version 71.

## 2027-01-02: One standard picture of the jets and their balance

**Owner:** "a standardized way to convey each jet's setup", then "a single unified graphic"; on 2027-01-02 he marked up what is on it.

**Decision (owner).** `tools/StatSheet/sheet.py` makes `overview.png` the same way for any version:
- **Four balance bars:** 1v1 wins, 2v2 wins, two-circle, one-circle. No goal marks. Each count is 500 decided fights; draws and fights with a SAM kill are flown again.
- **Under them,** which bots flew and how the circle bars are scored.
- **The jets side by side:** best sustained rate and radius, Override rate and radius, top speed, g limits, thrust to weight, weight.
- **Each jet has its own line of bots, by letter:** Rate Gen A and Radius Gen A first. Rate 22 and Radius 21, the Hard bots in the game, are the last with shared numbers.

**Agent's calls.** The circle bars are the 1v1 figures; the 2v2 ones stay in `balance.json`. The balance is a data file, not flown by the script, since the count takes far longer than the picture. Chrome draws it, so Chrome and Pillow are needed to run it, not to build or play the game.

## 2027-01-02: Hard is Rate Gen B and Radius Gen B

**Owner.** "Let's add it to main and train all the bots on this new lock and missile", "let's get better generations of both jet's bots", and each jet is its own line of bots, by letter.

**What came in.** `HardNumbers.cs` now holds a set for each jet, trained one against the other on the pull gates, the new lock rules and the launch phase. What is new in how they fly:
- **High.** Every set before came in at 500 m. Against a team of the other jet alone the rate jet now comes in at 4,500 m, and radius jets at 2,200 m, each next one 1,500 m above the one before. Nothing else tried that night moved the fights as much.
- **The look ahead knows the lock rules of the game**, by one aspect angle; it still used the old ones.
- **The radius jet has two ways to fight a 1v1**, and picks by whether the enemy is still speeding up on its way in, which a player can see too.
- **The rate jet shoots only when the missile gets there soon**, and keeps its speed up. In 2v2 one leads and one trails.
- **Hard bots fly by the pull gates** as a player does (`BotNumbers.Gates`). Medium and Easy are as they were.

**Measured.** 500 decided fights each, draws and fights with a SAM kill flown again, the rate jet's share: 1v1 70 (two-circle 24, one-circle 42), 2v2 62 (44 and 44). Missiles make 65% of the kills in 1v1 and 67% in 2v2. Free for all, attack and defend and the levels: [design.md](design.md), [sims/bot-levels.md](sims/bot-levels.md).

| 150 fights each, rate jets v radius jets (±5 to 8) | 1v1, rate jet wins | 2v2, rate pair wins |
|---|---|---|
| Rate 22 v Radius 21 | 30 | 73 |
| Rate Gen B v Radius 21 | 91 | 78 |
| Rate 22 v Radius Gen B | 10 | 34 |

**Known.**
- Heights are a contest without an end: a radius jet that reads the rate jet's height and matches it beats this rate jet about 60 to 40, and a rate jet that comes in 1,500 m below beats that one. Training goes on.
- In two-circle fights the rate jet gains less than half of the angles. A well flown radius jet slows to about 180 kt and turns inside it; more drag on slow turns did not change that.
- The height counts only when every enemy is the other jet. In mixed teams they come in low as before.

**Tests.** `OfflineTheVictimIsNeverShownInThePast` looks at 24 flights, was 12: these bots kill more by missile, and 12 flights held too few gun kills for what it checks. The check itself is the same.
