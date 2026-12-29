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
| radius jet | 11982 | 187 | 6.5 | 145 | 24.9 | 15.3 at 200 | 365 |

## Results

![Balance against the goals](balance-benchmark.svg)

Each row is 3,000 fights: the first 3,000 seeds from 10001 whose jet draw is one rate jet against one radius jet (up to seed 15974). Shares are of decided fights unless marked; ± is the 95% interval.

| Condition | rate jet wins | Ended by the SAMs | Kills by rate jet: gun / missile / ground | Kills by radius jet: gun / missile / ground | First clean shot: rate jet / radius jet / none | First gun hit: rate jet / radius jet / none | Turn flown, deg/s on m: rate jet / radius jet | First to the six: rate jet / radius jet / none | Head-on gun kills | Length s, median / mean | First turn two-circle | Same-way turning |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Set to two-circle | **64%** ±2 | 31% | 764 / 637 / 63 | 322 / 262 / 13 | 79% / 21% / 303 | 71% / 29% / 303 | 13.8 / 13.1 on 1038 / 494 | 55% / 45% / 967 | 20% | 272 / 278 | 89% | 71% |
| Set to one-circle | **38%** ±2 | 48% | 129 / 253 / 124 | 702 / 331 / 21 | 41% / 59% / 515 | 21% / 79% / 180 | 16.6 / 14.6 on 684 / 452 | 19% / 81% / 1404 | 40% | 418 / 351 | 10% | 30% |
| Today's game, nothing set | **50%** ±2 | 36% | 389 / 497 / 66 | 628 / 322 / 9 | 46% / 54% / 338 | 48% / 52% / 209 | 14.5 / 13.2 on 801 / 502 | 29% / 71% / 760 | 21% | 316 / 299 | 50% | 59% |

## Benchmark

In the set fights both bots go the set way round for the whole fight. They are scored on the fights whose first turn went the way it was set. Unrestricted is the row with nothing set.

| Fights | rate jet wins | Goal | Ended by the SAMs | Went as set, of decided | rate jet wins, went as set or not | Turning time in the set circle |
|---|---|---|---|---|---|---|
| Unrestricted | **50%** ±2 | 50% | 36% | | 50% | |
| Two-circle | **67%** ±2 | 70% | 31% | 85% (2,559) | 64% | 71% |
| One-circle | **34%** ±2 | 30% | 48% | 86% (2,588) | 38% | 70% |

## Detail by row

**Set to two-circle**: rate jet 1921, radius jet 1079, ended by the SAMs 935. The longest took 496 s.
- Kills: rate jet gun 764, missile 637, ground 63, collision 3, arena 454; radius jet gun 322, missile 262, ground 13, collision 1, arena 481.
- First clean shot a median 40 s after the first pass, first gun hit 34 s; whoever had the first clean shot won 70% of the 2697 decided fights with one. First to the six a median 152 s into the match. Match length median 272 s, mean 278 s.
- The kill comes a median 212 s into the match when rate jet wins (middle half 118 to 403), 395 s when radius jet wins (225 to 437). The first pass is at a median 69 s.
- Wins by the circle the first pass went into: two-circle 2559 decided fights, rate jet wins 67%; one-circle 326, radius jet wins 63%; no clear first turn 115.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew.
- Kills by the SAM sites: rate jet 454, radius jet 481; collisions 4.


**Set to one-circle**: rate jet 1130, radius jet 1870, ended by the SAMs 1434. The longest took 517 s.
- Kills: rate jet gun 129, missile 253, ground 124, collision 1, arena 623; radius jet gun 702, missile 331, ground 21, collision 5, arena 811.
- First clean shot a median 63 s after the first pass, first gun hit 15 s; whoever had the first clean shot won 60% of the 2485 decided fights with one. First to the six a median 258 s into the match. Match length median 418 s, mean 351 s.
- The kill comes a median 426 s into the match when rate jet wins (middle half 301 to 443), 409 s when radius jet wins (254 to 442). The first pass is at a median 69 s.
- Wins by the circle the first pass went into: two-circle 297 decided fights, rate jet wins 52%; one-circle 2588, radius jet wins 66%; no clear first turn 115.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew.
- Kills by the SAM sites: rate jet 623, radius jet 811; collisions 6.


**Today's game, nothing set**: rate jet 1492, radius jet 1508, ended by the SAMs 1087. The longest took 486 s.
- Kills: rate jet gun 389, missile 497, ground 66, collision 1, arena 539; radius jet gun 628, missile 322, ground 9, collision 1, arena 548.
- First clean shot a median 49 s after the first pass, first gun hit 26 s; whoever had the first clean shot won 56% of the 2662 decided fights with one. First to the six a median 169 s into the match. Match length median 316 s, mean 299 s.
- The kill comes a median 310 s into the match when rate jet wins (middle half 175 to 429), 319 s when radius jet wins (167 to 432). The first pass is at a median 69 s.
- Wins by the circle the first pass went into: two-circle 1429 decided fights, rate jet wins 47%; one-circle 1454, radius jet wins 50%; no clear first turn 117.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew.
- Kills by the SAM sites: rate jet 539, radius jet 548; collisions 2.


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
