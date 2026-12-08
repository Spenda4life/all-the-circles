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

**Decision (agent, PR #23).** The jet has no speed brake. Releasing the throttle gives cruise power; the pilot slows down by pulling g. The map's autopilot and bots can wind the engine back to idle (details in [design.md](design.md)).

**Why.** One control fewer, following the vision's rule that fewer buttons is better when the game plays the same ([vision.md](vision.md), principle 1). PR #23 gives no other reason.

**Measured.** The plan matrix moved a little: at 2v2 every plan sits between 36% (Rush) and 58% (Flank), with seven cycles (eight before); at 4v4 Cap still leads (66%), Low trails (35%), no cycles ([strategy.md](strategy.md#round-5-pylons-2026-12-05), end of round 5). How it feels to a player is not known yet: it waits on play-testing.

## 2026-12-06: Automatic flares

**Decision (agent, PR #23).** The flare button is gone. The missile warning sensor drops a pair every 0.5 s while a missile it has seen is 2.5 to 0.3 s from impact, until the 24 flares run out. The pilot's part is to throttle back and put the missile on the beam so the flares work. Dev mode can turn the button back on (F1, Flares page).

**Why.** "If the game plays the same with an input automated (like flares), automate it" ([vision.md](vision.md), principle 1), and the measurement showed it does.

**Measured.** Bots pressing the button with reaction time against the automatic dispenser, same bots and plans: missile hit rate 15% / 17% (2v2 / 4v4) against 16% / 16%, plan results within noise. The dispenser spends flares on every missile it sees, so a jet runs out 20 to 50% sooner (14 / 42 flares a match against 21 / 50), which is the intended "eventually you're toast" pressure ([strategy.md](strategy.md#round-2-automatic-flares-flank-and-pincer-2026-12-04), round 2). Feel waits on play-testing.

## 2026-12-06: Loadouts are pylons in mirrored pairs; fuel is fixed and is the match clock

**Decision (agent, PR #23).** Every jet carries the gun, 24 flares and 1,500 kg of fuel, plus four pylons filled in mirrored pairs (outer and inner) with missiles, countermeasure pods or jammer pods: six loadouts, picked on the menu. Everything carried is real weight and drag. Plan roles carry their own loadout: jets that go in low take Missiles + Jammers, Bait's bait Missiles + Flares, everyone else Missiles x2. Fuel is no longer a loadout choice; the backstop drops from 12 to 8 minutes. This replaces the round 4 loadouts (Standard, Heavy, Long range, Light, Defensive), which traded fuel, missiles and flares by weight.

**Why.** Fuel is the clock (vision principle 4: time pressure is physical, sized for a 5 to 8 minute match), and the vision says of fuel "nobody wants to carry more", so it is the same for everyone. The round 4 loadouts were a dial, not a rock-paper-scissors (no cycles), and anything with fewer missiles lost. PR #23 states no further reason for fixing fuel, and no pylon variant with a fuel choice was measured.

**Measured** ([strategy.md](strategy.md#round-5-pylons-2026-12-05), round 5). Whole-team loadouts are still a dial: every loadout without missiles loses (18 to 47%), flare pods never pay (Missiles + Flares loses to Missiles x2 at 13 to 50%), and one jammer pair is worth about one missile pair. As role tools, jammers revived going low (Low 20% → 40% at 2v2, Flank 42% → 53%), and the 2v2 plan matrix has eight counter cycles, up from four; 4v4 has one. Rush lost the most (to 28% and 39%) because it lived on Long range's extra fuel; giving it a new edge is open on the [roadmap](roadmap.md).

## 2026-12-06: Radar warning receiver measured and parked

**Decision (agent, PR #23).** Not merged. The radar warning receiver (a radar that is on can be heard by any enemy inside its cone out to 30 km, shared with the team; the low plans fly silent; amber ticks on the HUD scope) was parked on a `radar-rwr-experiment` branch, which is not on GitHub (owner's PC, if anywhere).

**Why.** It helped the listener, not the hider ([strategy.md](strategy.md#round-3-radar-gives-you-away-2026-12-05-not-kept), round 3). High, the simplest plan, got stronger (62% → 68% at 2v2) because it hears everyone who uses radar; going silent cost the low plans more sight than it gained them in stealth. Flank fell from 40% to 28% (47 of 50 matches against Cap were draws), and the 2v2 counter cycles went from seven to none (two at 4v4).

**Alternatives.** A version worth trying later: hearing a radar gives only a direction, not a position, and silent jets still get their team's radar picture over the datalink. Not measured yet.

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
- **The snapshot envelope carries what `Snapshot` leaves out** (each jet's order, whether a person flies it, numbered events with a kill's cause), so `Snapshot` itself is unchanged and the network test keeps measuring the same thing.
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
