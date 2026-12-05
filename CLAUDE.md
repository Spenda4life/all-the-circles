# CLAUDE.md

Guidance for Claude working in this repo. Player-facing docs are [README.md](README.md), [docs/design.md](docs/design.md) and [docs/roadmap.md](docs/roadmap.md); read design.md before changing gameplay.

## What this is

**All the Circles** (codename): an online jet dogfighting game, 1v1 to 4v4, elimination. Godot 4.7 (.NET build), C#.

The core intent: **simple for the player, complex behind the scenes.**
- The physics is as true a sim as performance allows: a 6-DOF rigid body with lift, drag, stall, wave drag, engine spool and burning fuel. Turn rate, top speed and climb *come out of* the model; never set them directly.
- The controls are simple: a fly-by-wire layer turns the stick into a g request and a roll rate. "Arcade" only ever meant easy to fly, never simplified physics. The old arcade model (a Missile > Boost > Turn triangle, a countermeasure rule, shot quality) was deliberately removed. Don't bring back scripted outcomes.
- The weapons are physical too. Whether a missile reaches its target, or a flare fools it, comes out of the simulation (heat, seeker gate, energy, proportional navigation), not a dice roll or a rule.
- Fuel is the match clock. Matches open on a map (positioning phase), then the fight happens in third person.

The user is the designer and play-tester. Feel and visuals are approved by them playing, so give them a way to try a change (Flight test, F1 sliders) rather than declaring it done.

## Architecture: the one hard rule

```
sim/    Pure C#. Only System.* (System.Numerics for vectors). NO Godot types, ever.
game/   Godot layer: reads the sim, draws it, feeds input in. Never owns game state.
tools/  Command-line projects (tests, balance harness) that compile sim/ directly.
```

- `sim/` must stay engine-free so it can be tested from the command line and later run on a headless, server-authoritative dedicated server (roadmap: network test). `tools/SimTests` compiles `sim/**/*.cs` without Godot, so a Godot reference in `sim/` breaks the tests.
- **Determinism:** randomness goes through `SimRandom` (seeded xorshift), never `System.Random`, `DateTime` or wall-clock time. The sim advances only by its fixed tick.
- **Timing:** the world ticks at 60 Hz; jets sub-step 4× (240 Hz), missiles 2×, bullets use sub-tick timing. Keep new physics inside this scheme.
- **Axes:** the sim is +X right, +Y up, **+Z forward**. Godot is -Z forward. Convert only via `game/Conv.cs` (`.G()` sim→Godot, `.S()` Godot→sim). Rotation signs are documented at the top of `sim/SimMath.cs`.
- **Units:** SI inside the sim (m, m/s, kg, s, radians unless a name says Deg). The HUD shows speed in **knots and Mach only**: never km/h or mph.
- Everything is built in code: no art files, no imported models, sounds made procedurally (`game/Sfx.cs`). `game/Main.tscn` is one node; `GameRoot.cs` builds the rest. The only other scene is `game/flight/FlightLab.tscn`.

