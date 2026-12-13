# Sim report: Rate v radius, the game as shipped

Which jet wins a 1v1 as the game builds it (30 km apart, two missiles and a drum of rounds each, a drawn team plan), and what each iteration 13 rule would change. Verdict bands, fixed before the run: balanced 45-55%, tilted 55-65% either way, decided over 65% either way; the verdict is the band the whole 95% interval lies in.

## Setup

### Aircraft

| Jet | Wing area | Thrust | Fuel flow | Induced drag | Extra mass kg | g limit | Missiles |
|---|---|---|---|---|---|---|---|
| rate jet | x0.85 | x1.4 | x1.4 | x1 | 0 | 10.5 | 2 |
| radius jet | x1.3 | x0.8 | x1 | x1.3 | 300 | 6.5 | 2 |

Both jets: departure off; slow-flight alpha cut off.

### Strategy

| Jet | Plan | Pull | Own circle (when free) | Rate fight | Dry run | Punish slow |
|---|---|---|---|---|---|---|
| rate jet | auto | limit | none | no | no | no |
| radius jet | auto | limit | none | no | no | no |

Both bots: matchup read from the best turn rate; a chosen circle is held until the nose is within 90 deg.

### Restrictions

- Rows: M (match start); M+ (match start, departure below 1.4 x stall, departed 5 s, gun damage 100, head-on gun shots not taken inside 45 deg); M-depart (match start, departure below 1.4 x stall, departed 5 s); M-gun (match start, gun damage 100); M-headon (match start, head-on gun shots not taken inside 45 deg); M-circle (match start, own circle rate jet two, radius jet one)
- Gun damage 25 a hit (4 hits kill); head-on gun shots allowed.
- Start: opposite headings 150-400 m abeam, 3000-6000 m up (±30 m each), entry 1.1 x each jet's own corner speed.
- 2,000 fights a row, seeds from 10001; time limit 480 s (draw).
- Match rows (start: match) are the game's own 1v1 bot match, built by `MatchSetup.Create`: `AircraftDefs`' rate jet (flown as rate jet) against its radius jet (as radius jet), the game's bot defaults (`BotStyle.Full`), loadout (`Loadouts.Game`: two missiles) and rounds, its spawn 30 km apart, its time limit (480 s) and the SAM ring, and each team's plan drawn as `OnlineHost` draws it for a team with no people. The spec's jets, per-jet strategy and the weapons, circle, start and time-limit restrictions do not apply to them; the flight and gun rules, the matchup reading and the circle release do, with each row's overrides, and `ownCircle` sets that jet's circle pick.

<details><summary>Spec file (resolved)</summary>

```json
{
  "name": "Rate v radius, the game as shipped",
  "notes": "Which jet wins a 1v1 as the game builds it (30 km apart, two missiles and a drum of rounds each, a drawn team plan), and what each iteration 13 rule would change. Verdict bands, fixed before the run: balanced 45-55%, tilted 55-65% either way, decided over 65% either way; the verdict is the band the whole 95% interval lies in.",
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
        "wing": 0.85,
        "thrust": 1.4,
        "fuelFlow": 1.4,
        "inducedDrag": 1,
        "extraMass": 0,
        "maxG": 10.5,
        "missiles": 2
      },
      {
        "name": "radius jet",
        "wing": 1.3,
        "thrust": 0.8,
        "fuelFlow": 1,
        "inducedDrag": 1.3,
        "extraMass": 300,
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
    "gunDamage": 25,
    "noHeadOnGunDeg": 0,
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
      "label": "M",
      "circle": "free",
      "weapons": "full",
      "start": "match"
    },
    {
      "label": "M\u002B",
      "circle": "free",
      "weapons": "full",
      "start": "match",
      "departBelowStall": 1.4,
      "departSeconds": 5,
      "gunDamage": 100,
      "noHeadOnGunDeg": 45
    },
    {
      "label": "M-depart",
      "circle": "free",
      "weapons": "full",
      "start": "match",
      "departBelowStall": 1.4,
      "departSeconds": 5
    },
    {
      "label": "M-gun",
      "circle": "free",
      "weapons": "full",
      "start": "match",
      "gunDamage": 100
    },
    {
      "label": "M-headon",
      "circle": "free",
      "weapons": "full",
      "start": "match",
      "noHeadOnGunDeg": 45
    },
    {
      "label": "M-circle",
      "circle": "free",
      "weapons": "full",
      "ownCircle": {
        "rate jet": "two",
        "radius jet": "one"
      },
      "start": "match"
    }
  ],
  "control": false,
  "targets": []
}
```

</details>

## Jets as flown (4,000 m, start fuel, full burner)

| Jet | Mass kg | Wing loading kg/m2 | g limit | Corner m/s | Best turn deg/s | Sustained deg/s at m/s | Top speed m/s |
|---|---|---|---|---|---|---|---|
| rate jet | 9296 | 210 | 10.5 | 197 | 29.9 | 20.7 at 220 | 551 |
| radius jet | 9596 | 142 | 6.5 | 127 | 28.4 | 15.0 at 165 | 341 |

## Results

Each row is 2,000 fights: the first 2,000 seeds from 10001 whose jet draw is one rate jet against one radius jet (up to seed 13997). Shares are of decided fights unless marked; ± is the 95% interval.

