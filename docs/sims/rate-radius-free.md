# Sim report: Rate v radius, free fight

The setup that met 70/30 with the circle forced, flown with no circle rule. Row 1: neither bot picks a circle, each flies its plan. Row 2: each bot picks the circle that suits its jet at every pass (rate jet two, radius jet one), so neither can force it.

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

- Rows: Free, guns (free, guns only); Free, own circle, guns (free, own circle rate jet two, radius jet one, guns only); Free, full weapons (free, guns and missiles); Free, own circle, full weapons (free, own circle rate jet two, radius jet one, guns and missiles)
- Gun damage 100 a hit (1 hits kill); head-on gun shots not taken while the target's nose is within 45 deg.
- Start: opposite headings 150-400 m abeam, 3000-6000 m up (±30 m each), entry 1.1 x each jet's own corner speed.
- 2,000 fights a row, seeds from 10001; time limit 480 s (draw).

<details><summary>Spec file (resolved)</summary>

```json
{
  "name": "Rate v radius, free fight",
  "notes": "The setup that met 70/30 with the circle forced, flown with no circle rule. Row 1: neither bot picks a circle, each flies its plan. Row 2: each bot picks the circle that suits its jet at every pass (rate jet two, radius jet one), so neither can force it.",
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
      "label": "Free, guns",
      "circle": "free",
      "weapons": "guns"
    },
    {
      "label": "Free, own circle, guns",
      "circle": "free",
      "weapons": "guns",
      "ownCircle": {
        "rate jet": "two",
        "radius jet": "one"
      }
    },
    {
      "label": "Free, full weapons",
      "circle": "free",
      "weapons": "full"
    },
    {
      "label": "Free, own circle, full weapons",
      "circle": "free",
      "weapons": "full",
      "ownCircle": {
        "rate jet": "two",
        "radius jet": "one"
      }
    }
  ],
  "control": true,
  "targets": []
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
| Free, guns | **69%** ±2 | 0% | 1380 / 0 / 7 | 598 / 0 / 10 | 88% / 12% / 2 | 87% / 13% / 796 | 9% | 18 / 41 | 98% | 83% |
| Control: Free, guns (default jets, default plan; first slot's share) | **49%** ±2 | 7% | 763 / 0 / 148 | 786 / 0 / 159 | 50% / 50% / 1 | 48% / 52% / 1325 | 29% | 201 / 208 | 98% | 43% |
| Free, own circle, guns | **51%** ±2 | 0% | 994 / 0 / 13 | 983 / 0 / 4 | 65% / 35% / 1 | 60% / 40% / 1062 | 20% | 40 / 56 | 49% | 62% |
| Control: Free, own circle, guns (default jets, default plan; first slot's share) | **49%** ±2 | 7% | 763 / 0 / 148 | 786 / 0 / 159 | 50% / 50% / 1 | 48% / 52% / 1325 | 29% | 201 / 208 | 98% | 43% |
| Free, full weapons | **78%** ±2 | 0% | 1142 / 414 / 0 | 407 / 30 / 2 | 91% / 9% / 2 | 87% / 13% / 838 | 10% | 17 / 31 | 98% | 84% |
| Control: Free, full weapons (default jets, default plan; first slot's share) | **49%** ±2 | 2% | 160 / 799 / 10 | 170 / 816 / 13 | 51% / 49% / 0 | 51% / 49% / 1902 | 47% | 54 / 72 | 98% | 52% |
| Free, own circle, full weapons | **56%** ±2 | 0% | 623 / 495 / 0 | 622 / 255 / 0 | 66% / 34% / 1 | 63% / 37% / 1217 | 23% | 28 / 42 | 49% | 61% |
| Control: Free, own circle, full weapons (default jets, default plan; first slot's share) | **49%** ±2 | 2% | 160 / 799 / 10 | 170 / 816 / 13 | 51% / 49% / 0 | 51% / 49% / 1902 | 47% | 54 / 72 | 98% | 52% |

## Detail by row

**Free, guns**: rate jet 1387, radius jet 609, draws 4.
- Kills: rate jet gun 1380, ground 7; radius jet gun 598, ground 10, arena 1.
- First shot after a median 13 s; first to the six after a median 13 s. Match length median 18 s, mean 41 s.
- Wins by the circle the first pass went into: two-circle 1949 decided fights, rate jet wins 69%; one-circle 40, radius jet wins 20%; no clear first turn 7.


**Free, own circle, guns**: rate jet 1007, radius jet 987, draws 6.
- Kills: rate jet gun 994, ground 13; radius jet gun 983, ground 4.
- First shot after a median 16 s; first to the six after a median 24 s. Match length median 40 s, mean 56 s.
- Wins by the circle the first pass went into: two-circle 977 decided fights, rate jet wins 69%; one-circle 1012, radius jet wins 68%; no clear first turn 5.


**Free, full weapons**: rate jet 1556, radius jet 439, draws 5.
- Kills: rate jet gun 1142, missile 414; radius jet gun 407, missile 30, ground 2.
- First shot after a median 13 s; first to the six after a median 12 s. Match length median 17 s, mean 31 s.
- Wins by the circle the first pass went into: two-circle 1948 decided fights, rate jet wins 78%; one-circle 40, radius jet wins 15%; no clear first turn 7.


**Free, own circle, full weapons**: rate jet 1118, radius jet 877, draws 5.
- Kills: rate jet gun 623, missile 495; radius jet gun 622, missile 255.
- First shot after a median 13 s; first to the six after a median 18 s. Match length median 28 s, mean 42 s.
- Wins by the circle the first pass went into: two-circle 977 decided fights, rate jet wins 76%; one-circle 1013, radius jet wins 63%; no clear first turn 5.


## Definitions

- **Wins**: share of decided fights (a fight ends when one jet dies; at the time limit it is a draw).
- **Kill type**: how the loser died. Ground: flew into the ground or sea while fighting the winner.
- **First shot**: first jet to have a gun solution (gun lead within 2 deg, inside 1,100 m) or, with missiles, a full lock in range.
- **First to the six**: first jet to hold the other's six for 2 s (inside 1,200 m, other jet within 20 deg of the nose, us within 60 deg of its tail).
- **Head-on gun kills**: gun kills where the victim's nose pointed within 60 deg of the killer.
- **First turn two-circle**: of the decided fights, the share whose first pass went into a two-circle fight (both jets turning the same way round for most of the 6 s after the pass); the rest went one-circle. The detail splits the wins by it.
- **Same-way turning**: of all the time inside 3 km with both jets turning hard, the share turning the same way round. That is two-circle, but also any tail chase, so it reads high even in one-circle rows.
