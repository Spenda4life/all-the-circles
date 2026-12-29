# Sim report: Balance benchmark

The game's own 1v1 bot match, rate jet against radius jet. In the first two rows every turn is set to one kind of fight: from the first pass each jet goes the set way round until the end. The third row sets nothing: today's game as it is, and how often it goes each way by itself.

## Setup

### Aircraft

| Jet | Wing area | Thrust | Induced drag | Extra mass kg | Extra burner boost | g limit | Missiles |
|---|---|---|---|---|---|---|---|
| rate jet | the game's own (sim/flight/JetAero.cs) | | | | | 10.5 | 2 |
| radius jet | the game's own (sim/flight/JetAero.cs) | | | | | 6.5 | 2 |

Both jets: departure off; slow-flight alpha cut off.

### Strategy

| Jet | Plan | Pull | Own circle (when free) | Rate fight | Dry run | Punish slow |
|---|---|---|---|---|---|---|
| rate jet | auto | limit | none | no | no | no |
| radius jet | auto | limit | none | no | no | no |

Both bots: matchup read from the best turn rate; a chosen circle is held until the nose is within 90 deg.

### Restrictions

- Rows: Set to two-circle (match start, every turn set to two-circle); Set to one-circle (match start, every turn set to one-circle); Today's game, nothing set (match start)
- Gun damage 4 a hit (25 hits kill); head-on gun shots allowed.
- Start: opposite headings 150-400 m abeam, 3000-6000 m up (±30 m each), entry 1.1 x each jet's own corner speed.
- 3,000 fights a row, seeds from 10001; no time limit: the SAM sites end what the jets don't.
- Match rows (start: match) are the game's own 1v1 bot match, built by `MatchSetup.Create`: `AircraftDefs`' rate jet (flown as rate jet) against its radius jet (as radius jet), the game's bot defaults (`BotStyle.Full`), two missiles each and rounds, its spawn 30 km apart, no time limit, the SAM sites, and each team's plan drawn as `OnlineHost` draws it for a team with no people. The spec's jets, per-jet strategy and the weapons, circle, start and time-limit restrictions do not apply to them; the flight and gun rules, the matchup reading and the circle release do, with each row's overrides, and `ownCircle` sets that jet's circle pick.

<details><summary>Spec file (resolved)</summary>

```json
{
  "name": "Balance benchmark",
  "notes": "The game\u0027s own 1v1 bot match, rate jet against radius jet. In the first two rows every turn is set to one kind of fight: from the first pass each jet goes the set way round until the end. The third row sets nothing: today\u0027s game as it is, and how often it goes each way by itself.",
  "aircraft": {
    "common": {
      "departBelowStall": 0,
      "departSeconds": 2.5,
      "slowAlphaFromPa": 0,
      "slowAlphaToPa": 2000,
      "slowAlphaShare": 0.5
    },
    "jets": [
      {
        "name": "rate jet",
        "game": "RateJet",
        "wing": 1,
        "thrust": 1,
        "inducedDrag": 1,
        "extraMass": 0,
        "extraBoost": 0,
        "maxG": 10.5,
        "missiles": 2
      },
      {
        "name": "radius jet",
        "game": "RadiusJet",
        "wing": 1,
        "thrust": 1,
        "inducedDrag": 1,
        "extraMass": 0,
        "extraBoost": 0,
        "maxG": 6.5,
        "missiles": 2
      }
    ]
  },
  "strategy": {
    "matchupByRate": true,
    "circleReleaseDeg": 90,
    "jets": {
      "rate jet": {
        "plan": "auto",
        "pull": "limit",
        "circle": "none",
        "rateFight": false,
        "dryRun": false,
        "punishSlow": false
      },
      "radius jet": {
        "plan": "auto",
        "pull": "limit",
        "circle": "none",
        "rateFight": false,
        "dryRun": false,
        "punishSlow": false
      }
    }
  },
  "restrictions": {
    "weapons": "full",
    "circle": "free",
    "gunDamage": 4,
    "noHeadOnGunDeg": 0,
    "fights": 3000,
    "firstSeed": 10001,
    "abeamM": [
      150,
      400
    ],
    "altitudeM": [
      3000,
      6000
    ],
    "altitudeJitterM": 30,
    "entryCornerFactor": 1.1,
    "entrySpeedMps": [
      170,
      240
    ],
    "sixHoldS": 2
  },
  "conditions": [
    {
      "label": "Set to two-circle",
      "circle": "free",
      "weapons": "full",
      "start": "match",
      "firstTurn": "two-circle",
      "everyTurn": true
    },
    {
      "label": "Set to one-circle",
      "circle": "free",
      "weapons": "full",
      "start": "match",
      "firstTurn": "one-circle",
      "everyTurn": true
    },
    {
      "label": "Today\u0027s game, nothing set",
      "circle": "free",
      "weapons": "full",
      "start": "match",
      "everyTurn": false
    }
  ],
  "control": false,
  "targets": [],
  "goals": {
    "overall": 0.5,
    "twoCircle": 0.7,
    "oneCircle": 0.7
  }
}
```

