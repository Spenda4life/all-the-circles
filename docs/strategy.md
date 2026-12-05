# Strategy matrix

*Bar 2 of the [vision](vision.md): do team plans beat and lose to each other, rock-paper-scissors style? This file holds the measurements and what they mean. Rerun after any change that could shift strategy.*

```bash
DOTNET_ROLL_FORWARD=Major dotnet run -c Release --project tools/BalanceHarness -- plans 50
```

Bots fly each plan through the same physics, stick and sensors as a player (`sim/Plans.cs`, `BotBrain.Approach`). Each cell is 50 matches, alternating sides. With 50 matches a cell is good to about ±7 points, so read anything between 40% and 60% as even.

## The plans

| Plan | What the team does | What it costs |
|---|---|---|
| **High** | Climb to 8 km, line abreast, cold | Time to climb; seen by radar from far off |
| **Low** | 600 m, line abreast: under the ground radar sweep, and enemy radar only sees it inside 5 km | No energy at the merge; can't see far either |
| **Rush** | Burner to 360 m/s, commit from 12 km | Fuel, and a hot jet is a missile magnet |
| **Bracket** | Two halves 6 km apart, turning in on the enemy from both sides | Each half fights alone if the timing slips |
| **Bait** | One jet goes in ahead and drags the enemy back onto the rest, who trail 7 km behind, high and cold | The bait is exposed |
| **Stack** | Half at 8 km, half at 600 m, on the same line | Split support; the low half has no energy |
| **Cap** | Orbit at home at 6 km, fight anything the team sees inside 15 km | Gives the enemy the first move |

## Baseline: 2026-12-04

Start fuel 1,500 kg, 8 minute backstop. Row plan's share of decided matches (draws in brackets).

**2v2**

| | High | Low | Rush | Bracket | Bait | Stack | Cap | **Overall** |
|---|---|---|---|---|---|---|---|---|
| High | | 78% | 72% | 61% | 70% | 20% | 61% (9) | **61%** |
| Low | 22% | | 54% | 19% | 16% | 44% (16) | 10% | **27%** |
| Rush | 28% | 46% | | 30% | 8% | 12% | 38% | **27%** |
| Bracket | 39% | 81% | 70% | | 18% (12) | 40% | 40% | **50%** |
| Bait | 30% | 84% | 92% | 82% (12) | | 31% | 71% | **65%** |
| Stack | 80% | 56% (16) | 88% | 60% | 69% | | 86% | **74%** |
| Cap | 39% (9) | 90% | 62% | 60% | 29% | 14% | (50 of 50 drawn) | **49%** |

**4v4**

| | High | Low | Rush | Bracket | Bait | Stack | Cap | **Overall** |
|---|---|---|---|---|---|---|---|---|
| High | | 57% | 60% | 53% | 47% | 46% | 28% | **49%** |
| Low | 43% | | 32% | 4% | 8% | 28% | 16% | **22%** |
| Rush | 40% | 68% | | 31% | 16% | 22% | 22% | **33%** |
| Bracket | 47% | 96% | 69% | | 28% | 57% | 37% | **55%** |
| Bait | 53% | 92% | 84% | 72% | | 55% | 53% | **69%** |
| Stack | 54% | 72% | 78% | 43% | 45% | | 73% | **61%** |
| Cap | 72% | 84% | 78% | 63% | 47% | 27% | (50 of 50 drawn) | **62%** |

### What it says

1. **Strategy has real leverage.** The best plan wins about 70% overall and the worst about 22%, with the same jets and the same bots. The plan matters.
2. **Teamwork plans win.** Bait, Stack and Bracket, the plans where jets do different jobs, beat the plans where everyone does the same thing. That's the squad feel the vision asks for.
3. **No rock-paper-scissors yet.** No three plans beat each other in a circle by a clear margin. There are some partial counters: Stack beats High and Cap, and Bait beats Bracket and Rush. But Stack and Bait have no reliable answer.
4. **Two plans are dead.**
   - **Low** loses to nearly everything. Hiding doesn't pay enough: the ground radar sweep is rare anyway, eyes and forward radar still find you inside 5 km, and you arrive at the merge with no height to spend.
   - **Rush** loses to nearly everything. Speed to the fight isn't worth the fuel and the heat, because nothing rewards getting there first.
5. **Cap stalls.** Cap against Cap drew all 50 matches: both teams wait at home until time runs out. Waiting is a decent plan against attackers, and nothing makes anyone go. A real squad game can't have its safest plan be a guaranteed stalemate.

### What would make a cycle

Each dead plan points at a missing price on something else:

| Problem | Missing mechanic (from the vision's three sources) | Expected effect |
|---|---|---|
| Low never pays | **Radar gives you away:** an emitting radar shows on the enemy's warning receiver at about twice its own range. Low and silent jets get the first shot on teams that search. | Low beats High and Cap (radar users); still loses to anyone who looks down with their eyes |
| Rush never pays | **Something to reach first:** for example, a team that waits loses ground radar coverage or a scoring zone. (Map objectives weren't chosen, so this needs a decision.) | Rush beats Cap and slow setups like Bait |
| Stack and Bait have no answer | **Loadout:** extra fuel lets you go wide and fast, extra missiles let you win the long-range exchange; weight costs turn performance | Builds that punish split teams (Rush with missiles) and builds that punish waiting |
| Cap against Cap stalls | **A reason to move** (see the first open question) | No stalemates |

## Open questions for the vision

1. **What forces a team to commit?** Right now, waiting at home is safe and two waiting teams draw. Options: a shrinking arena, a ground radar that only covers the half you hold, a scored zone, or a draw that counts as a loss for both. Each changes the feel of the game.
