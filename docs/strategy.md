# Strategy matrix

*Bar 2 of the [vision](vision.md): do team plans beat and lose to each other, rock-paper-scissors style? This file holds the measurements and what they mean. Rerun after any change that could shift strategy.*

```bash
DOTNET_ROLL_FORWARD=Major dotnet run -c Release --project tools/BalanceHarness -- plans 50
```

Bots fly each plan through the same physics, stick and sensors as a player (`sim/Plans.cs`, `BotBrain.Approach`). The harness flies Medium bots here since 2026-12-30: Hard ones make their own team plan and ignore the one they are given, so against Hard bots nothing on this page applies. Each cell is 50 matches, alternating sides. With 50 matches a cell is good to about ±7 points, so read anything between 40% and 60% as even.

## The plans

| Plan | What the team does | What it costs |
|---|---|---|
| **High** | Climb to 8 km, line abreast, cold | Time to climb; seen by radar from far off |
| **Low** | 600 m, line abreast: under the ground radar sweep, and enemy radar only sees it inside 5 km | No energy at the merge; can't see far either |
| **Rush** | Burner to 360 m/s, commit from 12 km | Fuel, and a hot jet is a missile magnet |
| **Bracket** | Two halves 6 km apart, turning in on the enemy from both sides | Each half fights alone if the timing slips |
| **Bait** | One jet goes in ahead and drags the enemy back onto the rest, who trail 7 km behind, high and cold | The bait is exposed |
| **Stack** | Half at 8 km, half at 600 m, on the same line | Split support; the low half has no energy |
| **Flank** | Low (600 m) and fast (330 m/s) round one side, aiming 6 km behind them; cuts for their tail once in sight, and only commits from their rear half or inside 3 km | Long way round, fuel, no height |
| **Pincer** | Half go in high and slow as the anvil; the other half flank low and fast as the hammer | Each half is outnumbered until the other arrives |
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

## Round 2: automatic flares, Flank and Pincer (2026-12-04)

