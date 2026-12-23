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
- Gun damage 4 a hit (25 hits kill); head-on gun shots allowed.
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
| rate jet | 9302 | 210 | 10.5 | 197 | 29.9 | 20.7 at 220 | 551 |
| radius jet | 9602 | 142 | 6.5 | 127 | 28.4 | 16.7 at 180 | 341 |

## Results

![Balance against the goals](balance-benchmark.svg)

Each row is 3,000 fights: the first 3,000 seeds from 10001 whose jet draw is one rate jet against one radius jet (up to seed 15974). Shares are of decided fights unless marked; ± is the 95% interval.

| Condition | rate jet wins | Draws | Kills by rate jet: gun / missile / ground | Kills by radius jet: gun / missile / ground | First shot: rate jet / radius jet / none | First to the six: rate jet / radius jet / none | Head-on gun kills | Length s, median / mean | First turn two-circle | Same-way turning |
|---|---|---|---|---|---|---|---|---|---|---|
| Set to two-circle | **66%** ±2 | 4% | 100 / 1780 / 15 | 89 / 893 / 1 | 53% / 47% / 1 | 35% / 65% / 1281 | 22% | 178 / 210 | 97% | 77% |
| Set to one-circle | **46%** ±2 | 24% | 42 / 990 / 13 | 247 / 973 / 3 | 47% / 53% / 1 | 17% / 83% / 1595 | 35% | 316 / 305 | 7% | 24% |
| Today's game, nothing set | **54%** ±2 | 17% | 64 / 1282 / 13 | 170 / 970 / 1 | 52% / 48% / 1 | 22% / 78% / 1385 | 30% | 232 / 266 | 52% | 37% |

## Benchmark

The first turn is set, half the fights to each kind; the bots fly everything after it. Scored on the fights that went the way they were set. All fights is the mean of the two kinds, so each counts the same.

| Fights | rate jet wins | Goal | Went as set, of decided | rate jet wins, went as set or not |
|---|---|---|---|---|
| All | **56%** | 50% | | 56% |
| Two-circle | **66%** ±2 | 70% | 96% (2,772) | 66% |
| One-circle | **46%** ±2 | 30% | 93% (2,114) | 46% |

## Detail by row

**Set to two-circle**: rate jet 1896, radius jet 983, draws 121.
- Kills: rate jet gun 100, missile 1780, ground 15, arena 1; radius jet gun 89, missile 893, ground 1.
- First shot after a median 73 s; first to the six after a median 147 s. Match length median 178 s, mean 210 s.
- Wins by the circle the first pass went into: two-circle 2772 decided fights, rate jet wins 66%; one-circle 94, radius jet wins 49%; no clear first turn 13.
- Seat check: team 0 wins 49% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 109 of 3000.
- Kills by the arena (the SAM ring): rate jet 1, radius jet 0; collisions 0.


**Set to one-circle**: rate jet 1049, radius jet 1223, draws 728.
- Kills: rate jet gun 42, missile 990, ground 13, arena 4; radius jet gun 247, missile 973, ground 3.
- First shot after a median 72 s; first to the six after a median 155 s. Match length median 316 s, mean 305 s.
- Wins by the circle the first pass went into: two-circle 147 decided fights, rate jet wins 52%; one-circle 2114, radius jet wins 54%; no clear first turn 11.
- Seat check: team 0 wins 50% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 694 of 3000.
- Kills by the arena (the SAM ring): rate jet 4, radius jet 0; collisions 0.


**Today's game, nothing set**: rate jet 1360, radius jet 1141, draws 499.
- Kills: rate jet gun 64, missile 1282, ground 13, arena 1; radius jet gun 170, missile 970, ground 1.
- First shot after a median 73 s; first to the six after a median 152 s. Match length median 232 s, mean 266 s.
- Wins by the circle the first pass went into: two-circle 1294 decided fights, rate jet wins 61%; one-circle 1195, radius jet wins 53%; no clear first turn 12.
- Seat check: team 0 wins 49% ±2 of decided fights, whichever jet it flew. Ended at the time limit: 475 of 3000.
- Kills by the arena (the SAM ring): rate jet 1, radius jet 0; collisions 0.


## Definitions

- **Wins**: share of decided fights (a fight ends when one jet dies; at the time limit it is a draw).
- **Kill type**: how the loser died. Ground: flew into the ground or sea while fighting the winner.
- **First shot**: first jet to have a gun solution (gun lead within 2 deg, inside 1,100 m) or, with missiles, a full lock in range.
- **First to the six**: first jet to hold the other's six for 2 s (inside 1,200 m, other jet within 20 deg of the nose, us within 60 deg of its tail).
- **Head-on gun kills**: gun kills where the victim's nose pointed within 60 deg of the killer.
- **First turn two-circle**: of the decided fights, the share whose first pass went into a two-circle fight (both jets turning the same way round for most of the 6 s after the pass); the rest went one-circle. The detail splits the wins by it.
- **Same-way turning**: of all the time inside 3 km with both jets turning hard, the share turning the same way round. That is two-circle, but also any tail chase, so it reads high even in one-circle rows.
