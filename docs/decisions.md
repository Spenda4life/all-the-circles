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

## 2026-12-06: Terrain safety owns the g limit near the ground

**Decision (agent, issue #12).** `Autopilot.ApplySafety` now takes the pilot's g cap by reference and raises it to the airframe's limit when the ground is close, and adds a pull-out check for dives (`Autopilot.PulloutMargin`): the height lost rolling upright and pulling out at 80% of the g the present speed allows, over the highest ground under that arc. Below 350 m of margin the bot pulls for a climb at full g. The harness counts fuelled and empty-tank crashes apart.

**Why.** The one fuelled crash in the 2026-12-05 run came out of an extension in a 60° dive at 200 m/s. The 9 s look-ahead saw the ground and pointed the nose up, but the cruise branch had capped the pull at 4 g, so the jet flew a 1.5 km radius into the ground. The caps exist to save energy in a fight or to fly gently on the map; none of them is worth a jet. The pull-out check makes the trigger depend on speed and dive angle rather than a fixed 9 s window.

**Alternatives.** Lift the 4 g cruise cap: rejected, it keeps map flying gentle and fuel-cheap. Lengthen the look-ahead window: rejected, it would pull up too early in slow, shallow flight and still not know about the g limit. 80% of available g leaves room for the roll and the flight computer's lag; the harness and the dive tests passed with it, so it was not tuned further.

## 2026-12-06: Cloud sessions without nuget.org verify through a shim

**Decision (agent, issue #12).** When `api.nuget.org` is blocked, a worker builds `tools/BalanceHarness` (no packages) offline with an empty package source and runs the SimTests through a small NUnit stand-in outside the repo, and says so in the PR. The game build and the real `dotnet test` are left to the reviewer.

**Why.** The repo's rule is to say so rather than skip checks silently; running the same test code through a stand-in still catches regressions in `sim/`. The stand-in is not committed: it would be a second test framework to maintain.
