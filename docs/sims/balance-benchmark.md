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
| Set to two-circle | **64%** ±2 | 34% | 764 / 577 / 53 | 311 / 262 / 9 | 79% / 21% / 279 | 71% / 29% / 311 | 13.8 / 13.2 on 1032 / 490 | 52% / 48% / 969 | 21% | 283 / 284 | 88% | 71% |
| Set to one-circle | **39%** ±2 | 51% | 116 / 258 / 103 | 597 / 347 / 34 | 40% / 60% / 476 | 23% / 77% / 204 | 16.6 / 14.6 on 688 / 448 | 20% / 80% / 1331 | 32% | 423 / 352 | 11% | 31% |
| Today's game, nothing set | **49%** ±2 | 38% | 352 / 473 / 87 | 615 / 323 / 12 | 46% / 54% / 331 | 48% / 52% / 212 | 14.5 / 13.3 on 796 / 495 | 27% / 73% / 783 | 20% | 319 / 301 | 52% | 59% |

## Benchmark

In the set fights both bots go the set way round for the whole fight. They are scored on the fights whose first turn went the way it was set. Unrestricted is the row with nothing set.

| Fights | rate jet wins | Goal | Ended by the SAMs | Went as set, of decided | rate jet wins, went as set or not | Turning time in the set circle |
|---|---|---|---|---|---|---|
| Unrestricted | **49%** ±2 | 50% | 38% | | 49% | |
| Two-circle | **67%** ±2 | 70% | 34% | 85% (2,556) | 64% | 71% |
| One-circle | **35%** ±2 | 30% | 51% | 86% (2,569) | 39% | 69% |

## Detail by row

**Set to two-circle**: rate jet 1932, radius jet 1068, ended by the SAMs 1021. The longest took 493 s.
- Kills: rate jet gun 764, missile 577, ground 53, collision 2, arena 536; radius jet gun 311, missile 262, ground 9, collision 1, arena 485.
- First clean shot a median 40 s after the first pass, first gun hit 34 s; whoever had the first clean shot won 69% of the 2721 decided fights with one. First to the six a median 149 s into the match. Match length median 283 s, mean 284 s.
- The kill comes a median 222 s into the match when rate jet wins (middle half 120 to 419), 410 s when radius jet wins (222 to 440). The first pass is at a median 69 s.
- Wins by the circle the first pass went into: two-circle 2556 decided fights, rate jet wins 67%; one-circle 336, radius jet wins 61%; no clear first turn 108.
- Seat check: team 0 wins 51% ±2 of decided fights, whichever jet it flew.
- Kills by the SAM sites: rate jet 536, radius jet 485; collisions 3.


**Set to one-circle**: rate jet 1172, radius jet 1828, ended by the SAMs 1542. The longest took 514 s.
- Kills: rate jet gun 116, missile 258, ground 103, arena 695; radius jet gun 597, missile 347, ground 34, collision 3, arena 847.
- First clean shot a median 58 s after the first pass, first gun hit 16 s; whoever had the first clean shot won 60% of the 2524 decided fights with one. First to the six a median 235 s into the match. Match length median 423 s, mean 352 s.
- The kill comes a median 427 s into the match when rate jet wins (middle half 307 to 444), 418 s when radius jet wins (234 to 443). The first pass is at a median 69 s.
- Wins by the circle the first pass went into: two-circle 323 decided fights, rate jet wins 57%; one-circle 2569, radius jet wins 65%; no clear first turn 108.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew.
- Kills by the SAM sites: rate jet 695, radius jet 847; collisions 3.


**Today's game, nothing set**: rate jet 1483, radius jet 1517, ended by the SAMs 1136. The longest took 497 s.
- Kills: rate jet gun 352, missile 473, ground 87, collision 1, arena 570; radius jet gun 615, missile 323, ground 12, collision 1, arena 566.
- First clean shot a median 47 s after the first pass, first gun hit 27 s; whoever had the first clean shot won 56% of the 2669 decided fights with one. First to the six a median 166 s into the match. Match length median 319 s, mean 301 s.
- The kill comes a median 317 s into the match when rate jet wins (middle half 180 to 431), 320 s when radius jet wins (166 to 434). The first pass is at a median 69 s.
- Wins by the circle the first pass went into: two-circle 1492 decided fights, rate jet wins 46%; one-circle 1400, radius jet wins 49%; no clear first turn 108.
- Seat check: team 0 wins 49% ±2 of decided fights, whichever jet it flew.
- Kills by the SAM sites: rate jet 570, radius jet 566; collisions 2.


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
