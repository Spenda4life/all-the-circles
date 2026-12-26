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
- 3,000 fights a row, seeds from 10001; time limit 480 s (draw).
- Match rows (start: match) are the game's own 1v1 bot match, built by `MatchSetup.Create`: `AircraftDefs`' rate jet (flown as rate jet) against its radius jet (as radius jet), the game's bot defaults (`BotStyle.Full`), two missiles each and rounds, its spawn 30 km apart, its time limit (480 s) and the SAM sites, and each team's plan drawn as `OnlineHost` draws it for a team with no people. The spec's jets, per-jet strategy and the weapons, circle, start and time-limit restrictions do not apply to them; the flight and gun rules, the matchup reading and the circle release do, with each row's overrides, and `ownCircle` sets that jet's circle pick.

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
    "timeLimitS": 480,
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
| rate jet | 9332 | 211 | 10.5 | 197 | 29.8 | 21.2 at 225 | 568 |
| radius jet | 9632 | 142 | 6.5 | 127 | 28.4 | 18.0 at 190 | 341 |

## Results

![Balance against the goals](balance-benchmark.svg)

Each row is 3,000 fights: the first 3,000 seeds from 10001 whose jet draw is one rate jet against one radius jet (up to seed 15974). Shares are of decided fights unless marked; ± is the 95% interval.

| Condition | rate jet wins | Draws | Kills by rate jet: gun / missile / ground | Kills by radius jet: gun / missile / ground | First shot: rate jet / radius jet / none | First to the six: rate jet / radius jet / none | Head-on gun kills | Length s, median / mean | First turn two-circle | Same-way turning |
|---|---|---|---|---|---|---|---|---|---|---|
| Set to two-circle | **81%** ±1 | 13% | 1314 / 799 / 17 | 317 / 170 / 2 | 77% / 23% / 1 | 61% / 39% / 1320 | 33% | 216 / 254 | 98% | 79% |
| Set to one-circle | **40%** ±2 | 34% | 509 / 222 / 48 | 955 / 227 / 4 | 72% / 28% / 0 | 30% / 70% / 2034 | 62% | 353 / 333 | 4% | 23% |
| Today's game, nothing set | **52%** ±2 | 10% | 914 / 474 / 23 | 945 / 354 / 1 | 72% / 28% / 1 | 28% / 72% / 1081 | 39% | 215 / 250 | 54% | 55% |

## Benchmark

In the set fights both bots go the set way round for the whole fight. They are scored on the fights whose first turn went the way it was set. Unrestricted is the row with nothing set.

| Fights | rate jet wins | Goal | Draws | Went as set, of decided | rate jet wins, went as set or not | Turning time in the set circle |
|---|---|---|---|---|---|---|
| Unrestricted | **52%** ±2 | 50% | 10% | | 52% | |
| Two-circle | **82%** ±2 | 70% | 13% | 96% (2,509) | 81% | 79% |
| One-circle | **37%** ±2 | 30% | 34% | 93% (1,834) | 40% | 77% |

## Detail by row

**Set to two-circle**: rate jet 2133, radius jet 489, draws 378.
- Kills: rate jet gun 1314, missile 799, ground 17, arena 3; radius jet gun 317, missile 170, ground 2.
- First shot after a median 71 s; first to the six after a median 170 s. Match length median 216 s, mean 254 s.
- Wins by the circle the first pass went into: two-circle 2509 decided fights, rate jet wins 82%; one-circle 62, radius jet wins 60%; no clear first turn 51.
- Seat check: team 0 wins 52% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 377 of 3000.
- Kills by the SAM sites: rate jet 3, radius jet 0; collisions 0.


**Set to one-circle**: rate jet 781, radius jet 1186, draws 1033.
- Kills: rate jet gun 509, missile 222, ground 48, arena 2; radius jet gun 955, missile 227, ground 4.
- First shot after a median 71 s; first to the six after a median 196 s. Match length median 353 s, mean 333 s.
- Wins by the circle the first pass went into: two-circle 82 decided fights, rate jet wins 55%; one-circle 1834, radius jet wins 63%; no clear first turn 51.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 1016 of 3000.
- Kills by the SAM sites: rate jet 2, radius jet 0; collisions 0.


**Today's game, nothing set**: rate jet 1413, radius jet 1300, draws 287.
- Kills: rate jet gun 914, missile 474, ground 23, arena 2; radius jet gun 945, missile 354, ground 1.
- First shot after a median 71 s; first to the six after a median 165 s. Match length median 215 s, mean 250 s.
- Wins by the circle the first pass went into: two-circle 1438 decided fights, rate jet wins 52%; one-circle 1222, radius jet wins 50%; no clear first turn 53.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 279 of 3000.
- Kills by the SAM sites: rate jet 2, radius jet 0; collisions 0.


## Definitions

- **Wins**: share of decided fights (a fight ends when one jet dies; at the time limit it is a draw).
- **Kill type**: how the loser died. Ground: flew into the ground or sea while fighting the winner.
- **First shot**: first jet to have a gun solution (gun lead within 2 deg, inside 1,100 m) or, with missiles, a full lock in range.
- **First to the six**: first jet to hold the other's six for 2 s (inside 1,200 m, other jet within 20 deg of the nose, us within 60 deg of its tail).
- **Head-on gun kills**: gun kills where the victim's nose pointed within 60 deg of the killer.
- **First turn two-circle**: of the decided fights, the share whose first pass went into a two-circle fight (both jets turning the same way round for most of the 6 s after the pass); the rest went one-circle. The detail splits the wins by it.
- **Same-way turning**: of all the time inside 3 km with both jets turning hard, the share turning the same way round. That is two-circle, but also any tail chase, so it reads high even in one-circle rows.
