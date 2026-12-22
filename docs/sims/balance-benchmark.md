# Sim report: Balance benchmark

The game's own 1v1 bot match, rate jet against radius jet. In the first two rows only the first turn after the first pass is set, to a one-circle or a two-circle fight, and the game's bots fly the rest. The third row sets nothing: today's game as it is, and how often it goes each way by itself.

## Setup

### Aircraft

| Jet | Wing area | Thrust | Induced drag | Extra mass kg | g limit | Missiles |
|---|---|---|---|---|---|---|
| rate jet | x0.85 | x1.4 | x1 | 0 | 10.5 | 2 |
| radius jet | x1.3 | x0.8 | x1.3 | 300 | 6.5 | 2 |

Both jets: departure off; slow-flight alpha cut off.

### Strategy

| Jet | Plan | Pull | Own circle (when free) | Rate fight | Dry run | Punish slow |
|---|---|---|---|---|---|---|
| rate jet | auto | limit | none | no | no | no |
| radius jet | auto | limit | none | no | no | no |

Both bots: matchup read from the best turn rate; a chosen circle is held until the nose is within 90 deg.

### Restrictions

- Rows: Set to two-circle (match start, first turn set to two-circle); Set to one-circle (match start, first turn set to one-circle); Today's game, nothing set (match start)
- Gun damage 12.5 a hit (8 hits kill); head-on gun shots allowed.
- Start: opposite headings 150-400 m abeam, 3000-6000 m up (±30 m each), entry 1.1 x each jet's own corner speed.
- 3,000 fights a row, seeds from 10001; time limit 480 s (draw).
- Match rows (start: match) are the game's own 1v1 bot match, built by `MatchSetup.Create`: `AircraftDefs`' rate jet (flown as rate jet) against its radius jet (as radius jet), the game's bot defaults (`BotStyle.Full`), loadout (`Loadouts.Game`: two missiles) and rounds, its spawn 30 km apart, its time limit (480 s) and the SAM ring, and each team's plan drawn as `OnlineHost` draws it for a team with no people. The spec's jets, per-jet strategy and the weapons, circle, start and time-limit restrictions do not apply to them; the flight and gun rules, the matchup reading and the circle release do, with each row's overrides, and `ownCircle` sets that jet's circle pick.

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
        "wing": 0.85,
        "thrust": 1.4,
        "inducedDrag": 1,
        "extraMass": 0,
        "maxG": 10.5,
        "missiles": 2
      },
      {
        "name": "radius jet",
        "wing": 1.3,
        "thrust": 0.8,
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
    "gunDamage": 12.5,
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
| rate jet | 9302 | 210 | 10.5 | 197 | 29.9 | 20.7 at 220 | 551 |
| radius jet | 9602 | 142 | 6.5 | 127 | 28.4 | 15.0 at 165 | 341 |

## Results

![Balance against the goals](balance-benchmark.svg)

Each row is 3,000 fights: the first 3,000 seeds from 10001 whose jet draw is one rate jet against one radius jet (up to seed 15974). Shares are of decided fights unless marked; ± is the 95% interval.

| Condition | rate jet wins | Draws | Kills by rate jet: gun / missile / ground | Kills by radius jet: gun / missile / ground | First shot: rate jet / radius jet / none | First to the six: rate jet / radius jet / none | Head-on gun kills | Length s, median / mean | First turn two-circle | Same-way turning |
|---|---|---|---|---|---|---|---|---|---|---|
| Set to two-circle | **63%** ±2 | 3% | 859 / 936 / 16 | 701 / 384 / 0 | 53% / 47% / 3 | 38% / 62% / 1556 | 52% | 161 / 194 | 96% | 77% |
| Set to one-circle | **39%** ±2 | 12% | 600 / 394 / 36 | 1251 / 358 / 2 | 48% / 52% / 4 | 22% / 78% / 1943 | 67% | 195 / 241 | 6% | 26% |
| Today's game, nothing set | **48%** ±2 | 8% | 677 / 614 / 26 | 1028 / 409 / 2 | 53% / 47% / 1 | 27% / 73% / 1619 | 58% | 173 / 217 | 49% | 43% |

## Benchmark

The first turn is set, half the fights to each kind; the bots fly everything after it. Scored on the fights that went the way they were set. All fights is the mean of the two kinds, so each counts the same.

| Fights | rate jet wins | Goal | Went as set, of decided | rate jet wins, went as set or not |
|---|---|---|---|---|
| All | **51%** | 50% | | 51% |
| Two-circle | **64%** ±2 | 70% | 93% (2,705) | 63% |
| One-circle | **38%** ±2 | 30% | 91% (2,407) | 39% |

## Detail by row

**Set to two-circle**: rate jet 1817, radius jet 1085, draws 98.
- Kills: rate jet gun 859, missile 936, ground 16, arena 6; radius jet gun 701, missile 384.
- First shot after a median 73 s; first to the six after a median 150 s. Match length median 161 s, mean 194 s.
- Wins by the circle the first pass went into: two-circle 2705 decided fights, rate jet wins 64%; one-circle 119, radius jet wins 62%; no clear first turn 78.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 97 of 3000.
- Kills by the arena (the SAM ring): rate jet 6, radius jet 0; collisions 0.


**Set to one-circle**: rate jet 1033, radius jet 1611, draws 356.
- Kills: rate jet gun 600, missile 394, ground 36, arena 3; radius jet gun 1251, missile 358, ground 2.
- First shot after a median 72 s; first to the six after a median 149 s. Match length median 195 s, mean 241 s.
- Wins by the circle the first pass went into: two-circle 159 decided fights, rate jet wins 52%; one-circle 2407, radius jet wins 62%; no clear first turn 78.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 344 of 3000.
- Kills by the arena (the SAM ring): rate jet 3, radius jet 0; collisions 0.


**Today's game, nothing set**: rate jet 1321, radius jet 1439, draws 240.
- Kills: rate jet gun 677, missile 614, ground 26, arena 4; radius jet gun 1028, missile 409, ground 2.
- First shot after a median 73 s; first to the six after a median 139 s. Match length median 173 s, mean 217 s.
- Wins by the circle the first pass went into: two-circle 1320 decided fights, rate jet wins 56%; one-circle 1360, radius jet wins 60%; no clear first turn 80.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 232 of 3000.
- Kills by the arena (the SAM ring): rate jet 4, radius jet 0; collisions 0.


## Definitions

- **Wins**: share of decided fights (a fight ends when one jet dies; at the time limit it is a draw).
- **Kill type**: how the loser died. Ground: flew into the ground or sea while fighting the winner.
- **First shot**: first jet to have a gun solution (gun lead within 2 deg, inside 1,100 m) or, with missiles, a full lock in range.
- **First to the six**: first jet to hold the other's six for 2 s (inside 1,200 m, other jet within 20 deg of the nose, us within 60 deg of its tail).
- **Head-on gun kills**: gun kills where the victim's nose pointed within 60 deg of the killer.
- **First turn two-circle**: of the decided fights, the share whose first pass went into a two-circle fight (both jets turning the same way round for most of the 6 s after the pass); the rest went one-circle. The detail splits the wins by it.
- **Same-way turning**: of all the time inside 3 km with both jets turning hard, the share turning the same way round. That is two-circle, but also any tail chase, so it reads high even in one-circle rows.
