# The standard sim run and report

One JSON file fully defines a 1v1 sim run; `simrun` flies it and writes the same report every time. Specs live in `tools/BalanceHarness/sims/`, reports in `docs/sims/`.

```bash
dotnet run -c Release --project tools/BalanceHarness -- simrun tools/BalanceHarness/sims/rate-radius-free.json --out docs/sims/rate-radius-free.md
dotnet run -c Release --project tools/BalanceHarness -- simrun tools/BalanceHarness/sims/rate-radius-game.json --determinism   # fly it twice, exit 1 unless identical
# --fights 400 for a quick look (about ±5 points); writes the .md and a .json of the same numbers
```

A misspelt key is an error, not a silent default. Anything left out takes the default below, and the report repeats the resolved spec in full, so a report alone is enough to fly the run again. Each run is deterministic from its seeds.

## The balance benchmark

`BalanceHarness -- balance 1000 --out docs/sims/balance-hard.md` flies the game's own bot matches with nothing set. **Two rate jets against two radius jets is the score, 1v1 the check** (owner, 2026-12-30); mixed pairs, one of each jet on both teams, are there too. It reports:

- **Fights won**, against 50/50.
- **Position gained** (`tools/BalanceHarness/PositionGains.cs`), against 70% for each jet in its own circle. Each pair of enemies is read four times a second from the first pass on. A jet is offensive when its nose is 60° or more nearer to the enemy than the enemy's nose is to it, inside 3 km, at four readings in a row (0.75 s). Becoming offensive is a gain; it counts for the kind of turning the two flew while the lead was built: the same way round (two-circle) or opposite ways (one-circle). A gain by the jet that was the last defensive one, however long ago, is an **overturn**. Gains made while the two were not both turning level (one flying straight, or a turn in the vertical) are counted apart, under the tables.
- **Energy**: each jet's energy height at the first pass (in 2v2 the first of any two enemies, for all four jets), the share of it spent 10 and 30 s later (by the jets still flying), and how often its side won when it had spent least or most, in metres. Those thirds count only fights with every jet still flying at 10 s, and show what goes with winning, not what causes it.
- **Early or late**: who wins the fights that end soon after the first pass and those that last. The owner wants a radius jet that cashes in early for a quick kill and a rate jet that saves energy for a long fight.

Fewer than 50 of anything isn't scored.

## The restricted benchmark

`tools/BalanceHarness/sims/balance-benchmark.json` was the standard test of the two jets against the owner's goals (2026-12-22) until 2026-12-30, and is now a side check. The bots that look ahead mostly ignore the set way after the first turn, and setting that turn can change who wins (docs/decisions.md). The goals: 50/50 over all fights, the rate jet wins 70% of two-circle fights, the radius jet 70% of one-circle fights. It flies the game's own 1v1 bot match with Hard bots (since 2026-12-24; Medium in older reports) 3,000 times each way. Every balance run measures all three sets (owner, 2026-12-25):

- **Set to two-circle:** at the first pass both jets are turned the same way round as seen from above, each toward the side the other passed on (across its tail).
- **Set to one-circle:** one jet is turned each way round, so both go to the same side of the pass, nose to nose. Which side is drawn from the seed.
- **Today's game, nothing set (unrestricted):** the same seeds with no steering. This row is scored against 50/50, and shows how often the game goes each way by itself.

The first turn is flown level and hard, until the jet's path has come round 90° (or 8 s). After that the bots fly the fight, but **every turn is set** (`"everyTurn": true`; first turn only until 2026-12-25): each jet keeps going the way round it was given until the end (`BotBrain.SetWay`). It may still cross over to aim with the other jet near its nose, to run, or to miss the ground, a jet or a missile, so about 80% of the turning time is in the set circle; the report gives the share. Not every fight obeys: jets already banked the other way at the pass, or breaking for a missile, go elsewhere, so the benchmark is scored on the fights that went the way they were set (about 95%) and the report gives both numbers.

## The balance picture

With `--out x.md` every run also writes `x.svg`, shown at the top of the results, and `x.png` when it finds Chrome, Chromium or Edge (or `CHROME` names one). For the benchmark it is three bars (owner, 2026-12-28): who wins unrestricted fights, fights restricted to two-circle and fights restricted to one-circle, each against its goal. In any other run each row (controls left out) gets a block of its own, sorted by the first turn.

## Parameters

### Aircraft (`aircraft`)

`jets`: exactly two, each relative to the game's default airframe.

| Key | Default | Meaning |
|---|---|---|
| `name` | | What the report calls it (e.g. `rate jet`) |
| `wing` | 1 | x wing area |
| `thrust` | 1 | x dry and burner thrust |
| `inducedDrag` | 1 | x induced drag factor |
| `extraMass` | 0 | kg on the empty mass |
| `maxG` | 9 | flight computer g limit |
| `missiles` | 4 | carried, when the weapons allow them |

`common`: flight rules both jets obey (off by default, which is the game as it is).

| Key | Default | Meaning |
|---|---|---|
| `departBelowStall` | 0 (off) | pulling hard below this x the 1 g stall speed departs the jet |
| `departSeconds` | 2.5 | a departed jet is unloaded, nose down, this long |
| `slowAlphaFromPa` | 0 (off) | slow-flight alpha cut starts below this dynamic pressure |
| `slowAlphaToPa`, `slowAlphaShare` | 2000, 0.5 | the share of the alpha limit left at that pressure |

The report also measures each jet as flown: mass, wing loading, corner speed, best and sustained turn, top speed.