**Automatic flares** (the button is gone; the warning sensor drops a pair every 0.5 s in a missile's last 2.5 s). Same bots, same plans, auto against the old button:

| | Missile hit rate 2v2 / 4v4 | Flares used a match 2v2 / 4v4 | Plan results |
|---|---|---|---|
| Button (bots press it, with reaction time) | 15% / 17% | 14 / 42 | baseline |
| Automatic | 16% / 16% | 21 / 50 | within noise of the baseline |

**The game plays the same with one less button.** Missiles hit as often as before. The dispenser spends flares on every missile it sees, so you run out 20 to 50% sooner. That's the "eventually you're toast" pressure.

**Low and fast to get behind them.** At first the flankers always saw the enemy first (low under their radar), but only 5 of 33 kills came from behind: they kept their wide offset and ended up fighting on the beam. Once they cut straight for the tail as soon as they see the enemy, 11 of 35 came from behind. Popping up to the enemy's height on the way in made it worse (26 kills, 5 from behind), so that was dropped.

Overall win % with automatic flares:

| Plan | 2v2 | 4v4 |
|---|---|---|
| High | 62% | 58% |
| Low | 27% | 21% |
| Rush | 25% | 34% |
| Bracket | 50% | 54% |
| Bait | 66% | 66% |
| Stack | 64% | 60% |
| Flank | 40% | 36% |
| **Pincer** | **62%** | **62%** |
| Cap | 58% | 61% |

1. **Flank alone is a counter, not a plan.** It beats Bracket (66%), Pincer (62%) and Rush (74%) at 2v2, because those teams are split or committed forward and don't see it coming. It loses badly to Stack (4%), Bait (18%) and High (26%), which keep a jet high and looking. Against Cap nobody engages (50 draws).
2. **Pincer works.** Low and fast to the rear pays when someone else holds their attention. It's one of the three best plans at both sizes, and it beats Rush, Bracket, Bait (2v2) and Stack (4v4). That's the squad idea working in the numbers: neither half wins alone.
3. **The first real cycles at 2v2:** Low > Flank > Bracket > Low, Bait > Flank > Pincer > Bait, and Bracket > Stack > Flank > Bracket. Plans now counter each other. At 4v4 the same patterns show but none clears 60% at every step.
4. **Still open:** Low and Rush are weak, and Cap still draws against itself and against Flank.

Full run: `plans 50`, about 4 minutes for 9 plans.

## Round 3: radar gives you away (2026-12-05, not kept)

**The idea:** a radar that's on can be heard by any enemy inside its cone, out to 30 km (twice its 15 km reach), and the team shares what it hears. Low, Flank, the low half of Stack, and Pincer's hammer fly silent, seeing only with eyes, teammates and the ground sweep. They switch on once fighting or within 10 km of where the enemy should be. The player would be on Auto: on, but silent below 1,000 m. The HUD showed enemy radars pointed at you as amber ticks on the scope.

Overall win %, round 2 → round 3:

| Plan | 2v2 | 4v4 |
|---|---|---|
| High | 62% → 68% | 58% → 61% |
| Low | 27% → 27% | 21% → 22% |
| Rush | 25% → 24% | 34% → 31% |
| Bracket | 50% → 57% | 54% → 56% |
| Bait | 66% → 70% | 66% → 68% |
| Stack | 64% → 55% | 60% → 59% |
| Flank | 40% → 28% | 36% → 28% |
| Pincer | 62% → 67% | 62% → 63% |
| Cap | 58% → 55% | 61% → 62% |

1. **It helps the listener, not the hider.** High, the simplest plan, got stronger: it hears everyone who uses radar. Going silent cost the low plans more in sight than it gained them in stealth.
2. **Flank got worse.** Without its own radar it couldn't find a team that waits: 47 of 50 matches against Cap were draws, and it won none of the rest.
3. **Fewer cycles.** None at 2v2 (round 2 had seven); two at 4v4 (High > Stack > Cap > High, Low > Flank > Rush > Low).

**Decision:** not merged. The code was parked on a `radar-rwr-experiment` branch, which is not on GitHub (owner's PC, if anywhere). A version worth trying later: hearing a radar gives only a direction, not a position, and silent jets still get their team's radar picture over the datalink.

## Round 4: loadouts (2026-12-05)

Everything a jet carries is now real weight and drag (a missile 86 kg plus drag on its rail, a flare 1 kg, fuel its own weight), and it gets lighter as it fires and burns. Five loadouts each change one thing from Standard (table in [design.md](design.md)). The first try (Light with 2 missiles and 900 kg, Long range with 2 missiles) made anything with fewer missiles lose: Light won 15 to 24%. So each loadout now changes one thing only.

**Loadout against loadout** (whole team the same, freelance; `loadouts 50`):

| Loadout | 2v2 | 4v4 |
|---|---|---|
| Standard | 58% | 58% |
| Heavy | 55% | 67% |
| Long range | 55% | 54% |
| Light | 34% | 42% |
| Defensive | 50% | 30% |

On their own, loadouts are a dial, not a rock-paper-scissors: no cycles, nothing dominant. Light is short of fuel for bots that love the burner. Defensive's two missiles hurt in bigger fights.

**Loadouts as role tools.** Rush and the flankers take Long range, Bait's bait takes Defensive, and its trap takes Heavy. Plan matrix, everyone on Standard → roles' loadouts (then `NOLOADOUTS=1` gave the first; since the two jets the default is everyone on Standard and `ROLELOADOUTS=1` gives the second):

| Plan | 2v2 | 4v4 |
|---|---|---|
| High | 65% → 65% | 59% → 60% |
| Low | 30% → 20% | 23% → 19% |
| **Rush** | **27% → 43%** | **35% → 47%** |
| Bracket | 52% → 52% | 54% → 55% |
| Bait | 65% → 59% | 64% → 64% |
| Stack | 59% → 58% | 60% → 51% |
| Flank | 41% → 42% | 30% → 32% |
| Pincer | 57% → 55% | 65% → 60% |
| Cap | 56% → 56% | 62% → 63% |

1. **Long range rescued Rush.** It ran dry before; now it beats Low (71%), Flank (60%) and High (59%) at 2v2. Flameouts fell by two thirds.
2. **More cycles at 2v2: four, up from two.** Rush > Flank > Pincer > Rush, Bracket > Stack > Cap > Bracket, Bracket > Flank > Pincer > Bracket, and Bait > Flank > Pincer > Bait. At 4v4: Bracket > Stack > Cap > Bracket.
3. **Tried and dropped:** Heavy for Cap made waiting dominant at 4v4 (79%), because a waiting team burns no fuel and gets the extra missiles for free. A Defensive decoy for Pincer cost it too many missiles. Both are back on Standard.
4. **Still open:** Low is dead (19 to 20%), and Cap still stalls against itself and against Flank. Seven of nine plans now sit between 42% and 65%.

## Round 5: pylons (2026-12-05)

Loadouts are now four pylons filled in mirrored pairs: missiles, countermeasure pods (24 more flares) or jammer pods (own radar reaches further; enemy radar and seekers see less of you). Fuel is the same for everyone. Six loadouts (table in [design.md](design.md)). The Round 4 loadouts are gone.

**Loadout against loadout** (whole team the same; `loadouts 40`, overall win %):

| Loadout | Freelance 2v2 | 4v4 | High 2v2 | 4v4 | Pincer 2v2 | 4v4 | Bait 2v2 | 4v4 |
|---|---|---|---|---|---|---|---|---|
| Missiles x2 | 66% | **79%** | 60% | **77%** | 60% | 71% | 72% | **78%** |
| Missiles + Flares | 61% | 54% | 58% | 66% | 54% | 58% | 54% | 58% |
| Missiles + Jammers | 66% | 70% | 58% | 69% | **70%** | **73%** | **75%** | 63% |
| Flares x2 | 34% | 27% | 42% | 34% | 37% | 28% | 18% | 26% |
| Flares + Jammers | 38% | 35% | 45% | 32% | 34% | 34% | 41% | 38% |
| Jammers x2 | 35% | 35% | 38% | 22% | 47% | 35% | 41% | 34% |

1. **Shots win.** Every loadout without missiles loses (18 to 47%). Bots can't finish with the gun often enough to make up for it.
2. **Flare pods never pay.** Missiles + Flares loses to Missiles x2 everywhere (13 to 50%). Flares already decoy most missiles (hit rate about 13%), so more of them don't save you; fewer shots costs you. With only 12 built-in flares the result was the same, so the built-in count went back to 24.
3. **One jammer pair is worth one missile pair.** Missiles + Jammers is level with Missiles x2: it wins at 2v2 (61 to 65%) and loses a little at 4v4 (40 to 54%), where more missiles fill the sky. It's the best loadout for Pincer and Bait at 2v2. Two pairs is too much weight for too few shots.
4. **No cycle among whole-team loadouts.** As in round 4, the same loadout for everyone is a dial.

**Pylons as role tools.** Jets that go in low (Low, Stack's low half, Flank, Pincer's hammers) take Missiles + Jammers, so radar finds them later. Bait's bait takes Missiles + Flares to survive the drag. Everyone else flies Missiles x2. Plan matrix, round 4 → round 5 (`plans 50`):

| Plan | 2v2 | 4v4 |
|---|---|---|
| High | 65% → 64% | 60% → 52% |
| **Low** | **20% → 40%** | **19% → 35%** |
| Rush | 43% → 28% | 47% → 39% |
| Bracket | 52% → 48% | 55% → 51% |
| Bait | 59% → 52% | 64% → 53% |
| Stack | 58% → 53% | 51% → 56% |
| **Flank** | **42% → 53%** | 32% → 40% |
| Pincer | 55% → 59% | 60% → 58% |
| Cap | 56% → 56% | 63% → 67% |

5. **Jammers revived going low.** Low doubled (it now beats Stack 63% and Flank 60% at 2v2), and Flank went from 42% to 53%. Hiding finally pays, through the loadout.
6. **Eight cycles at 2v2, up from four.** Low > Stack > Cap > Low; Low > Flank > Bracket > Low; Low > Flank > Pincer > Low; Bracket > Stack > Bait > Bracket; Bracket > Stack > Flank > Bracket; Bracket > Stack > Cap > Bracket; Bait > Flank > Pincer > Bait; Stack > Flank > Pincer > Stack. At 4v4 one: Low > Flank > Rush > Low.
7. **Rush lost the most** (28% and 39%): it lived on the extra fuel of Long range, and fuel is no longer a choice. A bait that carried no missiles (Flares + Jammers) cost Bait too much at 2v2 (37%), so the bait carries missiles.
8. **Still open:** Rush needs a new edge. Cap is the strongest 4v4 plan (67%) and still draws against itself and against Flank. 4v4 has few cycles: big teams blur the plans.

**Speed brake removed** (same day). The plan matrix moved a little: at 2v2 every plan now sits between 36% (Rush) and 58% (Flank), with seven cycles; at 4v4 Cap still leads (66%) and Low trails (35%), no cycles. Bots slow down by idling the engine instead.

## Round 6: main merged, late break (2026-12-05)

Two bot changes since round 5: from main, bots leave a turning fight that gives no shot for about 25 s and come back with room; and bots now defend a missile late (break across its nose 1.5 s out, toward a close enemy) instead of beaming it for 9 s, which had made them lose 76% to bots that never defend. Matches are much shorter (2v2 freelance about 110 s), and gun kills outnumber missile kills.

| Plan | 2v2 | 4v4 |
|---|---|---|
| High | 41% | 44% |
| Low | 52% | 41% |
| Rush | 35% | 27% |
| Bracket | 59% | 55% |
| Bait | 47% | 56% |
| Stack | 56% | 53% |
| Flank | 57% | 46% |
| Pincer | 55% | 63% |
| Cap | 49% | 66% |

1. **Tighter and more even at 2v2:** every plan but Rush between 41% and 59%. Four cycles: High > Pincer > Bracket > High; High > Pincer > Cap > High; Low > Flank > Bracket > Low; Rush > Flank > Pincer > Rush.
2. **4v4 has cycles again** (three, from none): High > Low > Bait > High; Low > Bait > Stack > Low; Bracket > Bait > Flank > Bracket.
3. **High fell** (64% to 41% at 2v2): shorter fights spend less of the height it buys.
4. **Still open:** Rush is the weakest plan (35%, 27%), and Cap and Pincer lead at 4v4.

## Round 7: turning-fight tactics (2026-12-06)

Bots now fly lag pursuit, hold the best turn speed, never run out of a stalemate with the enemy's nose on them, and extend with only a gun too (design.md, Bots). Before is `origin/main` the same day, rerun; after is with tactics. Overall win %:

| Plan | 2v2 | 4v4 |
|---|---|---|
| High | 41% → 41% | 49% → 44% |
| Low | 56% → 43% | 43% → 35% |
| **Rush** | **32% → 56%** | **31% → 55%** |
| Bracket | 64% → 56% | 51% → 47% |
| Bait | 48% → 45% | 51% → 51% |
| Stack | 60% → 48% | 55% → 46% |
| Flank | 50% → 56% | 46% → 52% |
| Pincer | 57% → 54% | 59% → 56% |
| Cap | 42% → 53% | 65% → 63% |

How the matches went (each plan's matches summed over the nine plans, so a match counts once per side):

| | 2v2 before → after | 4v4 before → after |
|---|---|---|
| Timeouts | 781 → 422 | 1,138 → 353 |
| Flameouts | 513 → 0 | 1,572 → 0 |
| Crashes | 70 → 4 | 156 → 28 |

1. **Fights finish.** Flameouts are gone and timeouts more than halved: jets out of missiles, or with only a gun, used to circle until their tanks ran dry. What timeouts remain are mostly Flank and Cap never meeting.
2. **Tighter.** At 2v2 every plan sits between 41% and 56% (before, 32% to 64%); at 4v4 between 35% and 63%.
3. **Rush revived** (32% → 56%, 31% → 55%): it arrives first with missiles and fuel, and long fights no longer drain it.
4. **Cycles:** at 2v2 two (Low > Pincer > Bracket > Low, Low > Pincer > Bait > Low), from none; at 4v4 one (Bait > Flank > Cap > Bait), as before (then High > Pincer > Bait > High).
5. **Still open:** Low is the weakest plan again (43%, 35%), Cap leads at 4v4, and Cap and Flank still draw against themselves.

## Round 8: bots aim ahead of the lead (2026-12-06)

Tactics bots now point the nose where the lead is moving to, pull the full g, and don't call a fight a stalemate while either gun is nearly on; the terrain safety pulls out of steep dives through the canopy (design.md, Bots; #34). Before is round 7's after (the same code on `origin/main`). Overall win %:

| Plan | 2v2 | 4v4 |
|---|---|---|
| High | 41% → 43% | 44% → 50% |
| Low | 43% → 39% | 35% → 31% |
| Rush | 56% → 60% | 55% → 55% |
| Bracket | 56% → 55% | 47% → 47% |
| **Bait** | **45% → 38%** | 51% → 53% |
| Stack | 48% → 51% | 46% → 49% |
| Flank | 56% → 53% | 52% → 48% |
| Pincer | 54% → 53% | 56% → 52% |
| **Cap** | **53% → 60%** | 63% → 66% |

| | 2v2 before → after | 4v4 before → after |
|---|---|---|
| Timeouts | 422 → 358 | 353 → 179 |
| Flameouts | 0 → 4 | 0 → 2 |
| Crashes | 4 → 4 | 28 → 0 |

1. **Fights finish faster.** Timeouts fell again, by half at 4v4, and the 4v4 crashes are gone. What timeouts remain are still mostly Flank and Cap never meeting (Flank v Flank and Cap v Cap draw all 50 at 2v2).
2. **Spread a little wider:** 38% to 60% at 2v2 (was 43% to 56%), 31% to 66% at 4v4 (was 35% to 63%). Bait lost most at 2v2; Cap gained most.
3. **Cycles:** at 2v2 none (was two; with a cell good to ±7 points, a cycle needing three 60% steps comes and goes); at 4v4 one, High > Pincer > Rush > High (was Bait > Flank > Cap > Bait).
4. **Still open:** Low is the weakest plan (39%, 31%), Cap leads at both sizes, and Cap and Flank still draw against themselves.

## Round 9: bots jink out of a head-on gun pass (2026-12-07)

Tactics bots now pull out of the line of fire when they meet an enemy nose to nose with its gun on them, instead of holding still for their own shot (design.md, Bots; #33). Before is `origin/main` the same day, rerun (it differs from round 8's after by the changes merged since). Overall win %:

| Plan | 2v2 | 4v4 |
|---|---|---|
| High | 40% → 50% | 44% → 50% |
| Low | 44% → 45% | 35% → 41% |
| Rush | 59% → 52% | 57% → 58% |
| Bracket | 56% → 50% | 55% → 47% |
| **Bait** | **38% → 54%** | 51% → 58% |
| **Stack** | **49% → 39%** | 48% → 43% |
| Flank | 53% → 55% | 50% → 54% |
| Pincer | 53% → 50% | 49% → 44% |
| Cap | 60% → 58% | 62% → 55% |

| | 2v2 before → after | 4v4 before → after |
|---|---|---|
| Timeouts | 370 → 323 | 177 → 186 |
| Flameouts | 0 → 0 | 0 → 4 |
| Crashes (all fuelled) | 0 → 2 | 4 → 0 |
| Gun / missile kills | 6,696 / 3,108 → 4,450 / 4,010 | 14,096 / 7,618 → 11,359 / 8,471 |

1. **Tighter.** 39% to 58% at 2v2 (was 38% to 60%), 41% to 58% at 4v4 (was 35% to 62%). Bait gained most and Stack lost most; Cap no longer leads at 4v4.
2. **Fewer gun kills, more missiles**, as in 1v1, where most gun kills had been head-on passes.
3. **Cycles:** one at each size: Low > Pincer > Bracket > Low at 2v2 (was that and two through Flank), High > Flank > Cap > High at 4v4 (was High > Pincer > Bracket > High).
4. **Still open:** Stack is now the weakest plan at 2v2 and Low at 4v4, and Cap and Flank still draw against themselves.

## Round 10: gun rounds hit the jet's shape (2026-12-07)

A gun round now has to pass through an ellipsoid of the jet's length, span and height (15 × 11.5 × 3 m), turned with the jet, instead of within 6 m of its centre, and does 25 damage instead of 12 (four hits kill instead of nine; design.md, Gun; #55). Before is `origin/main` the same day (round 9's after, with the jink), rerun. Overall win %:

| Plan | 2v2 | 4v4 |
|---|---|---|
| High | 50% → 49% | 50% → 53% |
| Low | 45% → 48% | 41% → 40% |
| Rush | 52% → 53% | 58% → 59% |
| Bracket | 50% → 49% | 47% → 48% |
| Bait | 54% → 54% | 58% → 56% |
| Stack | 39% → 39% | 43% → 43% |
| Flank | 55% → 59% | 54% → 57% |
| Pincer | 50% → 47% | 44% → 42% |
| Cap | 58% → 56% | 55% → 53% |

| | 2v2 before → after | 4v4 before → after |
|---|---|---|
| Timeouts | 323 → 312 | 186 → 173 |
| Flameouts | 0 → 2 | 4 → 2 |
| Crashes (all fuelled) | 2 → 2 | 0 → 0 |
| Gun / missile kills | 4,450 / 4,010 → 5,191 / 3,444 | 11,359 / 8,471 → 13,025 / 7,343 |

Crashes count each plan in the match, so 2 is one match: Bracket v Stack before, Bait v Flank after.

1. **Nothing broke.** Every plan moved by 4 points or less (a cell is good to about ±7), and fights got shorter (2v2 Rush 120 s → 110 s, 4v4 Stack 155 s → 137 s).
2. **The gun takes back kills from missiles**, as in the team sizes: four hits kill, so a pass that connects ends the fight.
3. **Cycles:** five at 2v2 (High > Flank > Stack > High, High > Pincer > Stack > High, Low > Stack > Cap > Low, Low > Pincer > Bracket > Low, Bracket > Stack > Cap > Bracket), was one; four at 4v4 (High > Pincer > Rush > High, Rush > Cap > Pincer > Rush, Bracket > Flank > Pincer > Bracket, Bracket > Flank > Cap > Bracket), was one. The spread is the same (39% to 59% at 2v2, 40% to 59% at 4v4); with cells good to ±7 points, a cycle of three 60% steps comes and goes, so read this as more cells near 60%, not a new rock-paper-scissors.
4. **Still open:** Stack is the weakest plan at 2v2 and Low at 4v4, Flank and Cap draw against themselves, and Flank and Cap time out most (a third of their matches at 2v2).
## Round 11: bots point at a re-merge (2026-12-07)

Tactics bots now point at the other jet when its nose comes round to them in a fight, instead of dropping the nose for speed, and keep their full pull when slow while they have height (design.md, Bots; #54). Before is round 10's after (`origin/main` with the gun's shape, #55); after was rerun on the two together when #54 merged. Overall win %:

| Plan | 2v2 | 4v4 |
|---|---|---|
| High | 49% → 46% | 53% → 50% |
| Low | 48% → 48% | 40% → 41% |
| Rush | 53% → 50% | 59% → 57% |
| Bracket | 49% → 54% | 48% → 50% |
| Bait | 54% → 52% | 56% → 57% |
| Stack | 39% → 39% | 43% → 42% |
| Flank | 59% → 60% | 57% → 54% |
| Pincer | 47% → 49% | 42% → 43% |
| Cap | 56% → 55% | 53% → 57% |

| | 2v2 before → after | 4v4 before → after |
|---|---|---|
| Timeouts | 312 → 312 | 173 → 152 |
| Flameouts | 2 → 0 | 2 → 2 |
| Crashes (all fuelled) | 2 → 0 | 0 → 3 |
| Gun / missile kills | 5,191 / 3,444 → 5,250 / 3,470 | 13,025 / 7,343 → 12,952 / 7,449 |

(Counted as round 9 did: the per-plan rows summed, so a match between two different plans counts twice. The 4v4 crashes are two matches, Bracket v Pincer and the Flank mirror; before, one match at 2v2, Bait v Flank. Measured with the 6 m sphere, before #55 merged, the same change gave two at 4v4 too, Rush v Cap and the Bracket mirror: low-fuel jets mushing into the ground at the stall in a pull-up, the same failure as round 9's two at 2v2 (#60).)

1. **Within noise.** Every plan moved 5 points or less, inside a cell's ±7; every bot in a team match got the same change, so the plans' relative strength barely shifted. The spread: 39% to 60% at 2v2 (was 39% to 59%), 41% to 57% at 4v4 (was 40% to 59%).
2. **Cycles:** six at 2v2 (High > Pincer > Rush > High, High > Pincer > Bracket > High, High > Pincer > Stack > High, Low > Pincer > Rush > Low, Low > Pincer > Bracket > Low, Bracket > Flank > Pincer > Bracket), was five; one at 4v4 (Bracket > Flank > Pincer > Bracket), was four. With cells good to ±7 points, cycles still come and go.
3. **Still open:** Stack trails at 2v2 (39%) and Low at 4v4 (41%); Cap and Flank still draw against themselves.


## Round 12: no fuelled jet into the hills (2026-12-07, #60)

The autopilot's terrain safety now counts the dive a jet is curving into and the slope on the side its pull-out goes, lets no dive get steeper near the floor, and unloads a jet that is slow and low (design.md, Bots; #60). Before is round 11's after (`origin/main`, 9ad4f76), rerun with the same arguments. Overall win %:

| Plan | 2v2 | 4v4 |
|---|---|---|
| High | 46% → 47% | 50% → 50% |
| Low | 48% → 48% | 41% → 40% |
| Rush | 50% → 51% | 57% → 58% |
| Bracket | 54% → 53% | 50% → 48% |
| Bait | 52% → 52% | 57% → 58% |
| Stack | 39% → 38% | 42% → 42% |
| Flank | 60% → 61% | 54% → 56% |
| Pincer | 49% → 50% | 43% → 44% |
| Cap | 55% → 54% | 57% → 55% |

| | 2v2 before → after | 4v4 before → after |
|---|---|---|
| Timeouts | 312 → 324 | 152 → 154 |
| Flameouts | 0 → 2 | 2 → 0 |
| Crashes (all fuelled) | 0 → 0 | 3 → 0 |
| Gun / missile kills | 5,250 / 3,470 → 5,189 / 3,454 | 12,952 / 7,449 → 13,013 / 7,396 |

(Counted as round 9 did. The three 4v4 crashes before were two matches, Bracket v Pincer seed 34 and the Flank mirror seed 31; `CRASHES=1` now lists each plan-matrix crash under its pairing with its seed.)

1. **No crashes.** Neither size has a crash of any kind; the standard harness (`-- 100`) has no fuelled crash either (the turning fights from a neutral pass keep six empty-tank ones, as on `origin/main`).
2. **Within noise** otherwise: every plan moved 2 points or less except Flank at 4v4 (+2) and Cap (−2), inside a cell's ±7.
3. **Cycles:** five at 2v2 (High > Flank > Rush > High, High > Flank > Stack > High, High > Pincer > Rush > High, High > Pincer > Bracket > High, High > Pincer > Stack > High), was six; one at 4v4 (High > Flank > Cap > High), was one (Bracket > Flank > Pincer > Bracket). They still come and go.

## Round 13: the jink starts before the other gun reaches (2026-12-07, #69)

Tactics bots now jink from 1,800 m (was 1,200 m), before a head-on gun reaches at 1,100 m, and at the other jet's lead within 3° of its nose (was 2°) (design.md, Bots; #69). Before is round 12's after (`origin/main`, 4d42421), rerun with the same arguments (`plans 50`). Overall win %:

| Plan | 2v2 | 4v4 |
|---|---|---|
| High | 47% → 44% | 50% → 55% |
| Low | 48% → 48% | 40% → 41% |
| Rush | 51% → 47% | 58% → 55% |
| Bracket | 53% → 41% | 48% → 40% |
| Bait | 52% → 59% | 58% → 60% |
| Stack | 38% → 49% | 42% → 42% |
| Flank | 61% → 57% | 56% → 53% |
| Pincer | 50% → 49% | 44% → 50% |
| Cap | 54% → 58% | 55% → 55% |

| | 2v2 before → after | 4v4 before → after |
|---|---|---|
| Timeouts | 324 → 330 | 154 → 142 |
| Flameouts | 2 → 2 | 0 → 0 |
| Crashes | 0 → 0 | 0 → 0 |
| Gun / missile kills | 5,189 / 3,454 → 4,811 / 3,651 | 13,013 / 7,396 → 12,619 / 7,592 |

1. **No crashes** at either size; a few hundred kills move from the gun to missiles, as more head-on passes end with both jets alive.
2. **Bracket falls** 12 points at 2v2 and 8 at 4v4, the most of any plan, and is now the weakest at both sizes; its two pairs meet the enemy nose to nose from two sides, and those passes now kill less. **Stack rises** 11 points at 2v2 (38% → 49%), no longer the weakest there, and **Bait** gains 7 at 2v2: it fights the enemy on the drag, at the team's guns, rather than at the merge. Every other move is inside a cell's ±7.
3. **Cycles:** five at 2v2 (High > Flank > Stack > High, High > Pincer > Rush > High, High > Pincer > Cap > High, Low > Bait > Bracket > Low, Low > Stack > Cap > Low), was five with three different; one at 4v4 (High > Flank > Cap > High), unchanged. Every plan sits between 41% and 59% at 2v2 and 40% and 60% at 4v4.

## Round 14: a radar heard as a bearing, silent roles on the datalink (2026-12-08, #67, not kept)

Round 3's version, the way its decision said to try it next (design calls in [decisions.md](decisions.md)). Behind one switch, `SimConfig.RadarWarning` (F1 General page, "Radar warning, silent roles"), off by default:

- **Hearing is a bearing.** A jet inside an enemy radar's cone (±45°) and within 30 km (`RadarWarningRange`, twice the radar's reach) hears it as a flat direction: no range, no height, no track (`Aircraft.Heard`). It is never a contact, never shared with the team, so two bearings are never put together into a position.
- **A bearing is only a way to face.** A bot that sees nobody turns its nose to the heard radar nearest its nose, holding its role's height, so its own radar looks that way; it never flies to a point or shoots from a bearing. Silent and flanking roles keep their route.
- **Silent roles.** Low, Stack's low half, Flank and Pincer's hammer fly with their radar off (eyes and the team's datalink only) until they are within 10 km (`SilentUntil`) of where the enemy should be (a contact, else the freshest sweep blip, else their side's start). A silent jet is not heard and its radar sees nothing, but it still gets every contact its team's radars see.

Off, the harness is unchanged (`-- 20 --json` against `origin/main` 15e67ba: no differences; `plans 50` off equals main and round 13's after). Before is `origin/main`, after is the same build with the switch on (`plans 50` with a tuning file setting it). Overall win %:

| Plan | 2v2 off → on | 4v4 off → on |
|---|---|---|
| High | 44% → 50% | 55% → 57% |
| Low | 48% → 46% | 41% → 39% |
| Rush | 47% → 52% | 55% → 54% |
| Bracket | 41% → 46% | 40% → 51% |
| Bait | 59% → 57% | 60% → 58% |
| Stack | 49% → 52% | 42% → 40% |
| Flank | 57% → 56% | 53% → 45% |
| Pincer | 49% → 43% | 50% → 48% |
| Cap | 58% → 49% | 55% → 59% |

| | 2v2 off → on | 4v4 off → on |
|---|---|---|
| Timeouts | 330 → 294 | 142 → 82 |
| Flameouts | 2 → 4 | 0 → 2 |
| Crashes | 0 → 2 | 0 → 0 |
| Gun / missile kills | 4,811 / 3,651 → 5,012 / 3,501 | 12,619 / 7,592 → 12,875 / 7,507 |

(Counted as round 9 did: the per-plan rows summed, so a match between two different plans counts twice. The 2v2 crash is one match, Low v Stack seed 13: a fuelled jet (18% left) at 37 m/s, nose 46° up with full back stick, mushing into the ground, the stall failure #60 fixed elsewhere; the switch only changed which fight got there. `CRASHES=1` rerun gave the same JSON.)

1. **The hiders still don't gain.** Of the four plans with silent roles, only Stack rose at 2v2 (+3, noise); Pincer fell 6 at 2v2 and Flank 8 at 4v4. Going dark still costs a low jet more sight than it buys in surprise, even with its team's picture: at 600 m its own radar was its best look at a high enemy, and the bearing it denies the enemy was worth little, since a bearing only turns a nose.
2. **The listeners gain, High most at 2v2** (+6, with Rush and Bracket +5); Bracket +11 at 4v4. Facing a heard radar brings the enemy into one's own cone sooner, which helps plans that radiate and wait for nothing. Cap loses 9 at 2v2: facing a bearing pulls nobody off its orbit, but its enemies now find it sooner.
3. **Fewer stalls.** Timeouts fall by a tenth at 2v2 and by two fifths at 4v4 (Flank's draws against Cap and against itself: 50 → 47 and 50 → 41 at 2v2, 13 → 0 and 11 → 5 at 4v4), because a radar a jet hears turns it toward the fight.
4. **Cycles:** six at 2v2 (High > Low > Stack > High, High > Pincer > Bracket > High, Low > Stack > Cap > Low, Low > Pincer > Cap > Low, Bracket > Stack > Pincer > Bracket, Bracket > Stack > Cap > Bracket), was five; none at 4v4, was one (High > Flank > Cap > High). The spread: 43% to 57% at 2v2 (was 41% to 59%), 39% to 59% at 4v4 (was 40% to 60%).

**Answer: off.** One more cycle at 2v2 and no plan under 39% pass part of the vision's test, but High is the plan that gains most at 2v2, 4v4 loses its only cycle, and the plans meant to gain from silence lose. The switch stays in the code, off, for the next information experiment to build on (terrain masking, or silence with a cost to the listener's own radar). What was learnt: a bearing-only warning mostly speeds up finding each other (fewer stalls), and silence is not worth its sight to a 600 m jet while the enemy's radar only sees it inside 5 km anyway.

## Round 15: slow jets turn for lower ground (2026-12-08, #96)

#96 changed `Autopilot.ApplySafety` and `Autopilot.Steer` for every bot (#71): a slow jet among hills turns toward lower ground instead of zooming up a slope, and the roll keeps going one way while inverted (design.md, Bots). It merged on a `-- 20` run alone. Before is #96's parent (8434e30), after is `origin/main` (4fdf5f3; every commit since #96 is netcode or logging), each run with `CRASHES=1 ... -- plans 50` and `-- 100`. The before reproduces round 13's after and round 14's off column exactly (every overall %, the totals below and the cycles), and `-- 100`'s before reproduces the tables in design.md.

**Crashes of the shipped jet** (fuelled / empty tank):

| | before | after |
|---|---|---|
| `plans 50`, 2v2 | 0 / 0 | 0 / 1 |
| `plans 50`, 4v4 | 0 / 0 | 0 / 0 |
| `-- 100`, team sizes (1v1, 2v2, 4v4) | 0 / 0 | 0 / 0 |
| `-- 100`, style matrix | 0 / 1 | 0 / 1 |
| `-- 100`, turning fights | 0 / 9 | 0 / 7 |

**No fuelled crash** in either mode, before or after. The one new empty-tank crash is Rush v Stack at 2v2, seed 15, at 472 s of the 480 s backstop with the tank dry (the clock, not a bot bug); the turning fights' empty-tank crashes are the classic mirror's six, as before, plus one in Tactics v Classic (was one in Guns-only v Classic and two in the guns-only mirror).

Overall win %:

| Plan | 2v2 | 4v4 |
|---|---|---|
| High | 44% → 43% | 55% → 51% |
| Low | 48% → 44% | 41% → 44% |
| Rush | 47% → 48% | 55% → 55% |
| Bracket | 41% → 48% | 40% → 44% |
| Bait | 59% → 57% | 60% → 60% |
| Stack | 49% → 50% | 42% → 42% |
| Flank | 57% → 60% | 53% → 53% |
| Pincer | 49% → 48% | 50% → 45% |
| Cap | 58% → 55% | 55% → 56% |

| | 2v2 before → after | 4v4 before → after |
|---|---|---|
| Timeouts | 330 → 324 | 142 → 159 |
| Flameouts | 2 → 4 | 0 → 0 |
| Crashes | 0 → 2 | 0 → 0 |
| Gun / missile kills | 4,811 / 3,651 → 4,906 / 3,577 | 12,619 / 7,592 → 12,695 / 7,471 |

(Counted as round 9 did: the per-plan rows summed, so the one 2v2 crash, a match between two different plans, counts twice.)

1. **No fuelled crashes**, so "no fuelled crashes" in GOALS.md holds for the bots that fly every empty seat and every dropped friend's jet online.
2. **Within noise.** No plan moved beyond a cell's ±7: Bracket +7 at 2v2 is the largest, then Pincer −5 at 4v4, High −4 at 4v4 and Low −4 at 2v2 (+3 at 4v4). At both sizes about a hundred kills move from missiles to the gun, and 4v4 has 17 more timeouts (Flank's 46 → 58, Cap's 78 → 82).
3. **Cycles:** seven at 2v2 (High > Pincer > Cap > High, Low > Stack > Cap > Low, Low > Pincer > Rush > Low, Low > Pincer > Bracket > Low, Low > Pincer > Cap > Low, Rush > Stack > Bait > Rush, Rush > Stack > Pincer > Rush), was five, of which two stay; one at 4v4 (High > Flank > Cap > High), unchanged. With every cell within noise, these still come and go with the seeds. The spread: 43% to 60% at 2v2 (was 41% to 59%), 42% to 60% at 4v4 (was 40% to 60%).

## Round 16: rear-aspect seekers, mid-airs, bots aim to miss (2026-12-08, #104)

Seekers no longer lock a nose, two jets that touch both die, and every bot pulls off a collision course (design.md, Weapons and Bots; decisions.md). Before is `origin/main` 4fdf5f3, after the branch, both `plans 50`. Overall win %:

| Plan | 2v2 before → after | 4v4 before → after |
|---|---|---|
| High | 43% → 51% | 51% → 56% |
| Low | 44% → 42% | 44% → 41% |
| Rush | 48% → 47% | 55% → 49% |
| Bracket | 48% → 52% | 44% → 49% |
| Bait | 57% → 58% | 60% → 59% |
| Stack | 50% → 45% | 42% → 44% |
| Flank | 60% → 56% | 53% → 56% |
| Pincer | 48% → 46% | 45% → 43% |
| Cap | 55% → 54% | 56% → 54% |

Counter cycles (each step won 60%+): 2v2 7 → 11, 4v4 1 → 2 (High > Flank > Cap > High, and new, Low > Stack > Bracket > Low). Every plan stays between 41% and 59%. Bracket, the weakest plan at both sizes since round 13, gains 4 to 5 points; High gains most. Pk rises at every plan (9 to 14% → 12 to 19%) on fewer shots. Timeouts stay with Flank and Cap as before (43 and 78 after, 58 and 82 before).

## Round 17: over-pulling bleeds speed (2026-12-10, #116)

The wing loses its suction past 12° of alpha and the burner its thrust slow (design.md, The flight sim; decisions.md); bots still pull to the limit. Before is `origin/main` ef12c16, after the branch, both `plans 50`. Overall win %:

| Plan | 2v2 before → after | 4v4 before → after |
|---|---|---|
| High | 49% → 50% | 60% → 63% |
| Low | 46% → 41% | 48% → 41% |
| Rush | 48% → 46% | 46% → 53% |
| Bracket | 51% → 53% | 51% → 52% |
| Bait | 59% → 60% | 61% → 60% |
| Stack | 49% → 46% | 49% → 45% |
| Flank | 55% → 53% | 49% → 43% |
| Pincer | 43% → 48% | 43% → 40% |
| Cap | 50% → 54% | 42% → 53% |

Counter cycles (each step won 60%+): 2v2 3 → 4 (all different: High > Bracket > Cap > High, High > Pincer > Cap > High, Rush > Bracket > Stack > Rush, Rush > Bracket > Cap > Rush), 4v4 2 → 1 (Bracket > Flank > Stack > Bracket stays). Every plan stays between 40% and 63%; Low loses 5 to 7 points at both sizes and Cap gains 4 to 11. Timeouts stay with Flank and Cap (2v2 86 and 113, 4v4 26 and 70; 81, 111, 29, 66 before). The cycles come and go within noise, as in rounds 15 and 16: the change is to the turning fight, and the plans are decided before it.

## Round 18: which loadouts earn a place (2026-12-12, #163)

*Loadouts, the `loadouts` mode and `ROLELOADOUTS` were removed on 2026-12-23 ([decisions.md](decisions.md)). To run these again, check out a commit before that.*

The owner (GOALS.md item 5): today's missiles, flares and jammer pods "give no real advantage one way or another"; keep only the options that serve a strategy. Round 5 measured them before thirteen rounds of sim and bot changes, so this measures them again on `main` (4598e36, the single fighter with four missiles, before the jet became the pre-match choice; plus a per-plan `NOLOADOUTS`, today `ROLELOADOUTS=<plan>`), each run with `--json`. Wall-clock, on a 2-core cloud container: `loadouts 100 2,4` 352 s, `loadouts 50 1` 33 s, each `plans 200 2,4` 1,898 to 2,076 s (six runs).

**The rule, fixed before the runs** (decisions.md). Missiles x2 stays: it is the baseline. A loadout a plan role carries stays if, for at least one plan carrying it, the plan's overall share with it minus its share without it (then `NOLOADOUTS=<plan>`; today `ROLELOADOUTS=1` against `ROLELOADOUTS=` every other plan: same seeds, every cell without that plan bit for bit the same) is at least +5 points at 2v2 or 4v4, and not below -2 at the other size. A loadout no role carries stays only if it beats Missiles x2 head-to-head by 55% or more at both 2v2 and 4v4.

**Loadout against loadout**, whole team the same, freelance (`loadouts 100 2,4`, `loadouts 50 1`): overall win %, and head-to-head against Missiles x2.

| Loadout | 1v1 | 2v2 | 4v4 | v Missiles x2: 1v1 / 2v2 / 4v4 |
|---|---|---|---|---|
| Missiles x2 | 63% | 62% | **66%** | |
| Missiles + Flares | **65%** | 61% | 60% | 60% / 55% / 37% |
| Missiles + Jammers | 56% | **63%** | 60% | 46% / 53% / 45% |
| Flares x2 | 45% | 39% | 35% | 32% / 27% / 24% |
| Flares + Jammers | 35% | 38% | 41% | 27% / 25% / 33% |
| Jammers x2 | 35% | 38% | 38% | 18% / 32% / 31% |

**What a role's loadout is worth to its plan** (`plans 200 2,4`): the plan's overall share with its roles' loadouts, then without it, over 1,600 matches a size.

| Plan (role: loadout) | 2v2 with → without | gain | 4v4 with → without | gain | stays? |
|---|---|---|---|---|---|
| Low (all: Missiles + Jammers) | 43.3% → 48.1% | **-4.8** | 40.9% → 42.8% | -1.9 | no |
| Stack (low half: Missiles + Jammers) | 46.9% → 50.9% | **-4.0** | 43.5% → 43.3% | +0.2 | no |
| Flank (all: Missiles + Jammers) | 50.8% → 50.1% | +0.7 | 49.9% → 47.8% | +2.0 | no |
| Pincer (hammers: Missiles + Jammers) | 48.4% → 46.4% | +2.0 | 43.8% → 39.3% | +4.4 | no |
| Bait (bait: Missiles + Flares) | 58.6% → 63.4% | **-4.8** | 58.9% → 63.3% | **-4.4** | no |

**Plan matrix**, `plans 200`, with the role loadouts (the base run of the table above), row's win % of decided matches. 2v2:

| | High | Low | Rush | Bracket | Bait | Stack | Flank | Pincer | Cap | overall |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| High | · | 56 | 38 | 44 | 41 | 44 | 55 | 75 | 27 | **47%** |
| Low | 44 | · | 35 | 33 | 49 | 59 | 43 | 55 | 28 | **43%** |
| Rush | 62 | 65 | · | 61 | 24 | 59 | 47 | 44 | 45 | **51%** |
| Bracket | 56 | 68 | 39 | · | 55 | 61 | 67 | 22 | 74 | **55%** |
| Bait | 60 | 51 | 76 | 45 | · | 35 | 49 | 81 | 72 | **59%** |
| Stack | 56 | 41 | 41 | 40 | 66 | · | 24 | 49 | 59 | **47%** |
| Flank | 45 | 57 | 53 | 33 | 51 | 76 | · | 44 | 13 | **51%** |
| Pincer | 25 | 45 | 56 | 78 | 19 | 51 | 56 | · | 59 | **48%** |
| Cap | 74 | 72 | 55 | 27 | 28 | 41 | 87 | 41 | · | **49%** |

4v4:

| | High | Low | Rush | Bracket | Bait | Stack | Flank | Pincer | Cap | overall |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| High | · | 74 | 43 | 48 | 44 | 68 | 56 | 86 | 45 | **58%** |
| Low | 26 | · | 34 | 38 | 47 | 58 | 29 | 47 | 49 | **41%** |
| Rush | 58 | 67 | · | 61 | 30 | 36 | 44 | 49 | 50 | **49%** |
| Bracket | 53 | 63 | 39 | · | 51 | 53 | 56 | 38 | 52 | **50%** |
| Bait | 56 | 53 | 71 | 50 | · | 65 | 62 | 63 | 52 | **59%** |
| Stack | 32 | 42 | 64 | 47 | 36 | · | 38 | 54 | 37 | **44%** |
| Flank | 44 | 72 | 56 | 45 | 38 | 62 | · | 49 | 32 | **50%** |
| Pincer | 14 | 53 | 52 | 63 | 37 | 47 | 51 | · | 35 | **44%** |
| Cap | 56 | 51 | 50 | 48 | 48 | 64 | 68 | 65 | · | **56%** |

No counter cycle at 60%+ at either size; every plan sits between 41% and 59%.

1. **Only Missiles x2 earns a place.** The three loadouts without missiles lose to it head-to-head at every size (18 to 33%), as in round 5. No role loadout clears the bar for any plan that carries it: jammers are worth at most +4.4 (Pincer at 4v4, just short) and cost Low and Stack 4 to 5 points at 2v2; the bait's flare pods cost Bait 4 to 5 points at both sizes. This backs the owner's call the same day to hide the picker and leave plan roles without pods (decisions.md).
2. **What moved since round 5.** Then, jammers doubled Low (20% → 40% at 2v2) and lifted Flank 42% → 53%; now Low does better without them. Since then bots break late instead of beaming a missile, seekers lock only the rear aspect (#104), gun kills outnumber missile kills, and over-pulling bleeds speed (#116). Hiding heat and radar return is worth less when missiles kill less, and the pods' 220 kg and drag cost every turn. That is the likely reason; it was not measured on its own. Freelance, the shape is round 5's: missiles win, and two pairs of anything else lose.
3. **The matrix without role loadouts** (`plans 50`, role loadouts on against off, the same seeds; the owner's change measured the same), overall win %. 2v2: High 47 → 43, Low 41 → 44, Rush 50 → 49, Bracket 55 → 50, Bait 62 → 64, Stack 47 → 57, Flank 53 → 48, Pincer 49 → 49, Cap 46 → 45. 4v4: High 58 → 56, Low 39 → 45, Rush 52 → 49, Bracket 52 → 48, Bait 61 → 62, Stack 43 → 47, Flank 48 → 47, Pincer 45 → 41, Cap 52 → 55. Cycles at 2v2 4 → 3 (Rush > Bracket > Cap > Rush stays; Rush > Flank > Cap > Rush and Bracket > Stack > Pincer > Bracket are new), at 4v4 none either way. A 50-match cell is good to about ±7, so most of this is noise; Low and Stack going up matches the paired 200-match runs above.
4. **The pre-game choice is the jet now** (the rate jet and the radius jet, decisions.md). Pods could come back as #160 (a sensor package) or with a change that makes hiding pay; `ROLELOADOUTS` measures them.
## Round 19: the SAM ring (2026-12-12, #113)

The arena edge closes from 35 km to 4 km between 60 s and 330 s; 15 s outside it and the SAMs kill (design.md, The match; decisions.md). No plan changed. Before is `origin/main` 7371f15, after the branch, both `plans 50`. Overall win %:

| Plan | 2v2 before → after | 4v4 before → after |
|---|---|---|
| High | 43% → 44% | 56% → 55% |
| Low | 44% → 45% | 45% → 45% |
| Rush | 49% → 49% | 49% → 49% |
| Bracket | 50% → 51% | 48% → 48% |
| Bait | 64% → 64% | 62% → 62% |
| Stack | 57% → 57% | 47% → 47% |
| Flank | 48% → 45% | 47% → 51% |
| Pincer | 49% → 50% | 41% → 40% |
| Cap | 45% → 46% | 55% → 52% |

The stall is gone. Draws at 2v2: Cap v Cap 50 → 1, Flank v Cap 24 → 3, Pincer v Cap 13 → 2, Flank v Flank 2 → 1; at 4v4 Cap v Cap 50 → 0. Timeouts over all pairings 106 → 8 (2v2) and 69 → 4 (4v4). No jet was killed by the ring in either size, and fuelled crashes stay at 0 (empty-tank crashes 1 → 2 at each size). The ring decides how late matches end, not who wins: of the decided matches, every one was still running when the ring started (the first merge is at about 65 s) and 27% (2v2) and 28% (4v4) when it reached 23 km at 165 s, the widest point of Flank's and Pincer's low leg. Two Cap teams now meet at about 310 s with the ring near 6 km and are decided by 350 to 480 s.

Cells that moved more than the ±7 points of noise: Flank v Cap 65% → 47% (2v2) and 24% → 43% (4v4), and Cap v Cap, which had no decided match; High v Flank 53% → 70% (2v2) and 74% → 67% (4v4): Flank's long way round now ends inside a closing ring. One cell between other plans moved: High v Low at 2v2, 48% → 40% (8 points); it is the slowest pairing without Flank or Cap (260 s), 82% of its decided matches are still running at 165 s, so the ring brings its two line-abreast teams together, and Low's 600 m line gains from fighting in it. Counter cycles (each step won 60%+): 2v2 3 → 4 (High > Flank > Low > High and High > Pincer > Cap > High are new, Rush > Flank > Cap > Rush is gone; Rush > Bracket > Cap > Rush and Bracket > Stack > Pincer > Bracket stay), 4v4 none either way.

Rerun after `main` took mid-airs on the hull (#156, d01ebac before, the merged branch after, `plans 50`): Cap v Cap draws 50 → 1 (2v2) and 50 → 0 (4v4), Flank v Cap 24 → 4 and 0 → 2, timeouts 108 → 9 and 68 → 3, no jet killed by the ring and no fuelled crash at either size; the same cells moved by more than 7 points (High v Low 2v2 48% → 40%, High v Flank, Flank v Cap, Cap v Cap).

Ring defaults tried (start, end, final radius; 20 matches each of Cap v Cap, Flank v Flank and Flank v Cap at 2v2, draws): 60/330/4 km 0, 2, 2; 0/300/4 km 0, 1, 0; 30/300/5 km 0, 0, 0; 90/320/4 km 0, 1, 1; 120/320/4 km 1, 1, 1. All end the stall; 60/330/4 km was kept as the slowest close inside the bounds (115 m/s, about half of cruise), so a player has the most time to read it.

## Round 20: fuel burn follows the air (2026-12-13, #114)

Fuel flow is rated at the 4,000 m spawn height and lapses with air density like thrust (design.md, The match; decisions.md). Nothing was retuned. Before is `origin/main` bc83623, after the branch, both `plans 50`. Overall win %:

| Plan | 2v2 before → after | 4v4 before → after |
|---|---|---|
| High | 45% → 45% | 55% → 52% |
| Low | 45% → 48% | 46% → 41% |
| Rush | 48% → 52% | 49% → 49% |
| Bracket | 50% → 51% | 48% → 52% |
| Bait | 62% → 56% | 61% → 63% |
| Stack | 56% → 58% | 47% → 44% |
| Flank | 46% → 46% | 50% → 51% |
| Pincer | 50% → 50% | 43% → 41% |
| Cap | 47% → 44% | 53% → 58% |

Two plans moved more than 5 points: Low at 4v4 (46% → 41%), a plan that fights low where the burn is now dearer, and Bait at 2v2 (62% → 56%). The issue's rule was to record a low plan that moves, not to retune it. Single 50-match cells are noisy: mirror matches, which are 50% by construction, moved by up to 20 points (Bracket v Bracket at 4v4, 44% → 64%), so only the overall columns are read here. Match length and fuel left over all pairings barely moved: 154 → 154 s and 77.1% → 76.6% at 2v2, 160 → 158 s and 78.3% → 78.1% at 4v4. Low's own matches leave 1 to 2 points less fuel (81.6% → 79.7% at 2v2, 82.8% → 81.6% at 4v4). Empty-tank crashes 2 → 4 and flameouts 4 → 8 (2v2), 2 → 10 (4v4), all in matches that run long. Counter cycles (each step won 60%+): 2v2 4 → 6, 4v4 1 → 3 (High > Pincer > Rush > High, Low > Stack > Rush > Low, Rush > Bracket > Stack > Rush); at this cell noise a cycle that comes or goes is not a finding.

## Jets: does a triangle emerge? (2026-12-07, #21)

GOALS item 4: measure whether different airframes beat each other in a circle, before any second jet goes in the game. Three harness-only variants, each the default airframe with a few physics numbers changed, buying one thing and paying for it in the same physics (`tools/BalanceHarness/Jets.cs`; nothing in the game or its menu):

| Jet | Buys | Pays |
|---|---|---|
| **Burner** | +25% burner thrust | +300 kg engine, +25% burner fuel flow (same fuel per newton), burner heat 3 → 4.5 (new airframe number `BurnerHeat`) |
| **Turner** | +25% wing area | +300 kg wing; drag grows with the area |
| **Carrier** | 6 missiles (a third pylon pair) | +500 kg structure, two more missiles' weight and rail drag on the same wing |

```bash
DOTNET_ROLL_FORWARD=Major dotnet run -c Release --project tools/BalanceHarness -- jets 200 1
DOTNET_ROLL_FORWARD=Major dotnet run -c Release --project tools/BalanceHarness -- jets 100 2
```

**What the physics makes of them** at 4,000 m with 1,500 kg of fuel, their missiles and 24 flares, full burner. Measured by flying each one: top speed level, sustained turn at full stick with the bank holding the height, best turn at the speed where the wing just makes 9 g; heat on full burner seen from dead astern and the range a seeker hears it from; seconds of full burner on the start fuel.

| Jet | Mass | Wing loading | Top speed | Sustained turn | Best turn | Burner heat (seeker range) | Burner time |
|---|---|---|---|---|---|---|---|
| Standard | 9,468 kg | 182 kg/m² | 405 m/s | 20.3°/s at 106 m/s | 29.7°/s at 169 m/s | 4.0 (14.0 km) | 176 s |
| Burner | 9,768 kg | 188 kg/m² | **460 m/s** | 22.2°/s at 118 m/s | 29.2°/s at 172 m/s | **5.5 (16.4 km)** | **141 s** |
| Turner | 9,768 kg | **150 kg/m²** | **363 m/s** | 22.1°/s at 96 m/s | **32.7°/s at 154 m/s** | 4.0 (14.0 km) | 176 s |
| Carrier | 10,140 kg | 195 kg/m² | 398 m/s | **18.9°/s** at 106 m/s | 28.7°/s at 175 m/s | 4.0 (14.0 km) | 176 s |

Each variant does differ the way it should: the Burner is 55 m/s faster and hotter, the Turner turns 3°/s tighter and is 42 m/s slower, the Carrier turns worst.

**Jet against jet**, freelance bots (no team plan), row jet's share of decided matches. Seeds 1 to 200 (1v1) and 1 to 100 (2v2) for every cell, sides alternating. At 200 matches a cell is good to about ±7 points, at 100 about ±10. Each cell is **before → after** bots fly to their jet's strength (#52; both runs 2026-12-07, after the head-on jink of #33, so "before" is not the first measurement of #21, which the merge decided).

These matrices were measured before #57 (gun rounds hit the jet's shape, 25 damage) and #61 (the re-merge) merged; the rerun is with the candidates below (#58).

**Flying to the jet's strength** (`sim/Matchup.cs`, design.md, Bots). Each bot reads its edge over the jet it fights from the two airframes as built: best turn rate (weight over wing lift at the g limit) and top speed (burner thrust over drag area). A jet that turns worse by more than 2% and is faster by more than 2% **slashes**: one pass, then as the range opens with the enemy's nose more than 90° off, it zooms away on the burner (climbing, the enemy kept 120° off its nose so the eyes' blind cone doesn't lose them) and comes back for another pass, fighting at twice its best turn speed instead of slowing to turn. A jet that turns worse and has more missiles left **ripples**: no pause before a shot, and a second one with the first still flying. Two jets of one type read exactly even, so the standard jets fly as before (harness `-- 20`: no differences). Who does what here: the Standard, Burner and Carrier slash against the Turner; the Carrier ripples against the Standard; the Burner, within 2% of the Standard's turn, turns with it.

From the normal start (teams 30 km apart, head on), 1v1:

| | Standard | Burner | Turner | Carrier | **Overall** |
|---|---|---|---|---|---|
| Standard | | 54 → 54% | 23 → **36%** | 56 → 52% | **44 → 47%** |
| Burner | 46 → 46% | | 26 → **42%** | 56 → 56% | **42 → 48%** |
| Turner | 77 → **64%** | 74 → **58%** | | 87 → **61%** | **80 → 61%** |
| Carrier | 44 → 48% | 44 → 44% | 13 → **39%** | | **34 → 44%** |

2v2:

| | Standard | Burner | Turner | Carrier | **Overall** |
|---|---|---|---|---|---|
| Standard | | 45 → 45% | 39 → 39% | 53 → 47% | **45 → 44%** |
| Burner | 55 → 55% | | 43 → 42% | 42 → 42% | **47 → 46%** |
| Turner | 61 → 61% | 57 → 58% | | 63 → 58% | **60 → 59%** |
| Carrier | 47 → 53% | 58 → 58% | 37 → 42% | | **47 → 51%** |

From a neutral pass (the turning-fight start: abeam 300 to 900 m apart, 3 to 6 km up, 170 to 240 m/s), 1v1:

| | Standard | Burner | Turner | Carrier | **Overall** |
|---|---|---|---|---|---|
| Standard | | 52 → 52% | 5 → 10% | 80 → 74% | **45 → 45%** |
| Burner | 48 → 48% | | 10 → 15% | 79 → 79% | **46 → 48%** |
| Turner | 95 → 90% | 90 → 85% | | 98 → 95% | **94 → 90%** |
| Carrier | 20 → 26% | 21 → 21% | 2 → 5% | | **14 → 18%** |

How the 1v1 matches went, summed over the four jets (a match counts for both its jets): from the normal start fights run 104 to 116 s (111 to 139 s before), kills move from the gun to missiles (gun/missile 1,691/1,486 before, 1,287/1,914 after: slashers fire from range and their runs give heat shots), crashes 22 → 2 (fuelled 6 → 0), and 15 to 17% of first kills come at the merge (22 to 37% after: a slasher comes back at speed for a fresh head-on pass). In 2v2 the Turner's matches run 121 → 165 s with 1 → 9 timeouts: slashers keep leaving and coming back.

### What it says

1. **Still no triangle: the Turner dominates.** No three jets beat each other in a circle at any size or start (the harness's cycle check finds none). Before, the Turner won 74 to 87% of 1v1 matches against every jet from the normal start; the head-on jink (#33) had let the turning fight decide them, and the wing wins the turning fight. The rest are within noise of each other.
2. **Slashing narrows it, from the normal start only.** Flying to their strength, the three worse turners take 13 to 26 points back from the Turner in 1v1 (Turner overall 80% → 61%). From a neutral pass it barely helps (2 to 10% → 5 to 15%), and in 2v2 not at all: a run from one enemy hands a shot to the other.
3. **Running costs as much as it gains.** Tuning showed why (1v1, 100 to 200 a pairing): a run straight away lost sight of the enemy in the blind cone behind (the bot then cruised away at 4 g and was gunned); a run on the burner hands the turner a heat shot (burner heat 4 against 1 dry, a 14 km seeker range); a dry run is caught and gunned; a flat run against a chasing turner never opens the range. Every flat run tried *lost* to just staying; from the normal start runs began to pay (Standard and Burner against the Turner 28 and 32% fighting fast without running, 36 and 42% with) once the run became a zoom (a climb), ended as soon as the range stops opening, and the slasher kept its speed between passes. Against the Standard the Burner turns within 2%, and slashing there cost it up to 9 points, so it doesn't.
4. **Speed is still worth little.** The Burner gains no more from slashing than the Standard does (42% and 36% against the Turner; the Burner was already at 26%). Its extra 55 m/s only shows near top speed, which a fight at twice the best turn speed (about 340 m/s) never reaches, and its plume is hotter.
5. **Rippling is noise.** Two missiles in the air against the Standard: 44 → 48% (normal start) and 20 → 26% (neutral pass), inside the noise. Flares beat both missiles about as often as one.

**So: dominance, not a triangle.** No second jet goes in the game on these numbers. What's missing is recorded in [decisions.md](decisions.md) (2026-12-07, "Bots fly to their jet's strength"); the physics changes it suggests are measured below (#58).

### Giving speed, fuel and missiles a physics reason (2026-12-07, #58)

Four more harness-only variants, each one physics or weapon change the #52 decision named (`tools/BalanceHarness/Jets.cs`). The Striker needed one sim change: a jet carries a reference to its missile (`Aircraft.MissileKind`, the shared tunable one by default), so the standard jets are bit for bit as before (harness `-- 20 --json` against `origin/main`: no differences).

| Jet | Buys | Pays | The candidate it tests |
|---|---|---|---|
| **Cruiser** | +40% dry thrust (the burner's total thrust unchanged) | +300 kg engine, +40% dry fuel flow | Speed without the plume: fast and cool |
| **Delta** | +25% wing area | +300 kg, drag with the area, **induced drag ×1.25** (the standard span: a quarter lower aspect ratio) | A turner that pays in drag at fight speeds. The Turner gets its area at no induced-drag cost, as if its span grew too |
| **Dry** | +25% wing area | +300 kg, drag with the area, **900 kg of fuel** (from 1,500: the wing root takes the tank) | A turner that pays in fuel |
| **Striker** | missiles that burn 60% longer (8.8 s, same thrust) | +16 kg of propellant a missile (102 kg each), rail drag ×1.2 | Per-jet missile energy instead of more missiles |

What the physics makes of them (the same measurement as above, plus top speed on full dry power):

| Jet | Mass | Wing loading | Top speed (dry) | Sustained turn | Best turn | Burner time |
|---|---|---|---|---|---|---|
| Standard | 9,468 kg | 182 kg/m² | 405 m/s (313) | 20.3°/s at 106 m/s | 29.7°/s at 169 m/s | 176 s |
| Cruiser | 9,768 kg | 188 kg/m² | 405 m/s (**340**) | 19.7°/s at 106 m/s | 29.2°/s at 172 m/s | 176 s |
| Delta | 9,768 kg | 150 kg/m² | 362 m/s | **20.6°/s** at 89 m/s | 32.7°/s at 154 m/s | 176 s |
| Dry | **9,168 kg** | **141 kg/m²** | 363 m/s | **23.6°/s** at 95 m/s | **33.7°/s** at 149 m/s | **106 s** |
| Striker | 9,533 kg | 183 kg/m² | 402 m/s | 20.2°/s at 106 m/s | 29.6°/s at 170 m/s | 176 s |

```bash
dotnet run -c Release --project tools/BalanceHarness -- jets 200 1
dotnet run -c Release --project tools/BalanceHarness -- jets 100 2
```

All eight jets, after #57 (gun rounds hit the jet's shape) and #61, measured on main 146324e (PR #64); the first four rows are the rerun of the matrices above. Rerun on main e210d24 (after #60's terrain check, #62), `jets 200 1` and `jets 100 2` move no cell by more than 2 points and no overall by more than 1; that rerun had 9 fuelled crashes (1v1, both starts) and 1 (2v2), all variant jets slow and nose high on little fuel (#71). From the normal start, 1v1 (200 a cell, ±7 points):

| | Std | Burner | Turner | Carrier | Cruiser | Delta | Dry | Striker | **Overall** |
|---|---|---|---|---|---|---|---|---|---|
| Standard | | 50% | 39% | 54% | 58% | 42% | 47% | 44% | **48%** |
| Burner | 50% | | 45% | 51% | 49% | 49% | 47% | 49% | **48%** |
| Turner | 62% | 56% | | 59% | 63% | 53% | 52% | 63% | **58%** |
| Carrier | 46% | 49% | 41% | | 45% | 47% | 41% | 46% | **45%** |
| Cruiser | 42% | 52% | 37% | 55% | | 46% | 42% | 45% | **46%** |
| Delta | 58% | 51% | 48% | 53% | 55% | | 41% | 60% | **52%** |
| Dry | 53% | 53% | 48% | 60% | 58% | 59% | | 62% | **56%** |
| Striker | 57% | 51% | 37% | 55% | 55% | 40% | 38% | | **47%** |

From a neutral pass, 1v1 (200 a cell):

| | Std | Burner | Turner | Carrier | Cruiser | Delta | Dry | Striker | **Overall** |
|---|---|---|---|---|---|---|---|---|---|
| Standard | | 46% | 10% | 68% | 54% | 21% | 12% | 54% | **38%** |
| Burner | 54% | | 19% | 70% | 48% | 22% | 20% | 52% | **40%** |
| Turner | 90% | 81% | | 95% | 91% | 51% | 48% | 92% | **78%** |
| Carrier | 32% | 30% | 6% | | 37% | 16% | 4% | 50% | **25%** |
| Cruiser | 47% | 52% | 9% | 63% | | 22% | 7% | 46% | **35%** |
| Delta | 80% | 78% | 49% | 85% | 78% | | 41% | 82% | **70%** |
| Dry | 89% | 81% | 53% | 96% | 93% | 59% | | 84% | **79%** |
| Striker | 46% | 49% | 8% | 51% | 55% | 19% | 16% | | **35%** |

2v2 (100 a cell, ±10 points):

| | Std | Burner | Turner | Carrier | Cruiser | Delta | Dry | Striker | **Overall** |
|---|---|---|---|---|---|---|---|---|---|
| Standard | | 40% | 40% | 48% | 53% | 44% | 44% | 49% | **45%** |
| Burner | 60% | | 44% | 43% | 48% | 50% | 51% | 43% | **48%** |
| Turner | 60% | 56% | | 55% | 59% | 46% | 49% | 61% | **55%** |
| Carrier | 52% | 57% | 45% | | 37% | 62% | 47% | 43% | **49%** |
| Cruiser | 47% | 52% | 41% | 63% | | 57% | 48% | 50% | **51%** |
| Delta | 56% | 50% | 54% | 38% | 43% | | 47% | 56% | **49%** |
| Dry | 56% | 49% | 51% | 53% | 52% | 53% | | 61% | **54%** |
| Striker | 51% | 57% | 39% | 57% | 50% | 44% | 39% | | **48%** |

The harness's cycle check (each step 60%+) finds none at either size or start. Fights run 99 to 107 s (1v1 normal start), 49 to 54 s (neutral pass), 115 to 136 s (2v2), and every jet ends them with 72 to 83% of its fuel on average.

### What the candidates say

1. **Since #57 the normal start is close to even.** Gun rounds that must hit the jet's shape made the first head-on pass less decisive: the Turner's 1v1 overall from the normal start is 58% (61% before #57), every other jet 45 to 52%. From a neutral pass the wing still decides: the Turner wins 78% and every standard-wing jet loses to every big-wing one 4 to 22%.
2. **Cool speed: no answer (Cruiser, noise).** Dry thrust buys only 27 m/s of dry top speed (313 → 340 m/s at 4 km): the transonic drag rise sits just above, so a bigger core engine can't make a jet fast without the burner. And the jet chasing it lights its own burner and goes 405 m/s. It turns a little worse for the engine's weight and is within noise of the Standard everywhere (46%, 35%, 51%). Bots read speed from burner thrust, so it doesn't slash; it would have nothing to slash with.
3. **A turner that pays in drag: narrows it, no triangle (Delta).** Keeping the standard span costs the bigger wing 1.5°/s of sustained turn (22.1 → 20.6°/s) and the Delta 6 to 8 points against the Turner's results (58 → 52%, 78 → 70%). The best turn, at the g limit, is unchanged, and the Delta keeps its lift per kilogram below the corner speed, which #63 (below) found is what decides. It is the more honest turner and still dominates from a neutral pass.
4. **A turner that pays in fuel: it isn't paying (Dry).** Fuel is not a clock in these fights: jets end with three quarters of their tanks. 600 kg less fuel makes the jet 600 kg lighter, and that buys a further 1°/s of best turn; the Dry is the strongest jet in the matrix (56%, 79%, 54%) despite 12 and 18 flameouts in each start's 1,600 matches. Fuel would only cost a turner in longer fights (the vision's fuel clock: bigger arenas, hunting, returns to base), not in a duel that starts at the merge.
5. **Missile energy: noise (Striker).** A motor that burns 60% longer gives the Standard's results within noise (47%, 35%, 48%): 57% against the Standard from the normal start, inside ±7. It does not touch the Turner (37%, 8%): the missiles that decide these fights are the short ones fired inside a turning fight, where flares beat them, not tail chases a longer motor would win.

**So: still no triangle, and nothing for a second jet.** Each candidate does what it says in the physics; none turns into an edge that beats the wing, because every fight still comes to a turning fight, and the wing wins that. What this leaves is recorded in [decisions.md](decisions.md) (2026-12-07, "The jets' candidates give no triangle").

### Making the turner's best turn cost something (2026-12-07, #63)

#58 concluded that the best turn at the g limit decides the turning fight. Four more harness-only jets test that, each the Delta (the honest turner: a quarter more wing at the standard span) paying for its best turn in one more way, plus a speed jet that is fast by shape rather than thrust (`tools/BalanceHarness/Jets.cs`). The g limit and roll rate are the flight computer's, so a variant may now fly its own copy of it (`FlyByWire.Clone`, `Jets.Variant.ChangeFbw`); the standard jets keep the shared one and are bit for bit as before (harness `-- 20 --json` against `origin/main` 8d01a94: no differences).

| Jet | Buys | Pays | The candidate it tests |
|---|---|---|---|
| **Delta8g** | +25% wing area (the Delta) | the Delta's costs and a g limit of **8** (from 9): a deeper wing at the same span, stressed to the same weight | A turner whose best turn costs g |
| **Delta7.5g** | the same | a g limit of **7.5**: where its best turn rate comes down to the Standard's | Is the peak turn rate what decides? |
| **DeltaRoll** | the same | roll inertia ×1.4, flight computer's roll rate ×0.75 (281 → 210°/s) | A turner that is slower to put its lift on the enemy |
| **AreaRule** | transonic wave drag ×0.5 (an area-ruled fuselage) | +300 kg (a longer fuselage) | Speed from shape, no bigger plume |
| *Delta6g* | the same | a g limit of **6** | A probe, not a design: how low must the g limit go? Measured against the wings only (below) |

What the physics makes of them (as above, at 4 km; roll is the fastest rate full stick reaches from wings level at 200 m/s):

| Jet | Wing loading | Top speed (dry) | Sustained turn | Best turn | Roll |
|---|---|---|---|---|---|
| Standard | 182 kg/m² | 405 m/s (313) | 20.3°/s at 106 m/s | 29.7°/s at 169 m/s | 281°/s |
| Delta | 150 kg/m² | 362 m/s (296) | 20.6°/s at 89 m/s | 32.7°/s at 154 m/s | 281°/s |
| Delta8g | 150 kg/m² | 362 m/s | 20.6°/s at 89 m/s | **30.7°/s at 145 m/s** | 281°/s |
| Delta7.5g | 150 kg/m² | 362 m/s | 20.0°/s at 85 m/s | **29.7°/s at 140 m/s** | 281°/s |
| DeltaRoll | 150 kg/m² | 362 m/s | 20.6°/s at 88 m/s | 32.7°/s at 154 m/s | **210°/s** |
| AreaRule | 188 kg/m² | **456 m/s (322)** | 19.6°/s at 106 m/s | 29.2°/s at 172 m/s | 281°/s |
| Delta6g | 150 kg/m² | 362 m/s | (6 g held at 331 m/s) | **26.5°/s at 126 m/s** | 281°/s |

(The Delta6g's sustained-turn number is the test's: at full stick and full burner a 6 g jet holds its g limit at 331 m/s and never slows to its best sustained rate.)

```bash
dotnet run -c Release --project tools/BalanceHarness -- jets 200 1
dotnet run -c Release --project tools/BalanceHarness -- jets 100 2
dotnet run -c Release --project tools/BalanceHarness -- jets 200 1 Standard,Turner,Delta,Delta8g,Delta7.5g,Delta6g
```

All twelve jets (the Delta6g left out), measured on main 8d01a94 (after #69's jink); the first eight jets' cells moved within noise of the #58 tables above. From the normal start, 1v1 (200 a cell, ±7 points):

| | Std | Burner | Turner | Carrier | Cruiser | Delta | Dry | Striker | D8g | D7.5g | DRoll | AreaR | **Overall** |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Standard | | 54% | 38% | 58% | 52% | 39% | 41% | 45% | 42% | 39% | 45% | 53% | **46%** |
| Burner | 46% | | 40% | 62% | 53% | 45% | 43% | 47% | 48% | 45% | 52% | 54% | **48%** |
| Turner | 62% | 60% | | 62% | 62% | 50% | 45% | 66% | 48% | 48% | 51% | 61% | **56%** |
| Carrier | 43% | 38% | 38% | | 44% | 39% | 36% | 47% | 38% | 31% | 47% | 50% | **41%** |
| Cruiser | 49% | 47% | 39% | 56% | | 38% | 33% | 49% | 38% | 41% | 49% | 46% | **44%** |
| Delta | 62% | 55% | 50% | 61% | 62% | | 41% | 64% | 49% | 39% | 56% | 57% | **54%** |
| Dry | 60% | 58% | 55% | 64% | 67% | 59% | | 67% | 55% | 49% | 56% | 62% | **59%** |
| Striker | 56% | 53% | 34% | 54% | 51% | 37% | 33% | | 34% | 36% | 41% | 51% | **43%** |
| Delta8g | 59% | 53% | 52% | 62% | 62% | 51% | 45% | 66% | | 51% | 53% | 61% | **56%** |
| Delta7.5g | 61% | 55% | 52% | 69% | 59% | 62% | 51% | 65% | 50% | | 45% | 60% | **57%** |
| DeltaRoll | 56% | 48% | 49% | 53% | 52% | 45% | 45% | 60% | 48% | 56% | | 51% | **51%** |
| AreaRule | 47% | 47% | 39% | 50% | 54% | 43% | 39% | 50% | 40% | 41% | 49% | | **45%** |

From a neutral pass, 1v1 (200 a cell):

| | Std | Burner | Turner | Carrier | Cruiser | Delta | Dry | Striker | D8g | D7.5g | DRoll | AreaR | **Overall** |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Standard | | 48% | 7% | 72% | 59% | 16% | 8% | 53% | 23% | 15% | 22% | 62% | **35%** |
| Burner | 52% | | 17% | 71% | 55% | 20% | 12% | 54% | 25% | 22% | 22% | 65% | **37%** |
| Turner | 94% | 84% | | 97% | 93% | 52% | 36% | 94% | 58% | 65% | 63% | 95% | **75%** |
| Carrier | 29% | 30% | 3% | | 36% | 9% | 5% | 37% | 11% | 12% | 10% | 36% | **20%** |
| Cruiser | 42% | 45% | 7% | 65% | | 17% | 7% | 48% | 19% | 21% | 21% | 49% | **31%** |
| Delta | 85% | 80% | 48% | 91% | 84% | | 30% | 87% | 57% | 54% | 52% | 90% | **69%** |
| Dry | 92% | 88% | 64% | 96% | 93% | 71% | | 93% | 72% | 66% | 68% | 97% | **82%** |
| Striker | 48% | 47% | 7% | 63% | 53% | 14% | 8% | | 20% | 20% | 17% | 54% | **31%** |
| Delta8g | 77% | 76% | 42% | 89% | 82% | 44% | 28% | 81% | | 56% | 49% | 85% | **64%** |
| Delta7.5g | 85% | 78% | 35% | 88% | 79% | 46% | 34% | 81% | 44% | | 48% | 81% | **64%** |
| DeltaRoll | 78% | 78% | 37% | 90% | 80% | 48% | 33% | 84% | 52% | 52% | | 88% | **65%** |
| AreaRule | 39% | 36% | 5% | 65% | 52% | 11% | 4% | 47% | 16% | 19% | 12% | | **27%** |

2v2 (100 a cell, ±10 points):

| | Std | Burner | Turner | Carrier | Cruiser | Delta | Dry | Striker | D8g | D7.5g | DRoll | AreaR | **Overall** |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Standard | | 46% | 39% | 49% | 41% | 54% | 46% | 50% | 45% | 45% | 59% | 46% | **47%** |
| Burner | 54% | | 48% | 45% | 43% | 48% | 45% | 47% | 52% | 57% | 55% | 45% | **49%** |
| Turner | 61% | 52% | | 56% | 55% | 52% | 53% | 40% | 45% | 44% | 46% | 56% | **51%** |
| Carrier | 51% | 55% | 44% | | 39% | 48% | 47% | 49% | 48% | 53% | 57% | 45% | **49%** |
| Cruiser | 59% | 57% | 45% | 61% | | 53% | 45% | 55% | 50% | 46% | 55% | 36% | **51%** |
| Delta | 46% | 52% | 48% | 52% | 47% | | 37% | 47% | 43% | 42% | 47% | 54% | **47%** |
| Dry | 54% | 55% | 47% | 53% | 55% | 63% | | 59% | 45% | 51% | 53% | 58% | **54%** |
| Striker | 50% | 53% | 60% | 51% | 45% | 53% | 41% | | 48% | 51% | 58% | 43% | **50%** |
| Delta8g | 55% | 48% | 55% | 52% | 50% | 57% | 55% | 52% | | 53% | 42% | 48% | **52%** |
| Delta7.5g | 55% | 43% | 56% | 47% | 54% | 58% | 49% | 49% | 47% | | 47% | 56% | **51%** |
| DeltaRoll | 41% | 45% | 54% | 43% | 45% | 53% | 47% | 42% | 58% | 53% | | 44% | **48%** |
| AreaRule | 54% | 55% | 44% | 55% | 64% | 46% | 42% | 57% | 52% | 44% | 56% | | **52%** |

The g-limit probe, 1v1 from a neutral pass (200 a cell; the cells shared with the matrix above are the same matches). From the normal start the Delta6g wins 56% against the Standard and 47 to 50% against the big wings:

| | Std | Turner | Delta | D8g | D7.5g | D6g | **Overall** |
|---|---|---|---|---|---|---|---|
| Standard | | 7% | 16% | 23% | 15% | 36% | **19%** |
| Delta | 85% | 48% | | 57% | 54% | 66% | **62%** |
| Delta8g | 77% | 42% | 44% | | 56% | 71% | **58%** |
| Delta7.5g | 85% | 35% | 46% | 44% | | 61% | **54%** |
| Delta6g | **64%** | 35% | 35% | 30% | 39% | | **40%** |

The cycle check finds none at either size or start. Fights run 109 to 115 s (1v1 normal start), 51 to 57 s (neutral pass), 122 to 131 s (2v2); jets end with 71 to 82% of their fuel.

### What the turn costs say

1. **The peak turn rate is not what decides.** The Delta7.5g turns exactly as fast as the Standard at its best (29.7°/s) and still beats it 85% from a neutral pass, as often as the 9 g Delta does. The Delta6g turns 3°/s *slower* than the Standard at its best and still beats it 64%. What the bigger wing keeps under any g limit is its lift per kilogram at the alpha limit (150 against 182 kg/m²), so below its corner speed it turns faster at every speed: at 120 m/s every Delta does 25°/s to the Standard's 21°/s, at 150 m/s the Delta7.5g 28°/s to 27°/s. Its best turn also comes at a lower speed, a smaller circle (140 m/s against 169 at the same rate: 270 m against 326 m). The g limit only caps the top of that curve, above the corner speed (126 to 154 m/s for these Deltas), and the fight from a neutral pass is decided below it. (Inferred from the matrices and these computed rates; the speeds the fights are flown at were not measured.)
2. **A lower g limit: narrows it a little, no triangle (Delta8g, Delta7.5g).** 9 → 8 g takes the Delta 5 points from a neutral pass (69 → 64%) and nothing from the normal start (54 → 56%, noise). 7.5 g the same. Each still beats every standard wing 76 to 89% from a neutral pass.
3. **Slower roll: about as much (DeltaRoll).** A quarter less roll rate costs the Delta 4 points from a neutral pass (69 → 65%) and 3 from the normal start (54 → 51%): inside the noise of a cell, but every one of its neutral-pass cells against a standard wing moved down 1 to 7 points. Rolling the lift onto the enemy is a short part of a turning fight.
4. **Speed from shape: still worth nothing (AreaRule).** Half the transonic drag rise buys 51 m/s of top speed on the same burner and the same heat (456 m/s at 4 km, as fast as the Burner without its plume) and 9 m/s on dry power. The 300 kg it pays costs more than the speed brings: 45%, 27%, 52%, a little under the Standard, and against the big wings it slashes and loses (4 to 19% from a neutral pass, 39 to 49% from the normal start). As with the Burner and the Cruiser, a fight at twice the best turn speed never reaches top speed.
5. **2v2 stays even.** Every jet's overall is 47 to 54%; no cell is outside ±14 points of even. A second enemy punishes the slow turning fight that a big wing wins in 1v1.

**So: still no triangle; the bigger wing dominates the 1v1 turning fight under every cost tried.** Drag (#58), fuel (#58), the g limit down to 6 g and a quarter less roll each take a few points; none takes the edge, because the edge is lift per kilogram below the corner speed, and none of them touches it. What this leaves is recorded in [decisions.md](decisions.md) (2026-12-07, "A lower g limit or slower roll doesn't take the bigger wing's edge").

### Over-pulling bleeds speed (2026-12-10, #116)

#63 found the bigger wing's edge is lift per kilogram below the corner speed, where a jet turns at the alpha limit. #116 prices exactly that: holding the alpha limit now bleeds the speed away (decisions.md). `jets 200 1` before and after, overall win %, normal start / neutral pass: Standard 37 → 43% / 34 → 39%; Turner 65 → 57% / 77 → 69%; Delta 62 → 55% / 70 → 63%; Dry 74 → 69% / 87 → 83%; Delta7.5g 61 → 56% / 61 → 59%. Standard against Turner went from 13 to 30% from the normal start and 6 to 16% from a neutral pass, against the Delta 17 → 32% and 14 → 24%. **The bigger wing's edge narrowed by 5 to 8 points but still decides the 1v1; no triangle, no cycle.** Bots still pull to the limit, so they don't yet use the price the physics now puts on it; an energy rule that does would be the next measurement.

## Open questions for the vision

1. **What forces a team to commit?** *Answered by the owner, 2026-12-10 ([decisions.md](decisions.md)).* For now fuel is the clock: a team that hides runs dry. Later, SAM sites move in from the map's edges and shrink the arena until the teams have to fight (after the online play-tests). And the jet that flies its most fuel-efficient condition should stay up longest; today the burn depends only on the throttle, not on speed or height, so it doesn't yet.

## Round 21: fuel cut (2026-12-21)

Fuel is gone (decisions.md): jets keep the weight they started a match with, the burner never runs out, and the SAM ring is the only thing that ends hiding. No plan changed. Before is `origin/main` 7c5a3a3, after the branch, both `plans 50`. Overall win %:

| Plan | 2v2 before → after | 4v4 before → after |
|---|---|---|
| High | 46% → 51% | 44% → 53% |
| Low | 40% → 36% | 33% → 36% |
| Rush | 47% → 45% | 43% → 39% |
| Bracket | 48% → 48% | 48% → 49% |
| Bait | 62% → 58% | 63% → 63% |
| Stack | 64% → 65% | 54% → 49% |
| Flank | 52% → 51% | 49% → 47% |
| Pincer | 58% → 61% | 64% → 62% |
| Cap | 33% → 34% | 52% → 51% |

**The ring does the job alone.** Timeouts over all pairings go 11 → 18 of 2,250 at 2v2 and 5 → 8 at 4v4, still under 1%, mostly Flank's long way round (Flank v Pincer 1 → 3 and 1 → 4). Cap v Cap, the two teams that wait, times out 3 of 50 at 2v2 before and after, and never at 4v4. A plan's average match length moves by 7 s at most and nobody is killed by the ring. Flameouts (23 at 2v2, 18 at 4v4) are gone, and so are crashes: 12 and 9 before, all but a few from an empty tank, none after.

**1v1 draws rise a little.** In the game's own 1v1 (rate jet against radius jet, `rate-radius-game` row M cut to 1,000 fights) draws go 2% → 4% and the rate jet's wins 25% → 28% (each ±3). A lone pair that can't finish each other used to be ended by a dry tank and now runs to the 8-minute backstop.

## Round 22: guns hit half as hard (2026-12-22)

Eight gun hits kill instead of four (decisions.md). Before is `origin/main` eb91af7, after the same with `GunDef.Damage` 12.5, both `plans 50`. Overall win %:

| Plan | 2v2 before → after | 4v4 before → after |
|---|---|---|
| High | 51% → 47% | 53% → 47% |
| Low | 36% → 27% | 36% → 31% |
| Rush | 45% → 35% | 39% → 37% |
| Bracket | 48% → 49% | 49% → 46% |
| Bait | 58% → 66% | 63% → 66% |
| Stack | 65% → 67% | 49% → 53% |
| Flank | 51% → 50% | 47% → 45% |
| Pincer | 61% → 66% | 62% → 64% |
| Cap | 34% → 43% | 51% → 63% |

**Missiles take over in team fights.** Over the `-- 100` size runs, gun kills against missile kills go 120/98 → 76/138 at 2v2 and 261/243 → 157/343 at 4v4, and the first merge decides far less (26% → 8% and 47% → 14% of first kills). Matches run longer: 113 → 139 s at 2v2, 118 → 132 s at 4v4. The waiting plan gains most (Cap, +9 and +12 points) and the hasty ones lose (Low, Rush), as rushing in no longer buys a quick gun kill at the merge. Rock-paper-scissors cycles remain at both sizes. Timeouts over all pairings go 18 → 53 of 2,250 at 2v2 (2.4%) and 8 → 17 at 4v4 (0.8%).

**1v1 gets longer, with a few more draws.** In the game's own 1v1 (rate jet against radius jet, `rate-radius-game` row M cut to 1,000 fights) the rate jet wins 28% before and after (±3), the median match goes 153 → 199 s (mean 187 → 226), draws 4% → 7%, head-on gun kills 29% → 14% of gun kills. Gun kills go 813 → 681 and missile kills 147 → 238. Over 400 1v1s, a gun kill took its shooter a median of 11 rounds before and 17 after (0.4 and 0.6 s of trigger); 39% came in one burst before and 18% after. The median time from first hit to kill went from 12 s to 59 s, so a hurt, smoking jet now spends a good while in the fight.

## The 5,000 ft floor, the 8,000 ft start and the 10 s first sweep (2026-12-22)

`plans 50` before and after (overall win %). Bots with no person leading them don't try to fly as one dot, so this is the heights and the sweep.

| | High | Low | Rush | Bracket | Bait | Stack | Flank | Pincer | Cap |
|---|--:|--:|--:|--:|--:|--:|--:|--:|--:|
| 2v2 before | 49 | 30 | 39 | 48 | 63 | 65 | 48 | 65 | 43 |
| 2v2 after | 45 | 30 | 46 | 52 | 66 | 54 | 46 | 64 | 45 |
| 4v4 before | 50 | 28 | 40 | 46 | 66 | 51 | 46 | 62 | 61 |
| 4v4 after | 42 | 22 | 49 | 45 | 63 | 47 | 54 | 58 | 70 |

Stack loses 11 points at 2v2 and Cap gains 9 at 4v4. Low stays the weakest plan.

## The new mountains, and bots that stay in their turn near them (2026-12-22)

`plans 50` on the new map, before and after the bot changes in decisions.md ("Balance back on the new mountains"). Overall win %; a cell moves about ±5 by chance.

| | High | Low | Rush | Bracket | Bait | Stack | Flank | Pincer | Cap |
|---|--:|--:|--:|--:|--:|--:|--:|--:|--:|
| 2v2 before | 37 | 39 | 48 | 49 | 63 | 53 | 52 | 67 | 42 |
| 2v2 after | 40 | 41 | 46 | 48 | 64 | 54 | 53 | 65 | 39 |
| 4v4 before | 38 | 29 | 50 | 45 | 65 | 41 | 49 | 63 | 70 |
| 4v4 after | 37 | 32 | 49 | 46 | 70 | 40 | 51 | 56 | 70 |

The bot changes hardly move the plans; Pincer's 7 points at 4v4 are the most. The mountains themselves cost High (45 to 37 at 2v2) and help Low (30 to 39 at 2v2, 22 to 29 at 4v4), against the table above. Cycles remain at both sizes (2v2: Stack > Pincer > Flank > Stack; 4v4: Rush > Flank > Pincer > Rush).

## Sixteen gun hits to kill (2026-12-22)

`plans 50` before (17ac878, eight hits) and after (`GunDef.Damage` 6.25, sixteen; decisions.md). Overall win %; a cell moves about ±5 by chance.

| | High | Low | Rush | Bracket | Bait | Stack | Flank | Pincer | Cap |
|---|--:|--:|--:|--:|--:|--:|--:|--:|--:|
| 2v2 before | 43 | 32 | 45 | 49 | 71 | 51 | 50 | 69 | 40 |
| 2v2 after | 40 | 28 | 38 | 48 | 71 | 57 | 51 | 77 | 41 |
| 4v4 before | 43 | 29 | 46 | 48 | 67 | 46 | 48 | 55 | 69 |
| 4v4 after | 43 | 21 | 40 | 48 | 72 | 48 | 48 | 56 | 74 |

The strong plans get stronger (Pincer at 2v2, Bait and Cap at 4v4) and the hasty ones weaker (Low, Rush), as rushing in no longer buys a quick gun kill. **One plan sits on top at each size:** Pincer beats every other plan at 2v2, its closest Stack at 63%, and Bait beats every other at 4v4, its closest Cap at 53%, which is inside the noise. Both were already ahead of every other plan with eight hits, by less (Pincer's closest was Stack at 54%, Bait's was Pincer at 52%), so the softer guns widen this and did not cause it.

Guns make 11% of the kills by gun or missile at 2v2 (28% before) and 10% at 4v4 (26%). About two and a half times as many matches time out as before.

## 25 gun hits, unlimited rounds, 60 to overheat (2026-12-23)

`plans 50`, against the sixteen-hit table above (the jets' new models landed in between, #235; the balance benchmark did not move with them). Overall win %; a cell moves about ±5 by chance.

| | High | Low | Rush | Bracket | Bait | Stack | Flank | Pincer | Cap |
|---|--:|--:|--:|--:|--:|--:|--:|--:|--:|
| 2v2 before | 40 | 28 | 38 | 48 | 71 | 57 | 51 | 77 | 41 |
| 2v2 after | 40 | 26 | 37 | 49 | 72 | 58 | 50 | 79 | 41 |
| 4v4 before | 43 | 21 | 40 | 48 | 72 | 48 | 48 | 56 | 74 |
| 4v4 after | 43 | 24 | 38 | 48 | 70 | 48 | 48 | 56 | 76 |

No plan moves by more than chance. Pincer still beats every plan at 2v2 (Stack is closest, at 65%), and Cap now edges out Bait at 4v4 (52%, inside the noise). Guns make 4% of the kills by gun or missile at both sizes (11% and 10% before), so the plans are now decided by missiles.

## Mobile SAM sites in place of the closing ring (2026-12-24)

`plans 6`, Hard bots, with the ring and with the trucks ([decisions.md](decisions.md)), both on the lock rework. Overall win %; with six matches a pairing an overall figure moves about ±14 by chance.

| | High | Low | Rush | Bracket | Bait | Stack | Flank | Pincer | Cap |
|---|--:|--:|--:|--:|--:|--:|--:|--:|--:|
| 2v2, ring | 57 | 70 | 58 | 60 | 50 | 51 | 33 | 45 | 26 |
| 2v2, SAM trucks | 52 | 65 | 55 | 57 | 50 | 49 | 40 | 50 | 31 |
| 4v4, ring | 63 | 50 | 57 | 60 | 44 | 25 | 61 | 42 | 49 |
| 4v4, SAM trucks | 63 | 52 | 58 | 60 | 44 | 25 | 69 | 33 | 46 |

No plan moves by more than chance, and there are still cycles (at 4v4, Rush beats Flank, Flank beats Bait, Bait beats Rush). Time-outs stay the same (12 → 11 of 270 at 2v2, 4 → 4 at 4v4) and the trucks kill nobody: 17% of the decided 2v2s and 11% of the 4v4s still run when they stop at 5:30.

## No time limit: the trucks close in until a side has won (2026-12-29)

`plans 6`, Hard bots, before (0829f13) and after ([decisions.md](decisions.md)). Overall win %; about ±14 by chance.

| | High | Low | Rush | Bracket | Bait | Stack | Flank | Pincer | Cap |
|---|--:|--:|--:|--:|--:|--:|--:|--:|--:|
| 2v2, before | 41 | 54 | 58 | 63 | 51 | 35 | 51 | 54 | 42 |
| 2v2, after | 38 | 63 | 58 | 65 | 54 | 38 | 52 | 46 | 38 |
| 4v4, before | 65 | 56 | 63 | 51 | 50 | 19 | 65 | 29 | 55 |
| 4v4, after | 65 | 58 | 60 | 52 | 50 | 19 | 63 | 31 | 52 |

No plan moves by more than chance, and there are still cycles at both sizes. Time-outs go from 10 and 7 of 270 to none; the trucks shoot down 29 jets at each size, most of them of the plans that wait or go round (Cap, Flank).

## Hard bots that break early and flare for the lock (2026-12-29)

`plans 20`, Hard bots, before and after ([decisions.md](decisions.md)). Overall win %; an overall figure moves about ±8 by chance.

| | High | Low | Rush | Bracket | Bait | Stack | Flank | Pincer | Cap |
|---|--:|--:|--:|--:|--:|--:|--:|--:|--:|
| 2v2 before | 46 | 60 | 67 | 65 | 42 | 39 | 53 | 42 | 37 |
| 2v2 after | 49 | 68 | 67 | 61 | 38 | 41 | 51 | 38 | 37 |
| 4v4 before | 53 | 53 | 68 | 54 | 57 | 29 | 52 | 30 | 53 |
| 4v4 after | 66 | 56 | 75 | 54 | 58 | 31 | 54 | 30 | 25 |

Missiles that kill go from 8 to 17% by plan to 4 to 8%, so more is settled by guns. At 2v2 nothing moves by more than chance and there are still cycles (High beats Stack, Stack beats Bait, Bait beats High). At 4v4 Cap drops from the middle to last and High gains; Rush stays the strongest. Cycles remain there too (High beats Flank, Flank beats Bait, Bait beats High).

## A turn beats a missile by the g it needs (2026-12-29)

`plans 50 2`, Hard bots, before (main at 58ccc75, with the radar rework) and after ([decisions.md](decisions.md)). 2v2 only. Overall win %.

| | High | Low | Rush | Bracket | Bait | Stack | Flank | Pincer | Cap |
|---|--:|--:|--:|--:|--:|--:|--:|--:|--:|
| 2v2 before | 46 | 69 | 56 | 47 | 44 | 44 | 54 | 40 | 50 |
| 2v2 after | 48 | 69 | 57 | 46 | 40 | 45 | 54 | 38 | 54 |

No plan moves by more than 4 points. Missiles that kill go from 6 to 10% by plan to 10 to 15%, so more is settled by missiles. Both have cycles in which every step wins 60% or more (after: High beats Stack, Stack beats Bracket, Bracket beats High); Low leads both.
