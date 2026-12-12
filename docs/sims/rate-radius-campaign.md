# Rate vs radius sim campaign: running log

Goal (Michael, 2026-12-12): the sim should show the real-world tradeoffs. Rate jet wins two-circle, radius jet wins one-circle, energy management matters.

Jets (harness only, `tools/BalanceHarness/Jets.cs`):
- **Rate jet:** wing x0.85, thrust x1.4 (fuel flow x1.4), 10.5 g. Best turn 29.6 deg/s at 198 m/s on 390 m; sustained 20.3 deg/s at 220 m/s; top speed 541 m/s.
- **Radius jet:** wing x1.3, induced drag x1.3, +300 kg, thrust x0.8, 6.5 g. Best turn 26.3 deg/s at 128 m/s on 262 m; sustained 14.7 deg/s at 165 m/s.

Method: `circles` mode, 1v1 from a neutral pass (300-900 m abeam, 170-240 m/s, 3-6 km up), 200 fights per line, roughly +/-7 points of noise. "Win" is the rate jet's share of decided fights. "Six first" is the rate jet's share of fights where it was first within 20 deg of nose, inside 1,200 m and within 60 deg of the other's tail. Iterations 1-13 were flown with an env-var probe (`circles` mode) that is not kept; its bot and flight-model knobs are now spec fields of `simrun` (docs/sim-report.md), and iteration 13 reproduces exactly from `tools/BalanceHarness/sims/rate-radius-circles.json`.

## Iteration 0: baseline (bots pull to the limit)
| | full weapons | guns only |
|---|---|---|
| free | 49% | 89% |
| two-circle (first 6 s forced) | 50% | 74% |
| one-circle, the radius jet turns away | 45% | 83% |
| one-circle, the rate jet turns away | 34% | 71% |

## Iteration 1: both hold their best sustained turn (Manage rule, forced turn holds speed)
Full weapons 44/47/46/26%, guns only 79/65/82/53%. No better for the rate jet.

## Iteration 2: control and "six first"
- Standard v Standard, guns: 45-53% win and 50-58% six first in every geometry. The setup is fair.
- The rate jet v the radius jet, guns: the radius jet is first to the six in 93-95% of forced fights, yet the rate jet wins 71-89%. The radius jet gets the position but can't keep it. The rate jet extends and comes back.
- The radius jet at 7.5 g or 8 g out-rates the rate jet at its best (29.8-30.8 deg/s). Raising the radius jet's g removes the tradeoff, so the radius jet stays at 6.5 g.

## Iteration 3: bot bug found, the rate jet was boom-and-zoom all along
`sim/Matchup.cs` reads the turn edge as one over the corner speed, so a **higher g limit reads as a worse turn**. The rate jet (10.5 g) was classed as "turns worse, faster" and flew the slash tactic every fight: one pass, extend, come back. Corrected (best rate = sqrt(n^2-1)/corner speed, switch `MATCHUPRATE=1`), the rate jet stays and turns:
| | full weapons | guns only |
|---|---|---|
| free | 19% | 18% |
| two-circle | 28% | 28% |
| one-circle, the radius jet turns away | 32% | 21% |
| one-circle, the rate jet turns away | 15% | 15% |
Turning with the radius jet, the rate jet loses about 4 in 5 whatever the circle. **Energy management already decides it: the same rate jet wins 89% (guns) by boom-and-zoom and 18% by turning.** Holding its sustained speed (Manage) does not save it: 17%. Fights collapse below about 130 m/s, where the radius jet's big wing out-rates the rate jet's (at 120 m/s: the radius jet 26 deg/s, the rate jet 17).

## Iteration 4: bots pick their circle (`BotStyle.Circle`: two = turn the same way round as the other jet, one = the opposite way)
- v1 (forced level turn while the other jet is >60 deg off the nose): crippled whoever used it.
- v2 (only flips the turn direction, keeps the vertical): Standard mirror 49%, fair. The rate jet v the radius jet, guns, with MATCHUPRATE: both two-circle 47%, both one-circle 54%, the radius jet alone choosing 66-68% for the rate jet, the rate jet alone choosing two-circle 10%. **The choice of circle does not yet move the result the textbook way.** Choosing a direction against the natural pursuit costs the jet that does it.

