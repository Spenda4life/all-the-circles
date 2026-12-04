# All the Circles *(codename)*

Arcade online dogfighting, 2v2 to 4v4, elimination. Pick an Interceptor, Fighter or Truck, choose how to close on the map, then fight the merge. **Missile beats boost, boost beats turn, turn beats missile**, and fuel is the clock.

- **Design:** [docs/design.md](docs/design.md)
- **Roadmap:** [docs/roadmap.md](docs/roadmap.md)

## Play the sandbox (Godot)

1. Install the **.NET build of Godot 4.7** (the download labelled ".NET", not the standard one) and the **.NET 8 SDK** or newer.
2. Open Godot → **Import** → pick `project.godot` in this folder.
3. Press **Play** (F5). Godot builds the C# project, then the game builds its arena, planes and HUD from code (`game/GameRoot.cs`). `game/Main.tscn` is a single node; The only other scene is the flight test (`game/flight/`).
4. Pick an aircraft (1–3), a match size, and press **Enter**.

The Godot.NET.Sdk version in `AllTheCircles.csproj` must match your editor version.

### Flight test (new direction)
**Flight test (new)** on the start menu, or `godot --path . -- --flight`: one jet on the new physics model, no combat.

| Controller | Keyboard and mouse | |
|---|---|---|
| Left stick | WASD or arrows | Pitch and roll |
| Right stick | Mouse | Look around (eases back) |
| L1 / R1 | Q / E | Yaw: ramps in while held, eases out on release |
| R2 / L2 | Shift / Ctrl | Power, then burner / brake |
| Back, Start | R, Esc | Restart, pause (then Enter or B for the menu) |
| Left stick click | F1 | Sliders |
| D-pad up / right / down | H / I / F3 | Hide help / invert pitch / flight data |

### Controls (combat sandbox)
| Keyboard and mouse | Controller | |
|---|---|---|
| Mouse | Left stick | Aim. The plane flies toward the circle, banking as hard as it needs to. Stop moving, or let go of the stick, and it rolls wings level. |
| Shift / S | RT / LT | Afterburner / brake |
| Left mouse | A | Gun |
| Right mouse | B | Missile (locks by itself; wait for the solid tone) |
| Space | X | Countermeasure (turn hard, burner off, missile close) |
| Tab | Y | Map / 3rd person |
| F1 | | Dev mode: sliders for jets, missiles, guns and more |
| H, Esc | Back, Start | Tips, pause |
| F, T (when dead) | A, X | Next plane, ×4 speed |

**On the map:** click to fly there, click a teammate to follow, Ctrl+click to select a bot teammate, wheel or buttons for altitude, middle mouse to zoom. With a controller, the left stick moves the cursor, A clicks, B selects, D-pad up/down sets altitude and RB zooms.

In menus the left stick moves the cursor and A clicks. D-pad left/right picks the aircraft and Start launches. The menu has a stick invert button.

## Repository layout

```
sim/      Pure C# simulation, no engine types (only System.*).
          Fixed 60 Hz tick. FlightModel, Sensors, World (weapons, locks, match), Orders, BotBrain, Definitions (all stats).
game/     Godot layer: GameRoot (sim loop, camera, mouse aim), primitive visuals and trails,
          immediate-mode HUD, menu and map, procedural sound, input. Conv.cs maps sim axes (+Z forward) to Godot's (-Z forward).
project.godot, AllTheCircles.csproj   Godot project.
tools/
  SimTests/        NUnit tests for the sim. Run without Godot.
  BalanceHarness/  Bot-vs-bot win-rate matrix to check the counter loop.
docs/     Design and roadmap.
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

Tuning: every number lives in `sim/Definitions.cs`. Change it, rerun the harness, and compare the matrix.
