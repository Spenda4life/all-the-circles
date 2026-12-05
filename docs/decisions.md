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