## Iteration 5: rate-fighter plan for the rate jet (`BotStyle.RateFight`: never below 0.85 x corner, unload and run to 1.05 x, buffet-onset pull near the corner)
Guns: free 18%, two-circle 14%, one-circle 23-25%. With the two-circle choice as well: 4-11%. Full weapons: 21-40%. **No help.**
Trace (seed 5): the rate jet holds 200-220 m/s at 7-8 g on a ~550 m circle. The radius jet slows to 60-120 m/s and sits **inside the rate jet's circle**, pivoting its nose at the rate jet's rate (about 21 deg/s needed; the radius jet makes about 24 deg/s at 90 m/s). The radius jet is on the rate jet's six from 28 s onward. With the circle that small, neither one-circle nor two-circle describes the fight.

## Iteration 6: heavier wings for both (the rate jet wing x0.51, the radius jet x0.78: 357 / 241 kg/m2, closer to real fighters)
The radius jet is still better slow (18 deg/s at 140 m/s against the rate jet's 12). Guns: the rate jet 7-12% turning, 25-33% with the rate-fighter plan. **Higher wing loading alone doesn't create the textbook result.**

## Iteration 7: the rate jet forced to slash (boom-and-zoom), correct matchup
Reproduces the baseline exactly: guns 89/74/83/71%, full weapons 47/52/45/37%. The baseline was this plan all along. With missiles the rate jet's runs end at about even. Unconfirmed guess: running on the burner in front of a heat seeker.

## Where it stands (after iteration 7)
- Energy management matters: the rate jet turning 18%, the rate jet boom-and-zoom 89% (guns).
- Radius jet wins any fight that gets slow, whatever the circle: it pivots inside the rate jet's circle.
- Two-circle vs one-circle has not shown the textbook effect in any setup tried.

## Iteration 8: energy fighter against missiles (Michael chose: both, energy first)
Why the rate jet's boom-and-zoom only broke even with missiles: the radius jet fired 323 of its 439 missiles at the rate jet's **tail** while the rate jet ran out on the burner, which is what the rear-aspect seekers want. The rate jet's own shots were mostly front and beam aspect, so they rarely hit. The rate jet died to missiles 89 times, the radius jet 54.
- Running on dry power (a quarter of the heat): 14%. Too slow, gets caught.
- Running further (ExtendRange 6-8 km): about 52%, no change.
- **Running across the radius jet's line of sight instead of away (`BotSlashRunAngle` 120 -> 60-90 deg: the radius jet kept on the beam):** free fight 63-69% with full weapons (65% at 90 deg); guns only 78%. A Standard mirror at 90 deg reads 52%, so the setup is still fair.
- A steeper zoom (0.9) or a flatter one (0.3): worse.
**Energy fighter now wins with full weapons: about 65% free, by running on the beam rather than away.** The forced opening still matters: the rate jet at 49-53% when two-circle, 28-36% when it turns away first.

## Iteration 9: slow-flight penalty (`SimConfig.SlowAlpha*`: the flight computer's alpha limit shrinks below Q1 Pa, down to Share of it at Q0)
Bots turn and fight (no slashing, MATCHUPRATE on). Turning baseline with guns: the rate jet 18%.
- Q1 8,000-16,000 Pa, share 0.5 / 0.35: the rate jet 27-42% (free fight).
- Q1 12,000, share 0.35-0.2, both bots picking the same circle (400 fights): two-circle 58-63%, one-circle 50-53% (guns). Full weapons: two 57-63%, one 64-71%.
- Q1 5,000 / Q0 1,500 / share 0.2 (penalty only well below the radius jet's corner): two 49%, one 52%. No split.
- **Q1 7,000 / Q0 2,000 / share 0.2 (400 fights):** guns: two-circle **58%**, one-circle **49%**, free 43%. Full weapons: two 58%, one 68%. Standard mirror control: 53% both ways (fair).
- Same with the radius jet at 7 g: 53% / 53%. No split.
**First sign of the textbook split, with guns only: the rate jet does about 9 points better two-circle than one-circle (about 2.5 sigma).** But it needs the penalty to reach up to the radius jet's own corner speed (7,000 Pa is about 130 m/s at 4 km), which also takes away the radius jet's best turn. The radius jet still doesn't *win* one-circle. With missiles the split reverses: one-circle favours the rate jet, cause not checked.

## Next ideas
- Make one-circle favour the radius jet: look at how the nose-to-nose meetings go (who points first, and whether head-on missiles decide it).
- A slow-flight cost that leaves the radius jet's corner alone but stops it sitting slow inside the circle: thrust falling off more steeply at low speed, or a sink-rate cost, instead of an alpha cut.

## Iteration 10: standard report (Michael's format)
Setup: corrected matchup, slow-flight penalty (Q1 7,000 / Q0 2,000 / share 0.2), both bots told to fight the named circle (`BotCircleOff` 15 deg), bots pull to the limit, 400 fights per condition. "First shot" = first to have the gun lead within 2 deg inside 1,100 m, or a full missile tone in range. "Held" = share of the close-in fight time (inside 3 km) the jets actually spent turning in that circle.

| Condition | Rate jet wins | Rate jet kills (gun / missile) | Radius jet kills (gun / missile) | First shot: rate / radius | Held |
|---|---|---|---|---|---|
| Two-circle, full weapons | 64% | 119 / 137 | 62 / 81 | 58% / 42% | 67% |
| One-circle, full weapons | 63% | 71 / 177 | 67 / 78 | 63% / 37% | 53% |
| Two-circle, guns only | 68% | 269 / - | 121 / - | 61% / 39% | 69% |
| One-circle, guns only | 62% | 244 / - | 151 / - | 64% / 36% | 51% |

Reading: with this penalty, the rate jet wins both circles and gets the first shot in both. One-circle is only held about half the time, so the bots' one-circle rule is too weak to call those rows a true one-circle fight. Earlier, without the penalty, the radius jet won free fights 82-85% (guns), and those fights were 82% two-circle by this measure.

## Paused for review (2026-12-12)
An independent review is out: https://claude.ai/artifact/3e1uvoZgFdx3UZzsiJqVzA. Its main points:
- The slow-flight penalty isn't the lever; the circle-forcing rule is.
- Fix the test before tuning: a close pass with each jet at its own corner speed, two start heights, and 2,000 fights per row.
- Drop the penalty, and don't strengthen the one-circle hold.
- The radius jet has no sustained radius edge (414 m against 344 m).

It also proposes pass/fail checks, with 60% meaning a clear win. The next iteration waits for Michael's read of the review.

## Round 2 (target set by Michael: each jet wins its own circle 70/30)
New test, following the review: pass 50-150 m abeam, each jet enters at 1.1 x its own corner speed (rate jet 218 m/s, radius jet 141), 3-6 km up, seeds from 10,001, 2,000 fights per row, guns only, no slow-flight penalty, corrected matchup. Circle rule v3 (`two-once` / `one-once`): at each pass each bot picks its way round (two-circle = toward the side the other jet passed on, one-circle = away), holds it until its nose is back within 90 deg (`BotCircleRelease`), then fights normally. "First six" = first to hold the other's six for 2 s.

### Iteration 11: baseline and one-knob sweep
| Condition | Rate jet wins | Draws | Kills gun: rate / radius | First to hold six (rate jet share; none) | Head-on gun kills |
|---|---|---|---|---|---|
| Two-circle | **33%** (fail) | 0% | 668 / 1,330 | 17% (1,097 none) | 22% |
| One-circle | 23% (radius jet **77%**, pass) | 0% | 460 / 1,530 | 19% (1,118 none) | 38% |
| Control, Standard mirror, two / one | 49% / 48% | 1% | - | 50% / 46% | 11% / 17% |

Sweep (rate jet two-circle % / radius jet one-circle %): base 33/77; start 1.2-2.4 km 49/64; 5-6 km 31/76; rate jet Manage 32/81; RateFight 36/76; Situational 37/78; radius jet induced drag x1.7 41/72, x2.2 53/58; radius jet thrust x0.7 39/73, x0.6 46/68; release angle 45: 41/62, 20: 45/41, 135: 36/65; slow-flight cost (Q1 2,500 / 4,000 / 7,000 Pa) 37/75, 50/66, 55/61; no re-merge 33/79; no re-merge or jink 36/62; rate jet holds its circle to 20 deg 5/77; radius jet holds to 20 deg 33/26.

**Every knob trades one row for the other: the two results always add up to 110-116. 70/30 needs 140.** Nothing tried so far widens the gap between the circles; it only moves the balance.

Trace (two-circle, seed 10,003): the radius jet pulls round in 6-8 s and slows to **35-53 m/s**, pivoting its nose onto the rate jet at 1.5-2 km. Its 1 g stall speed there is about 48 m/s. The rate jet, at 175 m/s, is still 136 deg off. Then the radius jet dives for speed (losing 900 m) and meets the rate jet nose to nose. The radius jet holds the six first in 83% of decided two-circle fights. Its pivot below stall speed beats the rate jet's sustained turn in either circle.

### Iteration 12: departure below stall speed, a rate-jet plan for a slow jet, head-on shots, gun lethality
Same test as iteration 11; each line is rate jet two-circle % / radius jet one-circle % (sum in brackets).
- **Departure** (`DepartSpeed`: pulling hard below that x the 1 g stall speed, the jet unloads for `DepartTime` s, nose down, no pull answered): 1.0 x: 36/76 (112); 1.2: 39/73 (112); 1.5: 54/64 (118); 1.5 for 5 s: 58/63 (121); 1.5 for 8 s: 69/53 (122); 2.0: 67/45 (112). Position now splits the textbook way: first to hold the six, two-circle rate jet 74%, one-circle radius jet 67%.
- **Rate-jet plan** (`PunishSlow`: a slow jet pointing at it from outside gun range is kept on the beam while the rate jet climbs): 29/82 and 28/86. Worse: it hands over the initiative.
- **No head-on gun shots** (`BotNoHeadOn` 45-60 deg): sum unchanged (121), shifts toward the radius jet.
- **Deadlier gun** (`GunDef.Damage` 25 -> 50 / 100: 2 hits / 1 hit), with departure 1.5 for 5 s: 72/55 (127), 76/51 (127); plus no head-on at 45 deg: 71/57 (128).
- Tuning departure with damage 100 and no head-on: 1.2: 54/69 (123); 1.3: 60/64 (124); **1.4: 65/61 (126)**.

Best balanced setup so far (departure 1.4 x stall for 5 s, gun damage 100, no head-on gun shots inside 45 deg), 2,000 fights:
| Condition | Rate jet wins | Draws | Gun kills rate / radius | First to hold six (rate jet share) | Head-on gun kills |
|---|---|---|---|---|---|
| Two-circle | **65%** | 0% | 1,292 / 689 | 68% | 20% |
| One-circle | 39% (radius jet **61%**) | 0% | 780 / 1,208 | 34% (radius 66%) | 22% |
| Control, two / one | 49% / 48% | 0% | - | 47% / 46% | 9% / 12% |

**The split now runs the right way in both rows, at about 65/61. The ceiling has moved from about 113 to about 127, still short of 140.** What widened it: departure (the radius jet can't pivot below stall speed) and a gun that kills on the first good burst (position decides sooner).

### Iteration 13: 70/30 met
Starting from iteration 12's best setup, one knob at a time: entry 1.0 x corner 59/59; 1.3 x 56/63; circle release 45 deg 57/56, 135 deg 81/19; departure 3 s 62/62; **pass 150-400 m abeam: 71/73**.

**Passing setup:** rate jet and radius jet as listed at the top; corrected matchup; departure below 1.4 x the 1 g stall speed for 5 s; gun damage 100 (one good burst kills); no gun shot while the target's nose is within 45 deg; pass 150-400 m abeam; each jet enters at 1.1 x its own corner speed; bots pick their circle once per pass; 2,000 fights per row.
| Condition | Rate jet wins | Draws | Kills rate jet (gun / missile) | Kills radius jet (gun / missile) | First to hold six 2 s | Head-on gun kills |
|---|---|---|---|---|---|---|
| Two-circle, guns | **71%** | 0% | 1,418 / - | 575 / - | rate jet 86% | 14% |
| One-circle, guns | 27% (radius jet **73%**) | 0% | 527 / - | 1,457 / - | radius jet 77% | 23% |
| Two-circle, guns, fresh seeds (50,001+) | **73%** | 0% | 1,449 / - | 546 / - | rate jet 85% | 15% |
| One-circle, guns, fresh seeds | 24% (radius jet **76%**) | 0% | 477 / - | 1,515 / - | radius jet 81% | 24% |
| Two-circle, full weapons | **79%** | 0% | 959 / 624 | 317 / 98 | rate jet 90% | 15% |
| One-circle, full weapons | 21% (radius jet **79%**) | 0% | 214 / 196 | 834 / 755 | radius jet 82% | 24% |
| Control, Standard mirror, two / one | 50% / 49% | 0% | - | - | 49% / 48% | 11% / 10% |

Robustness (rate jet two-circle / radius jet one-circle): start 1.5-2.5 km: 71/72 (pass); 4.5-5.5 km: 70/76 (pass); **equal entry speeds (both 170-240 m/s): 34/57 (fail)**. The rate jet needs to enter at its own, higher corner speed.

Not yet checked: free choice (each bot picks the circle that suits it, review check D1). Everything is harness-only; the game is unchanged. Departure, the 4x gun damage and no head-on snapshots would each change how the game feels if adopted.

## Iteration 14: the standard report, and the free fight
From here every run is a spec file and a standard report (docs/sim-report.md). Iteration 13 reruns to the fight: [rate-radius-circles.md](rate-radius-circles.md). The same setup with no circle rule: [rate-radius-free.md](rate-radius-free.md).
- **Free, neither bot picks a circle:** the rate jet wins 70% (guns), 78% (full weapons). 98% of first passes go two-circle on their own, the rate jet's fight, and the radius jet never gets the one-circle fight it needs.
- **Free, each bot picks its own circle at every pass** (rate jet two, radius jet one): 50% (guns), 56% (full). Half the first passes go each way, and each jet wins the one that suits it: rate jet 69% of two-circle starts, radius jet 68% of one-circle starts (guns); 76% / 63% with missiles.
- So the tradeoff holds in a free fight once each side flies for its own circle: who wins the first turn wins the fight about 70/30.

## Iteration 15: the game as shipped (#172)
Every row is the game's own 1v1 bot match, built by `MatchSetup.Create` (`simrun` rows with `"start": "match"`): `AircraftDefs`' rate jet against its radius jet, 30 km apart, two missiles and 300 rounds each, the SAM ring, a team plan drawn per side, bot defaults. 2,000 fights a row on the first 2,000 seeds from 10,001 whose jet draw is one of each (up to seed 13,997); every row flies the same seeds. Report: [rate-radius-game.md](rate-radius-game.md). Each rule row adds one iteration 13 rule to the game as shipped (no departure, gun 25, head-on shots allowed, no circle picks).

| Row | Rate jet wins (of decided) | Change from M | Timeouts | Median length s |
|---|---|---|---|---|
| **M**: the game as shipped | **29% ±2** | | 27 | 149 |
| M+: departure 1.4x/5 s, gun 100, no head-on inside 45° | 41% ±2 | +11.5 ±3.0 | 29 | 130 |
| M-depart: departure 1.4x stall for 5 s | 38% ±2 | +8.7 ±2.9 | 36 | 142 |
| M-gun: gun damage 100 | 47% ±2 | **+17.5 ±3.0** | 10 | 93 |
| M-headon: no head-on gun shots inside 45° | 21% ±2 | -7.5 ±2.7 | 41 | 169 |
| M-circle: each bot picks its own circle (rate two, radius one) | 38% ±2 | +9.0 ±2.9 | 15 | 124 |

(Changes are unpaired, ±95% from the two rows' own intervals; the rows share seeds, so the paired interval would be tighter.)

- **Seat check:** team 0 wins 50% ±2 of decided fights over row M, whichever jet it flew (49-52% in every row). The seats are fair; the share is the jets'.
- **Verdict on M, by the bands fixed before the run** (balanced 45-55%, tilted 55-65%, decided over 65%, the whole 95% interval inside the band): **decided for the radius jet**. It wins 71% (69-73%) of decided 1v1s as the game builds them.
- **Why:** 65% of M's first passes go one-circle (1,286 of 1,966 decided), the radius jet's fight, and it wins 83% of those; the rate jet wins only 26% even of the two-circle starts. The radius jet is first to the six in 89% of the fights where someone gets there. With head-on gun shots allowed and the bots picking no circle, the game's merge from 30 km hands the radius jet the fight it wants.
- **The rule that moves M most is the gun:** 100 damage alone brings the rate jet to 47% ±2 (+17.5), on the line between balanced and tilted, and halves the median match (93 s). Departure (+8.7) and circle picks (+9.0) each help the rate jet about half as much; no head-on gun shots, alone, makes it worse (-7.5: 21%). All four together (M+) give 41% ±2: tilted to the radius jet, less than the gun alone, because the head-on rule takes back part of what the others give.
- Not shown: a person flying (a shipped 1v1 is a person against a bot), team fights (#173), and how these compare with the pass-start numbers of iterations 13 and 14 (different start, jets carry missiles, no circle rule).
- Iteration 13 and 14's reports are re-flown in the same PR: `main` no longer wrote them byte for byte since the mid-air hulls (#156), and every share moved by at most a point (iteration 13's two-circle row: 1,420 / 574 fights, was 1,418 / 575; the free own-circle guns row 51%, was 50%). Their conclusions stand.
