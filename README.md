# All the Circles *(codename)*

Online dogfighting on real flight physics, 1v1 to 4v4, elimination. Simple controls, a true sim underneath: heat-seeking missiles that run out of energy, flares that only work if they outshine you, a gun that needs lead. Choose how to close on the map, then fight the merge. Fuel is the clock.

- **Vision:** [docs/vision.md](docs/vision.md): the mission, the two bars the game must clear, and the principles
- **Design:** [docs/design.md](docs/design.md): the game as built, with numbers
- **Roadmap:** [docs/roadmap.md](docs/roadmap.md): what's next

The earlier arcade mode (three jets, Missile > Boost > Turn, jet picker) is gone for good; there is one game, on the flight sim.

## Play (Godot)

1. Install the **.NET build of Godot 4.7** (the download labelled ".NET", not the standard one) and the **.NET 8 SDK** or newer.
2. Open Godot → **Import** → pick `project.godot` in this folder.
3. Press **Play** (F5). Godot builds the C# project, then the game builds its world, jets and HUD from code (`game/GameRoot.cs`). `game/Main.tscn` is a single node; the only other scene is the flight test (`game/flight/`).
4. Pick a match size and press **Enter**.

### Online with friends
One person picks **Host online game**; the others pick **Join online game**. On the same network the host shows up in a list; over the internet, type the host's address. In the lobby everyone picks a team and pylons, the host picks the size and presses **Launch**, and bots fill the empty seats. Up to 8 people.

- Over the internet the host forwards **UDP port 47800** on their router to their PC. Windows asks the host to let the game through the firewall the first time: allow it.
- Two copies on one PC: `godot --path . -- --host` and `godot --path . -- --join=127.0.0.1`.
- Try a bad connection: add `--netlag=100 --netloss=5` (100 ms on each packet this copy sends, 5% lost).
- More: `--port=N`, `--name=NAME`, `--netstats` (ping and corrections every 5 s), `--botseat` (a bot flies your jet), `--autostart=N` (host launches when N people are in). How it works: [docs/network.md](docs/network.md).

The Godot.NET.Sdk version in `AllTheCircles.csproj` must match your editor version.

### Flight test
**Flight test** on the start menu, or `godot --path . -- --flight`: one jet on the new physics model, no combat.

| Controller | Keyboard and mouse | |
|---|---|---|
| Left stick | WASD or arrows | Pitch and roll |
| Right stick | Mouse | Look around (eases back) |
| L1 / R1 | Q / E | Yaw: ramps in while held, eases out on release |
| R2 | Shift | Power, then burner |
| Back, Start | R, Esc | Restart, pause (then Enter or B for the menu) |
| Left stick click | F1 | Sliders |
| D-pad up / right / down | H / I / F3 | Hide help / invert pitch / flight data |

### Controls (match)
The flying is the flight test's, plus weapons.

| Keyboard and mouse | Controller | |
|---|---|---|
| WASD or arrows | Left stick | Pitch and roll (asks the flight computer for g and roll rate) |
| Q / E | L1 / R1 | Yaw |
| Shift | R2 | Power, then burner |
| Mouse | Right stick | Look around |
| Left mouse | A | Gun (put the nose on the lead pip) |
| Right mouse | B | Missile (wait for the box to go solid; SHOOT means in range) |
| Tab | Y | Map / fly |
| F1 | | Dev mode: sliders for missiles, flares, guns and more |
| H, Esc | Back, Start | Tips, pause (online the match goes on and your jet flies its map order) |
| F, T (when dead) | A, X | Next plane, ×4 speed |

Flares are automatic: when a missile is close they drop by themselves until they run out. Your part is to throttle back and put the missile on your beam so they work.

**On the map:** click to fly there, click a teammate to follow, Ctrl+click to select a bot teammate, wheel or buttons for altitude, middle mouse to zoom. With a controller, the left stick moves the cursor, A clicks, B selects, D-pad up/down sets altitude and RB zooms.

In menus the left stick moves the cursor and A clicks; Start launches. The menu has a pitch invert button and the pylon picker: outer and inner pairs, each missiles, flare pods or jammer pods.

## Repository layout

```
sim/      Pure C# simulation, no engine types (only System.*).
          Fixed 60 Hz tick, jets at 240 Hz. flight/ (FlightBody, fly-by-wire, terrain), World (match), Weapons (heat, missile flight, gun lead),
          Sensors, Pilots (autopilot), Orders, BotBrain, Definitions (all stats).
          Net/ (online play over plain UDP: host, client prediction and interpolation, lobby, LAN search).
game/     Godot layer: GameRoot (sim loop, chase camera, controls), flight/ (jet model, world, flight HUD, flight test),
          effects and trails, immediate-mode HUD, menu and map, sound (Sfx, and Audio/: generated one-shots and cockpit tones, engine-free), input. Conv.cs maps sim axes (+Z forward) to Godot's (-Z forward).
project.godot, AllTheCircles.csproj   Godot project.
tools/
  Play.ps1         Desktop launcher: pull the branch from GitHub, build, start Godot.
  SimTests/        NUnit tests for the sim. Run without Godot.
  BalanceHarness/  Bot-vs-bot matches: pacing, weapons, and the plan-vs-plan strategy matrix.
  SoundLab/        Renders the generated sounds (game/Audio) to WAV for listening without the game.
docs/     Vision (why), design (what), roadmap (when), strategy (plan-vs-plan results), network (online play), decisions.
```

Keeping the sim engine-free means it can be tested and balanced from the command line, and later run on a headless dedicated server.

## Without Godot (needs .NET 8 SDK or newer)

```bash
dotnet test tools/SimTests
```

On a machine with only a newer SDK (e.g. .NET 10), set `DOTNET_ROLL_FORWARD=Major` first.

```bash
dotnet run -c Release --project tools/BalanceHarness -- 40
```

```bash
dotnet run -c Release --project tools/BalanceHarness -- plans 50
```

The strategy matrix: every team plan against every other ([docs/strategy.md](docs/strategy.md)).

```
dotnet run -c Release --project tools/SoundLab     # WAVs in tools/SoundLab/out
```

Tuning: every number lives in `sim/Definitions.cs`. Change it, rerun the harness, and compare the matrix.
