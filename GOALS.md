# Goals

The owner sets direction here and in issues. Agents read this as commander's intent: decide how, record the call in [docs/decisions.md](docs/decisions.md), and keep moving.

## North star

Online dogfighting on real flight physics, 1v1 to 4v4, elimination. Simple controls, a true sim underneath: heat-seeking missiles that run out of energy, flares that only work if they outshine you, a gun that needs lead. Choose how to close on the map, then fight the merge. Fuel is the clock.

## Current milestone: flight sim rebuild ("Now" in [docs/roadmap.md](docs/roadmap.md))

In priority order:

1. **Bots win turning fights on tactics**, not only by extending away from a stalemate: vertical, lag pursuit, energy management. Guns-only bots should finish fights too.
2. **No fuelled bot flies into terrain.** Crashes in the balance harness come only from jets with empty tanks.
3. **Network test with simulated delay.** Run the match through a client/server split with injected latency and loss; the sim stays engine-free (System.* only) so it can run headless.
4. **Measure whether a jet triangle emerges** from the physics (burner speed vs heat, turning vs missile energy, guns vs a slow turner). Measure first; add jets only when one plays well.
5. **Engineering hygiene.** Zero build warnings; sim tests cover weapons and flight; the sim-purity check passes.

Play-testing items (feel, visuals, match, sound) are the owner's; agents ship changes that can be play-tested and label them `needs-playtest`.

## Definition of done

- `dotnet build AllTheCircles.csproj` and `dotnet test tools/SimTests` are green on a fresh checkout, with no new warnings, and `tools/check-sim-purity.sh` passes.
- A PR that touches `sim/`, bots or tuning shows BalanceHarness numbers (`dotnet run -c Release --project tools/BalanceHarness -- 20`) before and after.
- `docs/design.md` and `docs/roadmap.md` are updated in the same PR when behaviour or a roadmap item changes; design calls go in `docs/decisions.md`.

## Non-goals

- The arcade mode (three jets, Missile > Boost > Turn rule, jet picker). Retired for good.
- Unity. Gone; the game is Godot 4.7 .NET.
- Art assets. Visuals are built in code.
- Bumping the Godot version or `Godot.NET.Sdk` in `AllTheCircles.csproj`. It must match the owner's editor.
