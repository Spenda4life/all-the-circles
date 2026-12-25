# Sim report: Balance benchmark

The game's own 1v1 bot match, rate jet against radius jet. In the first two rows only the first turn after the first pass is set, to a one-circle or a two-circle fight, and the game's bots fly the rest. The third row sets nothing: today's game as it is, and how often it goes each way by itself.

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

- Rows: Set to two-circle (match start, first turn set to two-circle); Set to one-circle (match start, first turn set to one-circle); Today's game, nothing set (match start)
- Gun damage 4 a hit (25 hits kill); head-on gun shots allowed.
- Start: opposite headings 150-400 m abeam, 3000-6000 m up (±30 m each), entry 1.1 x each jet's own corner speed.
- 3,000 fights a row, seeds from 10001; time limit 480 s (draw).
- Match rows (start: match) are the game's own 1v1 bot match, built by `MatchSetup.Create`: `AircraftDefs`' rate jet (flown as rate jet) against its radius jet (as radius jet), the game's bot defaults (`BotStyle.Full`), two missiles each and rounds, its spawn 30 km apart, its time limit (480 s) and the SAM sites, and each team's plan drawn as `OnlineHost` draws it for a team with no people. The spec's jets, per-jet strategy and the weapons, circle, start and time-limit restrictions do not apply to them; the flight and gun rules, the matchup reading and the circle release do, with each row's overrides, and `ownCircle` sets that jet's circle pick.

<details><summary>Spec file (resolved)</summary>

```json
{
  "name": "Balance benchmark",
  "notes": "The game\u0027s own 1v1 bot match, rate jet against radius jet. In the first two rows only the first turn after the first pass is set, to a one-circle or a two-circle fight, and the game\u0027s bots fly the rest. The third row sets nothing: today\u0027s game as it is, and how often it goes each way by itself.",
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
    "timeLimitS": 480,
    "sixHoldS": 2
  },
  "conditions": [
    {
      "label": "Set to two-circle",
      "circle": "free",
      "weapons": "full",
      "start": "match",
      "firstTurn": "two-circle"
    },
    {
      "label": "Set to one-circle",
      "circle": "free",
      "weapons": "full",
      "start": "match",
      "firstTurn": "one-circle"
    },
    {
      "label": "Today\u0027s game, nothing set",
      "circle": "free",
      "weapons": "full",
      "start": "match"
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
| rate jet | 9332 | 211 | 10.5 | 197 | 29.8 | 20.6 at 225 | 551 |
| radius jet | 9632 | 142 | 6.5 | 127 | 28.3 | 18.0 at 190 | 341 |

## Results

![Balance against the goals](balance-benchmark.svg)

Each row is 3,000 fights: the first 3,000 seeds from 10001 whose jet draw is one rate jet against one radius jet (up to seed 15974). Shares are of decided fights unless marked; ± is the 95% interval.

| Condition | rate jet wins | Draws | Kills by rate jet: gun / missile / ground | Kills by radius jet: gun / missile / ground | First shot: rate jet / radius jet / none | First to the six: rate jet / radius jet / none | Head-on gun kills | Length s, median / mean | First turn two-circle | Same-way turning |
|---|---|---|---|---|---|---|---|---|---|---|
| Set to two-circle | **55%** ±2 | 13% | 964 / 439 / 44 | 766 / 408 / 1 | 77% / 23% / 1 | 43% / 57% / 992 | 31% | 210 / 250 | 98% | 80% |
| Set to one-circle | **31%** ±2 | 35% | 345 / 203 / 64 | 1099 / 247 / 4 | 76% / 24% / 1 | 26% / 74% / 1927 | 60% | 352 / 331 | 5% | 23% |
| Today's game, nothing set | **42%** ±2 | 24% | 610 / 296 / 56 | 991 / 321 / 7 | 75% / 25% / 0 | 31% / 69% / 1354 | 40% | 272 / 290 | 57% | 43% |

## Benchmark

The first turn is set, half the fights to each kind; the bots fly everything after it. Scored on the fights that went the way they were set. All fights is the mean of the two kinds, so each counts the same.

| Fights | rate jet wins | Goal | Went as set, of decided | rate jet wins, went as set or not |
|---|---|---|---|---|
| All | **42%** | 50% | | 43% |
| Two-circle | **55%** ±2 | 70% | 96% (2,518) | 55% |
| One-circle | **29%** ±2 | 30% | 93% (1,831) | 31% |

## Detail by row

**Set to two-circle**: rate jet 1449, radius jet 1175, draws 376.
- Kills: rate jet gun 964, missile 439, ground 44, arena 2; radius jet gun 766, missile 408, ground 1.
- First shot after a median 71 s; first to the six after a median 167 s. Match length median 210 s, mean 250 s.
- Wins by the circle the first pass went into: two-circle 2518 decided fights, rate jet wins 55%; one-circle 61, radius jet wins 59%; no clear first turn 45.
- Seat check: team 0 wins 49% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 369 of 3000.
- Kills by the SAM sites: rate jet 2, radius jet 0; collisions 0.


**Set to one-circle**: rate jet 612, radius jet 1351, draws 1037.
- Kills: rate jet gun 345, missile 203, ground 64; radius jet gun 1099, missile 247, ground 4, arena 1.
- First shot after a median 71 s; first to the six after a median 186 s. Match length median 352 s, mean 331 s.
- Wins by the circle the first pass went into: two-circle 87 decided fights, rate jet wins 43%; one-circle 1831, radius jet wins 71%; no clear first turn 45.
- Seat check: team 0 wins 48% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 1007 of 3000.
- Kills by the SAM sites: rate jet 0, radius jet 1; collisions 0.


**Today's game, nothing set**: rate jet 963, radius jet 1320, draws 717.
- Kills: rate jet gun 610, missile 296, ground 56, arena 1; radius jet gun 991, missile 321, ground 7, arena 1.
- First shot after a median 71 s; first to the six after a median 161 s. Match length median 272 s, mean 290 s.
- Wins by the circle the first pass went into: two-circle 1272 decided fights, rate jet wins 48%; one-circle 965, radius jet wins 68%; no clear first turn 46.
- Seat check: team 0 wins 49% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 701 of 3000.
- Kills by the SAM sites: rate jet 1, radius jet 1; collisions 0.


## Definitions

- **Wins**: share of decided fights (a fight ends when one jet dies; at the time limit it is a draw).
- **Kill type**: how the loser died. Ground: flew into the ground or sea while fighting the winner.
- **First shot**: first jet to have a gun solution (gun lead within 2 deg, inside 1,100 m) or, with missiles, a full lock in range.
- **First to the six**: first jet to hold the other's six for 2 s (inside 1,200 m, other jet within 20 deg of the nose, us within 60 deg of its tail).
- **Head-on gun kills**: gun kills where the victim's nose pointed within 60 deg of the killer.
- **First turn two-circle**: of the decided fights, the share whose first pass went into a two-circle fight (both jets turning the same way round for most of the 6 s after the pass); the rest went one-circle. The detail splits the wins by it.
- **Same-way turning**: of all the time inside 3 km with both jets turning hard, the share turning the same way round. That is two-circle, but also any tail chase, so it reads high even in one-circle rows.
