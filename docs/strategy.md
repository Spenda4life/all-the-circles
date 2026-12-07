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

**Decision:** not merged. The code is parked on the `radar-rwr-experiment` branch. A version worth trying later: hearing a radar gives only a direction, not a position, and silent jets still get their team's radar picture over the datalink.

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

**Loadouts as role tools.** Rush and the flankers take Long range, Bait's bait takes Defensive, and its trap takes Heavy. Plan matrix, everyone on Standard → roles' loadouts (`NOLOADOUTS=1` gives the first):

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

## Round 9: gun rounds hit the jet's shape (2026-12-07)

A gun round now has to pass through an ellipsoid of the jet's length, span and height (15 × 11.5 × 3 m), turned with the jet, instead of within 6 m of its centre, and does 25 damage instead of 12 (four hits kill instead of nine; design.md, Gun; #55). Before is round 8's code as it stands on `origin/main`, rerun the same day. Overall win %:

| Plan | 2v2 | 4v4 |
|---|---|---|
| High | 40% → 42% | 44% → 48% |
| Low | 44% → 45% | 35% → 40% |
| Rush | 59% → 61% | 57% → 59% |
| Bracket | 56% → 53% | 55% → 52% |
| Bait | 38% → 42% | 51% → 55% |
| **Stack** | 49% → 48% | **48% → 42%** |
| Flank | 53% → 51% | 50% → 50% |
| Pincer | 53% → 51% | 49% → 48% |
| Cap | 60% → 58% | 62% → 57% |

| | 2v2 before → after | 4v4 before → after |
|---|---|---|
| Timeouts | 370 → 337 | 177 → 159 |
| Flameouts | 0 → 0 | 0 → 0 |
| Crashes | 0 → 0 | 4 → 2 |

1. **Nothing broke.** Every plan moved by 6 points or less (a cell is good to about ±7), and fights got a little shorter (4v4 High 179 s → 166 s, Rush 126 s → 112 s).
2. **Spread a little tighter at 4v4:** 40% to 59% (was 35% to 62%); 2v2 42% to 61% (was 38% to 60%). Low gained (35% → 40% at 4v4), Cap and Stack lost.
3. **Cycles:** at 2v2 three (High > Flank > Bracket > High, High > Flank > Pincer > High, Low > Pincer > Bracket > Low), as before but for Bracket in place of Stack; at 4v4 two (High > Pincer > Rush > High, Rush > Flank > Pincer > Rush), was one.
4. **Still open:** Rush and Cap lead, Low trails, and Cap and Flank still draw against themselves.

## Open questions for the vision

1. **What forces a team to commit?** Right now, waiting at home is safe and two waiting teams draw. Options: a shrinking arena, a ground radar that only covers the half you hold, a scored zone, or a draw that counts as a loss for both. Each changes the feel of the game.