</details>

## Jets as flown (4,000 m, full burner)

| Jet | Mass kg | Wing loading kg/m2 | g limit | Corner m/s | Best turn deg/s | Sustained deg/s at m/s | Top speed m/s |
|---|---|---|---|---|---|---|
| rate jet | 11607 | 309 | 10.5 | 238 | 24.7 | 19.0 at 285 | 700 |
| radius jet | 11982 | 197 | 6.5 | 149 | 24.2 | 14.8 at 200 | 374 |

## Results

![Balance against the goals](balance-benchmark.svg)

Each row is 3,000 fights: the first 3,000 seeds from 10001 whose jet draw is one rate jet against one radius jet (up to seed 15974). Shares are of decided fights unless marked; ± is the 95% interval.

| Condition | rate jet wins | Ended by the SAMs | Kills by rate jet: gun / missile / ground | Kills by radius jet: gun / missile / ground | First clean shot: rate jet / radius jet / none | First gun hit: rate jet / radius jet / none | Turn flown, deg/s on m: rate jet / radius jet | First to the six: rate jet / radius jet / none | Head-on gun kills | Length s, median / mean | First turn two-circle | Same-way turning |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Set to two-circle | **71%** ±2 | 29% | 682 / 791 / 66 | 216 / 379 / 7 | 81% / 19% / 289 | 73% / 27% / 362 | 13.4 / 12.8 on 1073 / 537 | 57% / 43% / 921 | 22% | 265 / 273 | 89% | 70% |
| Set to one-circle | **46%** ±2 | 46% | 95 / 291 / 147 | 429 / 636 / 22 | 45% / 55% / 519 | 24% / 76% / 138 | 16.6 / 14.4 on 689 / 473 | 21% / 79% / 1478 | 42% | 407 / 357 | 10% | 28% |
| Today's game, nothing set | **57%** ±2 | 28% | 323 / 784 / 74 | 449 / 531 / 7 | 50% / 50% / 405 | 51% / 49% / 278 | 14.2 / 13.0 on 822 / 526 | 34% / 66% / 912 | 18% | 258 / 274 | 54% | 58% |

## Benchmark

In the set fights both bots go the set way round for the whole fight. They are scored on the fights whose first turn went the way it was set. Unrestricted is the row with nothing set.

| Fights | rate jet wins | Goal | Ended by the SAMs | Went as set, of decided | rate jet wins, went as set or not | Turning time in the set circle |
|---|---|---|---|---|---|---|
| Unrestricted | **57%** ±2 | 50% | 28% | | 57% | |
| Two-circle | **73%** ±2 | 70% | 29% | 88% (2,645) | 71% | 70% |
| One-circle | **45%** ±2 | 30% | 46% | 89% (2,655) | 46% | 72% |

## Detail by row