| Condition | rate jet wins | Draws | Kills by rate jet: gun / missile / ground | Kills by radius jet: gun / missile / ground | First shot: rate jet / radius jet / none | First to the six: rate jet / radius jet / none | Head-on gun kills | Length s, median / mean | First turn two-circle | Same-way turning |
|---|---|---|---|---|---|---|---|---|---|---|
| M | **29%** ±2 | 2% | 359 / 210 / 2 | 1154 / 232 / 9 | 63% / 37% / 1 | 11% / 89% / 1116 | 29% | 149 / 175 | 17% | 68% |
| M+ | **41%** ±2 | 2% | 493 / 294 / 8 | 982 / 173 / 6 | 64% / 36% / 15 | 18% / 82% / 1384 | 21% | 130 / 163 | 16% | 61% |
| M-depart | **38%** ±2 | 2% | 385 / 342 / 8 | 1002 / 205 / 7 | 64% / 36% / 15 | 16% / 84% / 1236 | 33% | 142 / 169 | 16% | 63% |
| M-gun | **47%** ±2 | 1% | 782 / 142 / 1 | 948 / 115 / 1 | 63% / 37% / 1 | 17% / 83% / 1661 | 67% | 93 / 144 | 21% | 63% |
| M-headon | **21%** ±2 | 3% | 174 / 238 / 4 | 1237 / 260 / 33 | 63% / 37% / 1 | 10% / 90% / 874 | 6% | 169 / 191 | 16% | 69% |
| M-circle | **38%** ±2 | 1% | 443 / 309 / 0 | 898 / 328 / 1 | 63% / 37% / 1 | 29% / 71% / 1303 | 36% | 124 / 162 | 41% | 63% |

## Detail by row

**M**: rate jet 571, radius jet 1395, draws 34.
- Kills: rate jet gun 359, missile 210, ground 2; radius jet gun 1154, missile 232, ground 9.
- First shot after a median 75 s; first to the six after a median 116 s. Match length median 149 s, mean 175 s.
- Wins by the circle the first pass went into: two-circle 270 decided fights, rate jet wins 26%; one-circle 1286, radius jet wins 83%; no clear first turn 410.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 27 of 2000.
- Kills by the arena (the SAM ring): rate jet 0, radius jet 0; collisions 0.


**M+**: rate jet 798, radius jet 1168, draws 34.
- Kills: rate jet gun 493, missile 294, ground 8, arena 3; radius jet gun 982, missile 173, ground 6, arena 7.
- First shot after a median 75 s; first to the six after a median 117 s. Match length median 130 s, mean 163 s.
- Wins by the circle the first pass went into: two-circle 229 decided fights, rate jet wins 41%; one-circle 1180, radius jet wins 73%; no clear first turn 557.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 29 of 2000.
- Kills by the arena (the SAM ring): rate jet 3, radius jet 7; collisions 0.


**M-depart**: rate jet 739, radius jet 1221, draws 40.
- Kills: rate jet gun 385, missile 342, ground 8, arena 4; radius jet gun 1002, missile 205, ground 7, arena 7.
- First shot after a median 75 s; first to the six after a median 116 s. Match length median 142 s, mean 169 s.
- Wins by the circle the first pass went into: two-circle 234 decided fights, rate jet wins 37%; one-circle 1224, radius jet wins 75%; no clear first turn 502.
- Seat check: team 0 wins 49% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 36 of 2000.
- Kills by the arena (the SAM ring): rate jet 4, radius jet 7; collisions 0.


**M-gun**: rate jet 925, radius jet 1064, draws 11.
- Kills: rate jet gun 782, missile 142, ground 1; radius jet gun 948, missile 115, ground 1.
- First shot after a median 75 s; first to the six after a median 115 s. Match length median 93 s, mean 144 s.
- Wins by the circle the first pass went into: two-circle 201 decided fights, rate jet wins 29%; one-circle 736, radius jet wins 76%; no clear first turn 1052.
- Seat check: team 0 wins 51% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 10 of 2000.
- Kills by the arena (the SAM ring): rate jet 0, radius jet 0; collisions 0.


**M-headon**: rate jet 419, radius jet 1530, draws 51.
- Kills: rate jet gun 174, missile 238, ground 4, arena 3; radius jet gun 1237, missile 260, ground 33.
- First shot after a median 75 s; first to the six after a median 117 s. Match length median 169 s, mean 191 s.
- Wins by the circle the first pass went into: two-circle 286 decided fights, rate jet wins 25%; one-circle 1450, radius jet wins 87%; no clear first turn 213.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 41 of 2000.
- Kills by the arena (the SAM ring): rate jet 3, radius jet 0; collisions 0.


**M-circle**: rate jet 753, radius jet 1227, draws 20.
- Kills: rate jet gun 443, missile 309, arena 1; radius jet gun 898, missile 328, ground 1.
- First shot after a median 75 s; first to the six after a median 125 s. Match length median 124 s, mean 162 s.
- Wins by the circle the first pass went into: two-circle 643 decided fights, rate jet wins 42%; one-circle 929, radius jet wins 79%; no clear first turn 408.
- Seat check: team 0 wins 52% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 15 of 2000.
- Kills by the arena (the SAM ring): rate jet 1, radius jet 0; collisions 0.


## Definitions

- **Wins**: share of decided fights (a fight ends when one jet dies; at the time limit it is a draw).
- **Kill type**: how the loser died. Ground: flew into the ground or sea while fighting the winner.
- **First shot**: first jet to have a gun solution (gun lead within 2 deg, inside 1,100 m) or, with missiles, a full lock in range.
- **First to the six**: first jet to hold the other's six for 2 s (inside 1,200 m, other jet within 20 deg of the nose, us within 60 deg of its tail).
- **Head-on gun kills**: gun kills where the victim's nose pointed within 60 deg of the killer.
- **First turn two-circle**: of the decided fights, the share whose first pass went into a two-circle fight (both jets turning the same way round for most of the 6 s after the pass); the rest went one-circle. The detail splits the wins by it.
- **Same-way turning**: of all the time inside 3 km with both jets turning hard, the share turning the same way round. That is two-circle, but also any tail chase, so it reads high even in one-circle rows.
