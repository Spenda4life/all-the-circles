# Goals

The owner sets direction here and in issues. Agents read this as commander's intent: decide how, record the call in [docs/decisions.md](docs/decisions.md), and keep moving.

## North star

Online dogfighting on real flight physics, 1v1 to 4v4, elimination. Simple controls, a true sim underneath: heat-seeking missiles that run out of energy, flares that only work if they outshine you, a gun that needs lead. Choose how to close on the map, then fight the merge. Fuel is the clock.

## Current milestone: play online with friends ("Now" in [docs/roadmap.md](docs/roadmap.md))

The owner's only milestone for now (2026-12-07): one player hosts a match on their own PC and friends join over the network ([docs/network.md](docs/network.md)).

1. **Online play works and feels right**: server-authoritative host, client prediction and interpolation, lag compensation, bots in empty seats, LAN and direct-address joining. Built; next is play-testing it with friends.
2. **Fix what play-testing online finds** before anything else (feel, dropped packets, the lobby).
3. **Engineering hygiene.** Zero build warnings; sim tests cover weapons, flight and the netcode; the sim-purity check passes.

The flight-sim rebuild goals (bots on tactics, no fuelled crashes, the network test, the jet triangle measurement) are done or measured; "find the game" resumes after this milestone.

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