**Set to two-circle**: rate jet 2126, radius jet 874, ended by the SAMs 856. The longest took 553 s.
- Kills: rate jet gun 682, missile 791, ground 66, collision 3, arena 584; radius jet gun 216, missile 379, ground 7, arena 272.
- First clean shot a median 44 s after the first pass, first gun hit 35 s; whoever had the first clean shot won 71% of the 2711 decided fights with one. First to the six a median 152 s into the match. Match length median 265 s, mean 273 s.
- The kill comes a median 217 s into the match when rate jet wins (middle half 118 to 408), 345 s when radius jet wins (226 to 426). The first pass is at a median 69 s.
- Wins by the circle the first pass went into: two-circle 2645 decided fights, rate jet wins 73%; one-circle 314, radius jet wins 46%; no clear first turn 41.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew.
- Kills by the SAM sites: rate jet 584, radius jet 272; collisions 3.


**Set to one-circle**: rate jet 1394, radius jet 1606, ended by the SAMs 1376. The longest took 552 s.
- Kills: rate jet gun 95, missile 291, ground 147, collision 4, arena 857; radius jet gun 429, missile 636, ground 22, arena 519.
- First clean shot a median 65 s after the first pass, first gun hit 16 s; whoever had the first clean shot won 54% of the 2481 decided fights with one. First to the six a median 251 s into the match. Match length median 407 s, mean 357 s.
- The kill comes a median 413 s into the match when rate jet wins (middle half 366 to 433), 390 s when radius jet wins (250 to 429). The first pass is at a median 69 s.
- Wins by the circle the first pass went into: two-circle 304 decided fights, rate jet wins 56%; one-circle 2655, radius jet wins 55%; no clear first turn 41.
- Seat check: team 0 wins 48% ±2 of decided fights, whichever jet it flew.
- Kills by the SAM sites: rate jet 857, radius jet 519; collisions 4.


**Today's game, nothing set**: rate jet 1722, radius jet 1278, ended by the SAMs 832. The longest took 515 s.
- Kills: rate jet gun 323, missile 784, ground 74, arena 541; radius jet gun 449, missile 531, ground 7, arena 291.
- First clean shot a median 50 s after the first pass, first gun hit 28 s; whoever had the first clean shot won 57% of the 2595 decided fights with one. First to the six a median 164 s into the match. Match length median 258 s, mean 274 s.
- The kill comes a median 277 s into the match when rate jet wins (middle half 165 to 417), 229 s when radius jet wins (144 to 409). The first pass is at a median 69 s.
- Wins by the circle the first pass went into: two-circle 1594 decided fights, rate jet wins 56%; one-circle 1363, radius jet wins 42%; no clear first turn 43.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew.
- Kills by the SAM sites: rate jet 541, radius jet 291; collisions 0.


## Definitions

- **Wins**: share of decided fights (a fight ends when one jet dies; if both die at once, the one hurt less before that wins, then the one with more energy).
- **Kill type**: how the loser died. Ground: flew into the ground or sea while fighting the winner.
- **First clean shot**: first jet after the first pass to have a gun solution (gun lead within 2 deg, inside 1,100 m) with the other jet's nose at least 60 deg off it.
- **First gun hit**: first jet to land a round after the first pass, head-on or not.
- **Turn flown**: how fast each jet's path really curved in the first 60 s after the first pass, straight flying included, and the circle that makes at its mean speed. Set it against the held turn in the table of jets.
- **First to the six**: first jet to hold the other's six for 2 s (inside 1,200 m, other jet within 20 deg of the nose, us within 60 deg of its tail).
- **Head-on gun kills**: gun kills where the victim's nose pointed within 60 deg of the killer.
- **First turn two-circle**: of the decided fights, the share whose first pass went into a two-circle fight (both jets turning the same way round for most of the 6 s after the pass); the rest went one-circle. The detail splits the wins by it.
- **Same-way turning**: of all the time inside 3 km with both jets turning hard, the share turning the same way round. That is two-circle, but also any tail chase, so it reads high even in one-circle rows.
