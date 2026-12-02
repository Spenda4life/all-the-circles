# All the Circles *(codename)*

Arcade online dogfighting, 2v2 to 4v4, elimination. Pick one of five aircraft (Interceptor, Dogfighter, Missile Truck, AWACS, Stealth) and fight until one team is gone. It simplifies real air combat (energy, radar, the notch, datalink) without losing its feel, with the aircraft countering each other rock-paper-scissors style.

- **Design:** [docs/design.md](docs/design.md)
- **Roadmap:** [docs/roadmap.md](docs/roadmap.md)

## Play the sandbox (Unity)

1. Install **Unity 6 LTS** (any 6000.x) via Unity Hub.
2. Unity Hub → **Add** → *Add project from disk* → pick this folder.
   The first open generates `ProjectSettings/` and `Packages/`. Commit those so everyone shares them.
3. Open any scene (the default empty one is fine) and press **Play**.
   The game builds its arena, planes and HUD from code (`GameBootstrap`). No scenes or prefabs are needed yet.
4. Pick an aircraft (1–5), a match size, and press **Enter**.

Works with either the Built-in render pipeline or URP, and with either the old Input Manager or the new Input System package.

### Controls
| | |
|---|---|
| Mouse | Aim. The plane flies toward the circle. The cross is where your nose points. |
| W / S, wheel | Throttle |
| A / D | Roll |
| Left mouse | Gun |
| Right mouse | Fire selected missile |
| Q | Switch radar ↔ IR missile |
| Tab | Lock next target (when dead: next plane to spectate) |
| F / C | Flare / chaff |
| Space | Jam (AWACS) |
| H | Toggle role tips |
| Esc | Pause |
| T (when dead) | ×4 speed |

## Repository layout

```
Assets/AllTheCircles/
  Sim/    Pure C# simulation, no UnityEngine (asmdef: noEngineReferences).
          Fixed 60 Hz tick. FlightModel, Sensors, World (weapons, match), BotBrain, Definitions (all stats).
  Game/   Unity layer: bootstrap, primitive visuals, chase camera + mouse aim, IMGUI HUD/menu, input.
tools/
  SimTests/        NUnit tests for the sim. Run without Unity.
  BalanceHarness/  Bot-vs-bot win-rate matrix to check the counter loop.
docs/     Design and roadmap.
```

Keeping the sim engine-free means it can be tested and balanced from the command line, and later run on a headless dedicated server.

## Without Unity (needs .NET 8 SDK)

```bash
dotnet test tools/SimTests
```

```bash
dotnet run -c Release --project tools/BalanceHarness -- 40
```

Tuning: every number lives in `Assets/AllTheCircles/Sim/Definitions.cs`. Change it, rerun the harness, and compare the matrix.