### Strategy (`strategy`)

`jets`: each bot's plan by jet name (a jet left out flies the default).

| Key | Default | Meaning |
|---|---|---|
| `plan` | `auto` | `auto`: the bot reads the matchup (turns, or slashes when it turns worse and is faster). `slash`: always one pass, run, come back |
| `pull` | `limit` | `limit` (always to the alpha limit), `manage` (holds the sustained turn), `situational` |
| `circle` | `none` | the circle this bot picks at each pass when the restrictions leave it free: `none`, `two`, `one` |
| `rateFight` | false | never below 0.85 x corner speed; unloads and runs to get it back |
| `dryRun` | false | runs out on dry power instead of the burner |
| `punishSlow` | false | keeps a slow jet that points at it on the beam and climbs |

Both bots: `matchupByRate` (true: the turn edge is read from the best turn rate; false: the game's current reading, which takes a higher g limit for a worse turn), `circleReleaseDeg` (90: a chosen circle is held until the nose is this close to the other jet).

### Restrictions (`restrictions`)

| Key | Default | Meaning |
|---|---|---|
| `weapons` | `guns` | `guns` or `full` (guns and missiles) |
| `circle` | `free` | `free` (each bot's own plan), `two-circle` or `one-circle` (both bots pick that circle at every pass) |
| `gunDamage` | the game's (10) | per hit, health 100 (4: 25 hits); the same all the way to 2,000 ft, with nothing beyond; leave it out to follow the game |
| `noHeadOnGunDeg` | 0 (off) | no gun shot while the target's nose is within this of the shooter |
| `fights` | 2000 | per row (±2 points at 95%) |
| `firstSeed` | 10001 | fight k uses seed firstSeed + k |
| `abeamM` | 150-400 | the start: a pass on opposite headings this far apart |
| `altitudeM`, `altitudeJitterM` | 3000-6000, 30 | |
| `entryCornerFactor` | 1.1 | each jet enters at this x its own corner speed (0: both from `entrySpeedMps`, 170-240) |
| `timeLimitS` | none | cut the fight off undecided after this; the game has no time limit (the SAM sites end it) |
| `sixHoldS` | 2 | how long "first to the six" must hold |

`conditions`: the report's rows; each can change `circle`, `weapons` and, with a free circle, each jet's `ownCircle`. Each can also change the rules for its row alone: `departBelowStall`, `departSeconds`, `gunDamage` and `noHeadOnGunDeg` (null keeps the spec's; the values are global, so rows run one after another and each is put back after its row). A row with `"start": "match"` flies the game's own 1v1 bot match instead of the pass start: `MatchSetup.Create` builds each fight (the game's two jets from `AircraftDefs`, the first listed jet standing for the rate jet and the second for the radius jet, the game's bot defaults, two missiles and 300 rounds, the 30 km spawn, the SAM sites and the game's time limit, each team's plan drawn as `OnlineHost` draws it for a team with no people), on the first `fights` seeds from `firstSeed` whose jet draw is one rate jet against one radius jet. The spec's jets, per-jet strategy and the weapons, circle, start and time-limit restrictions do not apply to a match row; the rules do, and `ownCircle` sets that jet's circle pick. `firstTurn` (`one-circle` or `two-circle`, match rows only, not with `ownCircle`) sets the first turn as the benchmark does, and `everyTurn` (with it) every turn after; `circle` and `ownCircle` ask each bot to turn toward or away from the other jet at every pass, which does not reliably give the circle named (a forced one-circle row went one-circle 56% of the time). Its detail adds a seat check (team 0's share, whichever jet it flew), timeouts and SAM-ring kills. A match row has no control. `control` (true) flies every row again with two default jets on the default plan, which should read about 50%. `targets`: pass marks, e.g. the rate jet wins the two-circle row at least 70%. `goals`: what the picture and the benchmark are scored against, `overall` (0.5) and `twoCircle` (0.8) as the first jet's share, `oneCircle` (0.8) as the second's; list the two-circle (rate) jet first.

## The report

Setup (the three parts as tables, then the resolved spec), the jets as flown, then one row per condition and its control:

| Column | Meaning |
|---|---|
| Wins | first jet's share of decided fights, with the 95% interval |
| Ended by the SAMs | share of all fights in which the loser fell to a SAM truck; the only draws are mid-airs (reports from before 2026-12-29 show other draws here) |
| Kills by each jet | gun / missile / ground (the loser flew into the ground fighting it) |
| First clean shot | who first had a gun solution (lead within 2 deg inside 1,100 m) after the first pass with the other jet's nose at least 60 deg away; how many fights had none |
| First gun hit | who first landed a round after the first pass, head-on or not; how many fights had none |
| Turn flown | mean deg/s each jet's path curved in the first 60 s after the first pass, and the circle (m) that makes at its mean speed: set it against the held turn in the table of jets |
| First to the six | who first held the other's six for `sixHoldS` (inside 1,200 m, within 20 deg of the nose and 60 deg of its tail) |
| Head-on gun kills | share of gun kills with the victim's nose within 60 deg of the killer |
| Length | median / mean seconds |
| First turn two-circle | share of decided fights whose first pass went two-circle (same way round for most of the 6 s after it) |
| Same-way turning | share of close-in hard turning spent the same way round (two-circle, but also any tail chase) |

Then pass marks, and per row: kill counts, median time to the first clean shot, the first gun hit and the six, how often the first clean shot went on to win, and the wins split by the circle the first pass went into.
