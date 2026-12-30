# Goals

The owner sets direction here and in issues. Agents read this as commander's intent: decide how, record the call in [docs/decisions.md](docs/decisions.md), and keep moving.

## North star

Online dogfighting on real flight physics, 1v1 to 4v4 elimination or a free-for-all of up to eight, first to 5 kills. Simple controls, a true sim underneath: heat-seeking missiles that run out of energy, flares that only work if they outshine you, a gun that needs lead. Choose how to close, then fight the merge. Mobile SAM sites driving in are the clock.

The game stands on three pillars, the three decisions of a match, in order (owner, 2026-12-11). Do all three well and you win; the game is balanced so that skill at these three is what decides a match, and nothing else does.

1. **The pre-game choice**: a jet, a loadout or similar, picked before the match starts. It sets what you are good at.
2. **The pre-merge plan**: squad tactics and strategy on the way in, how and where you choose to close.
3. **The fight**: energy management through the merge and after it.

Each layer should matter and feed the next: the pre-game choice shapes which plans make sense, and the plan shapes the energy state you bring to the merge.

**Balance goals** (owner, 2026-12-22), between the two jets with Hard bots, judged first in 2v2, two rate jets against two radius jets, with 1v1 as the check (owner, 2026-12-30): 50/50 over all fights, the rate jet wins 70% of two-circle fights, and the radius jet wins 70% of one-circle fights. The benchmark that measures it is the harness's `balance` mode ([docs/sim-report.md](docs/sim-report.md)); every sim report comes with a picture against these goals.

The whole point is energy management. No single tactic should win overall; the BFM-correct move for the situation should win (sell out energy for a reachable shot, a managed sustained turn when the payoff is longer term). Real BFM options are exaggerated enough that it is clear what each player is trying to do.

## Current milestone: make energy management the fight (set 2026-12-11)

Online play with friends is done (owner, 2026-12-10). "Find the game" resumes as this milestone, in this order:

1. **Fixes from online play-testing come first**, whenever they come in (feel, dropped packets, the lobby, build mismatch).
2. **Finish the debrief** (#131): parts 3 and 4 (#138, #139), so friends can rewatch a match together, then cut release 0.2.0.
3. **A simple front menu.** Opening the game is busy today: dev tools, version clutter, too many options. The first screen offers only what a player needs to start or join a match; settings, dev and debug options and version details move behind a Settings page.
4. **Break the stalemate.** Two-circle fights must not lock up into a chase where nobody gains ground. Disengaging from a stalemate has to be a viable choice (today breaking off just gets you shot).
5. **Loadouts that mean something.** Today's options (missiles, flares, jammer pods) give no real advantage one way or another. This is the pre-game layer of the three above. Decide first what the distinct strategies are (pre-merge plans and the fights they lead to), then simplify the pre-game choice so each option clearly serves a strategy and has a clear cost. Cutting options is fine.
6. **Bots that manage energy** (#125, next step #145).
7. **Head-on collisions.** One-circle gun passes should not end with jets flying through each other.
8. **Engineering hygiene.** Zero build warnings; sim tests cover weapons, flight and the netcode; the sim-purity check passes.

New ideas that serve energy-management play (for example SAM sites closing in, #113) are in scope for debate again.

Play-testing items (feel, visuals, match, sound, menus) are the owner's; agents ship changes that can be play-tested and label them `needs-playtest`.

## Definition of done

- `dotnet build AllTheCircles.csproj` and `dotnet test tools/SimTests` are green on a fresh checkout, with no new warnings, and `tools/check-sim-purity.sh` passes.
- A PR that touches `sim/`, bots or tuning shows BalanceHarness numbers (`dotnet run -c Release --project tools/BalanceHarness -- 20`) before and after.
- `docs/design.md` and `docs/roadmap.md` are updated in the same PR when behaviour or a roadmap item changes; design calls go in `docs/decisions.md`.

## Non-goals

- The arcade mode (three jets, Missile > Boost > Turn rule, jet picker). Retired for good.
- Unity. Gone; the game is Godot 4.7 .NET.
- Bumping the Godot version or `Godot.NET.Sdk` in `AllTheCircles.csproj`. It must match the owner's editor.
- All-aspect missiles. Both sides would unload head-on before the merge and the fight becomes point-and-shoot.