### Where things live
- `sim/flight/`: `FlightBody` (rigid body and `FlyByWire`), `Airframe` (aircraft constants), `Terrain` (the seeded height grid; the game draws exactly these heights, so what you see is what you hit).
- `sim/World.cs`: the match loop. `Weapons.cs` (heat, `MissileFlight.InRange`, `Gunnery.Aim` lead), `Sensors.cs`, `Pilots.cs` (`Autopilot.Steer`, and the local player's pilot), `BotBrain.cs`, `Orders.cs` (map orders).
- `sim/Definitions.cs`: **every gameplay number**. `sim/Tuning.cs`: the F1 dev-menu sliders (saved per machine, only values that differ from code defaults).
- `game/GameRoot.cs`: the sim loop, menu, camera and command-line args. `game/flight/`: jet model, world rendering (terrain, sky, clouds), flight HUD and the Flight Lab.
- Bots fly through the same stick and fly-by-wire as the player. Keep it that way: no bot-only physics.

## Commands

The .NET SDK is at `C:\Users\Mike\.dotnet\sdk-install\dotnet.exe` (on PATH in Git Bash). The machine has .NET 10, so set `DOTNET_ROLL_FORWARD=Major` for the tool projects.

```bash
DOTNET_ROLL_FORWARD=Major dotnet test tools/SimTests                                     # NUnit sim tests, no Godot
DOTNET_ROLL_FORWARD=Major dotnet run -c Release --project tools/BalanceHarness -- 40     # bot-vs-bot stats (CRASHES=1 lists crashes)
dotnet build AllTheCircles.csproj                                                        # compile the game
```

Godot (.NET build) is installed by winget at:
`%LOCALAPPDATA%\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe`
(the non-Mono `GodotEngine.GodotEngine` package beside it can't run C#; don't use it). `Godot.NET.Sdk` in `AllTheCircles.csproj` must match the editor version.

Launch args (after `--`):
- `--flight`: Flight Lab, one jet on the physics model, no combat.
- `--flight --shot=<folder>`: flies six set pieces and saves screenshots, then quits. Use it to check visuals without playing.
- `--shot=<folder>`: saves the menu, then a 4v4 with a bot in the player's seat at the start, first merge and first missile.
- `--autostart`: straight into a match.

Use a folder in the scratchpad for `--shot` output and look at the PNGs to verify visual changes.

`tools/Play.ps1` is the user's desktop-shortcut launcher: it pulls the current branch from GitHub (fast-forward only, skipped if the branch isn't on GitHub), builds and starts Godot. Be careful with it: it runs on the user's machine unattended.

## Working conventions

- **Verify the sim from the command line.** After changing `sim/`, run the tests; after changing weapons, bots or tuning, run the harness and compare against the "Measured" table in design.md (update the table if the numbers change meaningfully). Add a test in `tools/SimTests` for new physics behaviour (`FlightBodyTests.cs` and `TerrainTests.cs` show the style: fly the body and assert on outcomes).
- **Build the game** (`dotnet build AllTheCircles.csproj`) after touching `game/`; for visual changes, use `--shot`.
- **Tuning numbers** go in `sim/Definitions.cs` (or `Airframe` for flight constants), not inline. If a number should be play-tunable, expose it in `sim/Tuning.cs`.
- **Performance matters:** eight jets at 240 Hz must stay cheap (design.md records roughly 36 ms for 10 s of sim). Avoid allocations in per-tick code.
- **Keep the docs in step.** When behaviour changes, update design.md (it describes the game as it is now, with real numbers), tick off roadmap.md, and fix the README's controls tables if bindings change. Docs are written in plain, short, concrete English: numbers and what the player experiences, not code jargon.
- **Code style:** block-scoped `namespace AllTheCircles.Sim { ... }`, `AllTheCircles.Sim.Flight` or `AllTheCircles.Game`; braces on new lines; `_camelCase` private fields; nullable disabled; `///` summaries explaining *why* or what the player feels. Comments in the same plain English as the docs.
- **Controls** follow MSFS/FlightGear conventions: left stick pitch/roll, right stick look, L1/R1 ramped yaw, R2 power then burner, L2 brake. Keyboard and controller must both work for anything new (`game/InputReader.cs`); menus are driveable by controller.
- **Git:** work happens on feature branches (currently `flight-sim`); `main` is the base. Commit messages are a short summary line ("Flight computer: smooth out rudder wobble and Dutch roll") with a plain-English body. Commit or push only when asked.

## Current state (Dec 2026)

The NvN match now runs on the flight sim, with one airframe for everyone and physical weapons; the Flight Lab is kept as a test bed. Next on the roadmap: play-test the match, fix bots circling in 1v1 gun fights, a network test with simulated delay, then more jets and balance. See [docs/roadmap.md](docs/roadmap.md) for the live list and design.md's "Open questions".
