# Sim report: Rate v radius, forced circles

Each jet should win its own circle 70/30: the rate jet two-circle, the radius jet one-circle.

## Setup

### Aircraft

| Jet | Wing area | Thrust | Fuel flow | Induced drag | Extra mass kg | g limit | Missiles |
|---|---|---|---|---|---|---|---|
| rate jet | x0.85 | x1.4 | x1.4 | x1 | 0 | 10.5 | 4 |
| radius jet | x1.3 | x0.8 | x1 | x1.3 | 300 | 6.5 | 4 |

Both jets: departure below 1.4 x the 1 g stall speed, 5 s; slow-flight alpha cut off.

### Strategy

| Jet | Plan | Pull | Own circle (when free) | Rate fight | Dry run | Punish slow |
|---|---|---|---|---|---|---|
| rate jet | auto | limit | none | no | no | no |
| radius jet | auto | limit | none | no | no | no |

Both bots: matchup read from the best turn rate; a chosen circle is held until the nose is within 90 deg.

### Restrictions

- Rows: Two-circle, guns (two-circle, guns only); One-circle, guns (one-circle, guns only); Two-circle, full weapons (two-circle, guns and missiles); One-circle, full weapons (one-circle, guns and missiles)
- Gun damage 100 a hit (1 hits kill); head-on gun shots not taken while the target's nose is within 45 deg.
- Start: opposite headings 150-400 m abeam, 3000-6000 m up (±30 m each), entry 1.1 x each jet's own corner speed.
- 2,000 fights a row, seeds from 10001; time limit 480 s (draw).

<details><summary>Spec file (resolved)</summary>

```json
{
  "name": "Rate v radius, forced circles",
  "notes": "Each jet should win its own circle 70/30: the rate jet two-circle, the radius jet one-circle.",
  "aircraft": {
    "common": {
      "departBelowStall": 1.4,
      "departSeconds": 5,
      "slowAlphaFromPa": 0,
      "slowAlphaToPa": 2000,
      "slowAlphaShare": 0.5
    },
    "jets": [
      {
        "name": "rate jet",
        "wing": 0.85,
        "thrust": 1.4,
        "fuelFlow": 1.4,
        "inducedDrag": 1,
        "extraMass": 0,
        "maxG": 10.5,
        "missiles": 4
      },
      {
        "name": "radius jet",
        "wing": 1.3,
        "thrust": 0.8,
        "fuelFlow": 1,
        "inducedDrag": 1.3,
        "extraMass": 300,
        "maxG": 6.5,
        "missiles": 4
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
    "weapons": "guns",
    "circle": "free",
    "gunDamage": 100,
    "noHeadOnGunDeg": 45,
    "fights": 2000,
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
      "label": "Two-circle, guns",
      "circle": "two-circle",
      "weapons": "guns"
    },
    {
      "label": "One-circle, guns",
      "circle": "one-circle",
      "weapons": "guns"
    },
    {
      "label": "Two-circle, full weapons",
      "circle": "two-circle",
      "weapons": "full"
    },
    {
      "label": "One-circle, full weapons",
      "circle": "one-circle",
      "weapons": "full"
    }
  ],
  "control": true,
  "targets": [
    {
      "condition": "Two-circle, guns",
      "jet": "rate jet",
      "minWinShare": 0.7
    },
    {
      "condition": "One-circle, guns",
      "jet": "radius jet",
      "minWinShare": 0.7
    }
  ]
}
```

</details>

## Jets as flown (4,000 m, start fuel, full burner)

| Jet | Mass kg | Wing loading kg/m2 | g limit | Corner m/s | Best turn deg/s | Sustained deg/s at m/s | Top speed m/s |
|---|---|---|---|---|---|---|---|
| rate jet | 9468 | 214 | 10.5 | 198 | 29.6 | 20.3 at 220 | 541 |
| radius jet | 9768 | 144 | 6.5 | 128 | 28.1 | 14.7 at 165 | 339 |

## Results

Each row is 2,000 fights on seeds 10001-12000. Shares are of decided fights unless marked; ± is the 95% interval.

| Condition | rate jet wins | Draws | Kills by rate jet: gun / missile / ground | Kills by radius jet: gun / missile / ground | First shot: rate jet / radius jet / none | First to the six: rate jet / radius jet / none | Head-on gun kills | Length s, median / mean | First turn two-circle | Same-way turning |
|---|---|---|---|---|---|---|---|---|---|---|
| Two-circle, guns | **71%** ±2 | 0% | 1418 / 0 / 2 | 575 / 0 / 2 | 88% / 12% / 1 | 86% / 14% / 839 | 14% | 22 / 43 | 98% | 74% |
| Control: Two-circle, guns (default jets, default plan; first slot's share) | **50%** ±2 | 0% | 1003 / 0 / 2 | 991 / 0 / 1 | 50% / 50% / 0 | 49% / 51% / 1161 | 21% | 57 / 66 | 98% | 66% |
| One-circle, guns | **27%** ±2 | 0% | 527 / 0 / 6 | 1457 / 0 / 8 | 27% / 73% / 0 | 23% / 77% / 1123 | 23% | 56 / 70 | 44% | 62% |
| Control: One-circle, guns (default jets, default plan; first slot's share) | **49%** ±2 | 0% | 982 / 0 / 1 | 1009 / 0 / 1 | 48% / 53% / 0 | 48% / 52% / 1135 | 20% | 35 / 47 | 35% | 54% |
| Two-circle, full weapons | **79%** ±2 | 0% | 959 / 624 / 1 | 317 / 98 / 0 | 90% / 10% / 1 | 90% / 10% / 936 | 15% | 19 / 33 | 98% | 75% |
| Control: Two-circle, full weapons (default jets, default plan; first slot's share) | **50%** ±2 | 0% | 606 / 390 / 0 | 581 / 420 / 0 | 49% / 51% / 0 | 51% / 49% / 1474 | 25% | 45 / 53 | 98% | 68% |
| One-circle, full weapons | **21%** ±2 | 0% | 214 / 196 / 0 | 834 / 755 / 0 | 14% / 86% / 0 | 18% / 82% / 1528 | 24% | 30 / 42 | 44% | 60% |
| Control: One-circle, full weapons (default jets, default plan; first slot's share) | **49%** ±2 | 0% | 516 / 469 / 1 | 558 / 450 / 1 | 48% / 52% / 0 | 50% / 50% / 1527 | 23% | 23 / 33 | 35% | 52% |

## Pass marks

- Two-circle, guns: rate jet wins 71% (needs 70%): **pass**
- One-circle, guns: radius jet wins 73% (needs 70%): **pass**

## Detail by row

**Two-circle, guns**: rate jet 1420, radius jet 577, draws 3.
- Kills: rate jet gun 1418, ground 2; radius jet gun 575, ground 2.
- First shot after a median 15 s; first to the six after a median 14 s. Match length median 22 s, mean 43 s.
- Wins by the circle the first pass went into: two-circle 1953 decided fights, rate jet wins 71%; one-circle 38, radius jet wins 32%; no clear first turn 6.


**One-circle, guns**: rate jet 533, radius jet 1465, draws 2.
- Kills: rate jet gun 527, ground 6; radius jet gun 1457, ground 8.
- First shot after a median 23 s; first to the six after a median 53 s. Match length median 56 s, mean 70 s.
- Wins by the circle the first pass went into: two-circle 879 decided fights, rate jet wins 25%; one-circle 1119, radius jet wins 72%; no clear first turn 0.


**Two-circle, full weapons**: rate jet 1584, radius jet 415, draws 1.
- Kills: rate jet gun 959, missile 624, ground 1; radius jet gun 317, missile 98.
- First shot after a median 14 s; first to the six after a median 14 s. Match length median 19 s, mean 33 s.
- Wins by the circle the first pass went into: two-circle 1955 decided fights, rate jet wins 79%; one-circle 38, radius jet wins 18%; no clear first turn 6.


**One-circle, full weapons**: rate jet 410, radius jet 1589, draws 1.
- Kills: rate jet gun 214, missile 196; radius jet gun 834, missile 755.
- First shot after a median 8 s; first to the six after a median 42 s. Match length median 30 s, mean 42 s.
- Wins by the circle the first pass went into: two-circle 880 decided fights, rate jet wins 19%; one-circle 1119, radius jet wins 79%; no clear first turn 0.


## Definitions

- **Wins**: share of decided fights (a fight ends when one jet dies; at the time limit it is a draw).
- **Kill type**: how the loser died. Ground: flew into the ground or sea while fighting the winner.
- **First shot**: first jet to have a gun solution (gun lead within 2 deg, inside 1,100 m) or, with missiles, a full lock in range.
- **First to the six**: first jet to hold the other's six for 2 s (inside 1,200 m, other jet within 20 deg of the nose, us within 60 deg of its tail).
- **Head-on gun kills**: gun kills where the victim's nose pointed within 60 deg of the killer.
- **First turn two-circle**: of the decided fights, the share whose first pass went into a two-circle fight (both jets turning the same way round for most of the 6 s after the pass); the rest went one-circle. The detail splits the wins by it.
- **Same-way turning**: of all the time inside 3 km with both jets turning hard, the share turning the same way round. That is two-circle, but also any tail chase, so it reads high even in one-circle rows.
